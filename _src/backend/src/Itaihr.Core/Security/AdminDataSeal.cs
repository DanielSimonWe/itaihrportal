using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Itaihr.Core.Security;

/// <summary>
/// Versiegelt Aktivitätsdetails mit dem öffentlichen Audit-Schlüssel.
/// Öffnen nur mit dem privaten Schlüssel. Standardverfahren: RSA-OAEP-SHA256 + AES-GCM.
/// </summary>
public interface IAdminDataSeal
{
    bool CanSeal { get; }
    bool CanOpen { get; }
    string Seal(object payload);
    string? TryOpen(string? ciphertext);
}

public sealed class AdminDataSeal : IAdminDataSeal
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly RSA? _pub;
    private readonly RSA? _priv;

    public AdminDataSeal(AppOptions options)
    {
        var dir = string.IsNullOrWhiteSpace(options.AuditKeyDirectory)
            ? Path.Combine("var", "audit")
            : options.AuditKeyDirectory;
        Directory.CreateDirectory(dir);
        var pubPath = Path.Combine(dir, "audit_pub.pem");
        var privPath = Path.Combine(dir, "audit_priv.pem");
        var mayCreate = options.IsDevelopment
                        || options.EnvironmentName.Equals("test", StringComparison.OrdinalIgnoreCase);
        if (mayCreate && (!File.Exists(pubPath) || !File.Exists(privPath)))
            CreateKeyPair(pubPath, privPath);

        _pub = Load(pubPath, Public: true);
        _priv = Load(privPath, Public: false);
    }

    public bool CanSeal => _pub is not null;
    public bool CanOpen => _priv is not null;

    public string Seal(object payload)
    {
        if (_pub is null)
            throw new InvalidOperationException("Audit-Public-Key fehlt.");

        var plain = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, JsonOpts));
        var aesKey = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(aesKey, 16))
            aes.Encrypt(nonce, plain, cipher, tag);

        var wrapped = _pub.Encrypt(aesKey, RSAEncryptionPadding.OaepSHA256);
        if (wrapped.Length > ushort.MaxValue)
            throw new InvalidOperationException("RSA-Wrap zu groß.");
        var final = new byte[2 + wrapped.Length + nonce.Length + tag.Length + cipher.Length];
        final[0] = (byte)(wrapped.Length & 0xff);
        final[1] = (byte)((wrapped.Length >> 8) & 0xff);
        var o = 2;
        Buffer.BlockCopy(wrapped, 0, final, o, wrapped.Length); o += wrapped.Length;
        Buffer.BlockCopy(nonce, 0, final, o, nonce.Length); o += nonce.Length;
        Buffer.BlockCopy(tag, 0, final, o, tag.Length); o += tag.Length;
        Buffer.BlockCopy(cipher, 0, final, o, cipher.Length);
        return "a1:" + Convert.ToBase64String(final);
    }

    public string? TryOpen(string? ciphertext)
    {
        if (_priv is null || string.IsNullOrWhiteSpace(ciphertext)) return null;
        if (!ciphertext.StartsWith("a1:", StringComparison.Ordinal)) return null;
        try
        {
            var final = Convert.FromBase64String(ciphertext[3..]);
            if (final.Length < 2 + 12 + 16 + 1) return null;
            var wrapLen = final[0] | (final[1] << 8);
            if (final.Length < 2 + wrapLen + 12 + 16) return null;
            var wrapped = final.AsSpan(2, wrapLen).ToArray();
            var nonce = final.AsSpan(2 + wrapLen, 12);
            var tag = final.AsSpan(2 + wrapLen + 12, 16);
            var cipher = final.AsSpan(2 + wrapLen + 12 + 16);
            var aesKey = _priv.Decrypt(wrapped, RSAEncryptionPadding.OaepSHA256);
            var plain = new byte[cipher.Length];
            using var aes = new AesGcm(aesKey, 16);
            aes.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static void CreateKeyPair(string pubPath, string privPath)
    {
        using var rsa = RSA.Create(2048);
        File.WriteAllText(privPath, rsa.ExportRSAPrivateKeyPem());
        File.WriteAllText(pubPath, rsa.ExportRSAPublicKeyPem());
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(privPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.SetUnixFileMode(pubPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }
    }

    private static RSA? Load(string path, bool Public)
    {
        if (!File.Exists(path)) return null;
        var rsa = RSA.Create();
        var pem = File.ReadAllText(path);
        if (Public) rsa.ImportFromPem(pem);
        else rsa.ImportFromPem(pem);
        return rsa;
    }
}
