using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace Itaihr.Core.Security;

public sealed class PasswordHasher
{
    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Derive(password, salt);
        return $"argon2id${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string stored)
    {
        var parts = stored.Split('$');
        if (parts.Length != 3 || parts[0] != "argon2id") return false;
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Derive(password, salt);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static byte[] Derive(string password, byte[] salt)
    {
        using var argon = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            DegreeOfParallelism = 2,
            MemorySize = 65536,
            Iterations = 3
        };
        return argon.GetBytes(32);
    }
}

public sealed class TokenHasher
{
    public string Hash(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }

    public string NewToken(int bytes = 32) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public string NewNumericCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
}

public sealed class FieldEncryptor
{
    private readonly Dictionary<int, byte[]> _keys;
    private readonly int _current;

    public FieldEncryptor(IReadOnlyDictionary<int, byte[]> keys, int currentVersion)
    {
        if (!keys.ContainsKey(currentVersion))
            throw new InvalidOperationException("Aktueller Verschlüsselungsschlüssel fehlt.");
        _keys = keys.ToDictionary(x => x.Key, x => x.Value);
        _current = currentVersion;
    }

    public string Encrypt(string plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_keys[_current], 16);
        aes.Encrypt(nonce, plain, cipher, tag);
        return $"v{_current}.{Convert.ToBase64String(nonce)}.{Convert.ToBase64String(cipher)}.{Convert.ToBase64String(tag)}";
    }

    public string Decrypt(string payload)
    {
        var parts = payload.Split('.');
        if (parts.Length != 4 || !parts[0].StartsWith('v'))
            throw new CryptographicException("Ungültiges Chiffrat.");
        var version = int.Parse(parts[0][1..]);
        if (!_keys.TryGetValue(version, out var key))
            throw new CryptographicException("Schlüsselversion unbekannt.");
        var nonce = Convert.FromBase64String(parts[1]);
        var cipher = Convert.FromBase64String(parts[2]);
        var tag = Convert.FromBase64String(parts[3]);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
