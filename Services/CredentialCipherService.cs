using System.Security.Cryptography;
using System.Text;

namespace it_ops_backend.Services;

/// <summary>
/// Cifrado simétrico AES-256-CBC con IV aleatorio por registro para proteger
/// contraseñas de sesiones/correos de estaciones en base de datos.
/// </summary>
public class CredentialCipherService
{
    private const string Prefix = "enc:v1:";
    private readonly byte[] _key;

    public CredentialCipherService(IConfiguration configuration)
    {
        var secret = configuration["Credentials:EncryptionKey"]
                     ?? Environment.GetEnvironmentVariable("CREDENTIALS_ENCRYPTION_KEY")
                     ?? configuration["Jwt:Secret"]
                     ?? Environment.GetEnvironmentVariable("JWT_SECRET")
                     ?? "super-secret-key-cambiar-en-produccion-it-ops-2026";

        _key = SHA256.HashData(Encoding.UTF8.GetBytes($"limatambo-cred-vault::{secret}"));
    }

    public string? Encrypt(string? plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return null;

        using var aes = Aes.Create();
        aes.Key = _key;
        aes.GenerateIV();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        return $"{Prefix}{Convert.ToBase64String(aes.IV)}:{Convert.ToBase64String(cipherBytes)}";
    }

    public string? Decrypt(string? stored)
    {
        if (string.IsNullOrEmpty(stored)) return null;
        if (!stored.StartsWith(Prefix, StringComparison.Ordinal)) return stored;

        try
        {
            var payload = stored.Substring(Prefix.Length);
            var parts = payload.Split(':', 2);
            if (parts.Length != 2) return null;

            var iv = Convert.FromBase64String(parts[0]);
            var cipherBytes = Convert.FromBase64String(parts[1]);

            using var aes = Aes.Create();
            aes.Key = _key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch
        {
            return null;
        }
    }
}
