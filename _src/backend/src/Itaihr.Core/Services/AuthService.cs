using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Itaihr.Core.Security;
using Microsoft.EntityFrameworkCore;
using OtpNet;

namespace Itaihr.Core.Services;

public sealed class AuthService(
    AppDbContext db,
    AppOptions options,
    PasswordHasher passwords,
    TokenHasher tokens,
    FieldEncryptor encryptor,
    MailOutbox mail,
    ActivityLogService activity,
    OpsNotify ops)
{
    public async Task<(bool Ok, string? Error, AppUser? User)> RegisterAsync(
        string email, string password, string displayName, string role, CancellationToken ct = default)
    {
        email = email.Trim().ToLowerInvariant();
        if (!email.Contains('@') || password.Length < 12)
            return (false, "Bitte eine gültige E-Mail und ein Passwort mit mindestens 12 Zeichen angeben.", null);
        if (!RoleNames.All.Contains(role) || RoleNames.Staff.Contains(role))
            role = RoleNames.User;
        if (await db.Users.AnyAsync(x => x.Email == email, ct))
            return (false, "Für diese E-Mail-Adresse gibt es bereits ein Konto.", null);

        var user = new AppUser
        {
            Email = email,
            PasswordHash = passwords.Hash(password),
            DisplayName = displayName.Trim(),
            Status = AccountStatus.EmailOpen
        };
        user.Roles.Add(new UserRole { Role = RoleNames.User, User = user });
        if (role != RoleNames.User)
            user.Roles.Add(new UserRole { Role = role, User = user });
        db.Users.Add(user);
        var mailed = await IssueEmailTokenAsync(user, "verify", ct);
        if (options.MailEnabled && !mailed)
        {
            db.ChangeTracker.Clear();
            return (false, "Die Bestätigungsmail konnte nicht gesendet werden. Bitte später erneut versuchen.", null);
        }
        await db.SaveChangesAsync(ct);
        await activity.RecordAsync(user.Id, "register", new { role }, ct);
        await ops.EventAsync("Neue Registrierung", $"E-Mail: {user.Email}\nName: {user.DisplayName}\nRolle: {role}\nStatus: E-Mail noch nicht bestätigt", ct);
        return (true, null, user);
    }

    public async Task<(bool Ok, string? Error, string? Token, AppUser? User, bool MfaRequired)> LoginAsync(
        string email, string password, string? totp, bool admin, string? ip, CancellationToken ct = default)
    {
        email = email.Trim().ToLowerInvariant();
        var user = await db.Users.Include(x => x.Roles).FirstOrDefaultAsync(x => x.Email == email, ct);
        if (user is null || user.Status is AccountStatus.Deleted or AccountStatus.Locked or AccountStatus.Rejected)
        {
            await activity.RecordAsync(user?.Id, admin ? "admin_login_failed" : "login_failed", admin ? "admin" : "api", admin ? "/api/admin/login" : "/api/auth/login", new { reason = "unknown_or_blocked" }, ct);
            return (false, "E-Mail oder Passwort ist falsch.", null, null, false);
        }
        if (user.LockoutUntil is { } until && until > DateTimeOffset.UtcNow)
        {
            await activity.RecordAsync(user.Id, admin ? "admin_login_failed" : "login_failed", admin ? "admin" : "api", admin ? "/api/admin/login" : "/api/auth/login", new { reason = "lockout" }, ct);
            return (false, "Konto vorübergehend gesperrt.", null, null, false);
        }
        if (!passwords.Verify(password, user.PasswordHash))
        {
            user.FailedLogins++;
            if (user.FailedLogins >= 8) user.LockoutUntil = DateTimeOffset.UtcNow.AddMinutes(15);
            await db.SaveChangesAsync(ct);
            await activity.RecordAsync(user.Id, admin ? "admin_login_failed" : "login_failed", admin ? "admin" : "api", admin ? "/api/admin/login" : "/api/auth/login", new { reason = "password" }, ct);
            return (false, "E-Mail oder Passwort ist falsch.", null, null, false);
        }

        var isStaff = user.Roles.Any(r => RoleNames.Staff.Contains(r.Role));
        if (admin && !isStaff)
        {
            await activity.RecordAsync(user.Id, "admin_login_failed", "admin", "/api/admin/login", new { reason = "not_staff" }, ct);
            return (false, "Keine Verwaltungsberechtigung.", null, null, false);
        }
        if (admin && options.IsDevelopment)
        {
            if (string.IsNullOrWhiteSpace(totp) || totp.Trim() != "123456")
            {
                await activity.RecordAsync(user.Id, "admin_login_failed", "admin", "/api/admin/login", new { reason = "mfa" }, ct);
                return (false, "Bitte den 6-stelligen MFA-Code eingeben.", null, user, true);
            }
        }
        else
        {
            if (admin && user.Roles.Any(r => r.Role == RoleNames.Administrator) && !user.MfaEnabled)
            {
                await activity.RecordAsync(user.Id, "admin_login_failed", "admin", "/api/admin/login", new { reason = "mfa_setup" }, ct);
                return (false, "Für Administratoren ist MFA erforderlich. Bitte MFA zuerst einrichten.", null, user, true);
            }
            if (user.MfaEnabled)
            {
                if (string.IsNullOrWhiteSpace(totp) || user.MfaSecretEncrypted is null)
                {
                    await activity.RecordAsync(user.Id, admin ? "admin_login_failed" : "login_failed", admin ? "admin" : "api", admin ? "/api/admin/login" : "/api/auth/login", new { reason = "mfa_required" }, ct);
                    return (false, "MFA-Code erforderlich.", null, user, true);
                }
                var secret = encryptor.Decrypt(user.MfaSecretEncrypted);
                var totpCalc = new Totp(Base32Encoding.ToBytes(secret));
                if (!totpCalc.VerifyTotp(totp, out _, new VerificationWindow(1, 1)))
                {
                    await activity.RecordAsync(user.Id, admin ? "admin_login_failed" : "login_failed", admin ? "admin" : "api", admin ? "/api/admin/login" : "/api/auth/login", new { reason = "mfa_invalid" }, ct);
                    return (false, "MFA-Code ungültig.", null, user, true);
                }
            }
        }

        user.FailedLogins = 0;
        user.LockoutUntil = null;
        user.LastLoginAt = DateTimeOffset.UtcNow;
        var raw = tokens.NewToken();
        var hours = admin ? options.AdminSessionTtlHours : options.SessionTtlHours;
        db.Sessions.Add(new UserSession
        {
            UserId = user.Id,
            TokenHash = tokens.Hash(raw),
            Kind = admin ? "admin" : "user",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(hours),
            IpHash = ip is null ? null : tokens.Hash(ip)
        });
        await db.SaveChangesAsync(ct);
        await activity.RecordAsync(user.Id, admin ? "admin_login" : "login", admin ? "admin" : "api", admin ? "/api/admin/login" : "/api/auth/login", new { admin }, ct);
        await ops.EventAsync(admin ? "Admin-Login" : "Login", $"E-Mail: {user.Email}\nName: {user.DisplayName}", ct);
        return (true, null, raw, user, false);
    }

    public async Task<AppUser?> ResolveAsync(string? token, string kind, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var hash = tokens.Hash(token);
        var session = await db.Sessions.FirstOrDefaultAsync(x => x.TokenHash == hash && x.Kind == kind && x.RevokedAt == null, ct);
        if (session is null || session.ExpiresAt < DateTimeOffset.UtcNow) return null;
        var user = await db.Users.Include(x => x.Roles).FirstOrDefaultAsync(x => x.Id == session.UserId, ct);
        if (user is null || user.Status is AccountStatus.Deleted or AccountStatus.Locked or AccountStatus.Rejected)
            return null;
        return user;
    }

    public async Task LogoutAsync(string? token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        var hash = tokens.Hash(token);
        var session = await db.Sessions.FirstOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (session is null) return;
        session.RevokedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await activity.RecordAsync(session.UserId, session.Kind == "admin" ? "admin_logout" : "logout", session.Kind == "admin" ? "admin" : "api", session.Kind == "admin" ? "/api/admin/logout" : "/api/auth/logout", new { }, ct);
    }

    public async Task<bool> VerifyEmailAsync(AppUser user, string code, CancellationToken ct = default)
    {
        var hash = tokens.Hash(code.Trim());
        var row = (await db.EmailTokens.Where(x => x.UserId == user.Id && x.Purpose == "verify" && x.UsedAt == null).ToListAsync(ct))
            .OrderByDescending(x => x.ExpiresAt).FirstOrDefault();
        if (row is null || row.ExpiresAt < DateTimeOffset.UtcNow || row.CodeHash != hash) return false;
        row.UsedAt = DateTimeOffset.UtcNow;
        user.EmailVerified = true;
        if (user.Status == AccountStatus.EmailOpen) user.Status = AccountStatus.InReview;
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id, ct);
        if (profile is not null && profile.Status == AccountStatus.EmailOpen) profile.Status = AccountStatus.InReview;
        await db.SaveChangesAsync(ct);
        await ops.EventAsync("E-Mail bestätigt", $"E-Mail: {user.Email}\nName: {user.DisplayName}", ct);
        return true;
    }

    public async Task<(string Secret, string Uri)> BeginMfaAsync(AppUser user, CancellationToken ct = default)
    {
        var secret = Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
        user.MfaSecretEncrypted = encryptor.Encrypt(secret);
        user.MfaEnabled = false;
        await db.SaveChangesAsync(ct);
        return (secret, $"otpauth://totp/ITAIHR:{Uri.EscapeDataString(user.Email)}?secret={secret}&issuer=ITAIHR");
    }

    public async Task<bool> ConfirmMfaAsync(AppUser user, string code, CancellationToken ct = default)
    {
        if (user.MfaSecretEncrypted is null) return false;
        var secret = encryptor.Decrypt(user.MfaSecretEncrypted);
        if (!new Totp(Base32Encoding.ToBytes(secret)).VerifyTotp(code, out _, new VerificationWindow(1, 1))) return false;
        user.MfaEnabled = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> IssueEmailTokenAsync(AppUser user, string purpose, CancellationToken ct = default)
    {
        var raw = tokens.NewToken(24);
        var code = tokens.NewNumericCode();
        db.EmailTokens.Add(new EmailToken
        {
            UserId = user.Id,
            Purpose = purpose,
            TokenHash = tokens.Hash(raw),
            CodeHash = tokens.Hash(code),
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(24)
        });
        var verifyUrl = $"{options.PublicBaseUrl.TrimEnd('/')}/api/auth/verify-email?token={raw}";
        var verifyText = $"Bitte bestätigen Sie Ihre E-Mail-Adresse.\nCode: {code}\nLink: {verifyUrl}";
        var verifyHtml = MailTemplate.Html(options, "E-Mail bestätigen",
            "Bitte bestätigen Sie Ihre E-Mail-Adresse, damit Sie ITAIHR nutzen können. Der Link gilt 24 Stunden.",
            new MailAction("E-Mail bestätigen", verifyUrl), code);
        return await mail.SendAsync(user.Email, "ITAIHR: E-Mail bestätigen", verifyText, verifyHtml, ct);
    }

    public async Task<(bool Ok, string? Error)> ChangePasswordAsync(AppUser user, string newPassword, CancellationToken ct = default)
        => await ChangePasswordAsync(user, null, newPassword, requireCurrent: false, ct);

    public async Task<(bool Ok, string? Error)> ChangePasswordAsync(AppUser user, string? currentPassword, string newPassword, bool requireCurrent, CancellationToken ct = default)
    {
        if (requireCurrent && (string.IsNullOrWhiteSpace(currentPassword) || !passwords.Verify(currentPassword, user.PasswordHash)))
            return (false, "Das aktuelle Passwort ist falsch.");
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 12)
            return (false, "Das Passwort muss mindestens 12 Zeichen haben.");
        user.PasswordHash = passwords.Hash(newPassword);
        var sessions = await db.Sessions.Where(x => x.UserId == user.Id && x.RevokedAt == null).ToListAsync(ct);
        foreach (var session in sessions) session.RevokedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return (true, null);
    }

    public async Task RequestPasswordResetAsync(string email, CancellationToken ct = default)
    {
        email = email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email, ct);
        if (user is null || user.Status is AccountStatus.Deleted or AccountStatus.Locked) return;
        var raw = tokens.NewToken(24);
        db.EmailTokens.Add(new EmailToken
        {
            UserId = user.Id,
            Purpose = "reset",
            TokenHash = tokens.Hash(raw),
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(2)
        });
        await db.SaveChangesAsync(ct);
        var page = options.PublicBaseUrl.TrimEnd('/') + "/konto.html?reset=" + Uri.EscapeDataString(raw);
        var resetText = $"Sie können Ihr Passwort über diesen Link zurücksetzen. Der Link gilt 2 Stunden.\n{page}";
        var resetHtml = MailTemplate.Html(options, "Passwort zurücksetzen",
            "Sie können Ihr Passwort über den folgenden Button zurücksetzen. Der Link gilt 2 Stunden. Wenn Sie das nicht angefordert haben, ignorieren Sie diese E-Mail.",
            new MailAction("Passwort zurücksetzen", page));
        await mail.SendAsync(user.Email, "ITAIHR: Passwort zurücksetzen", resetText, resetHtml, ct);
        await ops.EventAsync("Passwort-Reset angefordert", $"E-Mail: {user.Email}", ct);
    }

    public async Task<(bool Ok, string? Error)> ResetPasswordAsync(string token, string newPassword, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return (false, "Link ungültig.");
        var hash = tokens.Hash(token);
        var row = await db.EmailTokens.Where(x => x.TokenHash == hash && x.Purpose == "reset" && x.UsedAt == null)
            .FirstOrDefaultAsync(ct);
        if (row is null || row.ExpiresAt < DateTimeOffset.UtcNow) return (false, "Link ungültig oder abgelaufen.");
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == row.UserId, ct);
        if (user is null) return (false, "Link ungültig.");
        var (ok, error) = await ChangePasswordAsync(user, newPassword, ct);
        if (!ok) return (false, error);
        row.UsedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return (true, null);
    }

    public async Task<bool> VerifyEmailByTokenAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        var hash = tokens.Hash(token);
        var row = await db.EmailTokens.Where(x => x.TokenHash == hash && x.Purpose == "verify" && x.UsedAt == null)
            .FirstOrDefaultAsync(ct);
        if (row is null || row.ExpiresAt < DateTimeOffset.UtcNow) return false;
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == row.UserId, ct);
        if (user is null) return false;
        row.UsedAt = DateTimeOffset.UtcNow;
        user.EmailVerified = true;
        if (user.Status == AccountStatus.EmailOpen) user.Status = AccountStatus.InReview;
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id, ct);
        if (profile is not null && profile.Status == AccountStatus.EmailOpen) profile.Status = AccountStatus.InReview;
        await db.SaveChangesAsync(ct);
        await ops.EventAsync("E-Mail bestätigt", $"E-Mail: {user.Email}\nName: {user.DisplayName}", ct);
        return true;
    }
}
