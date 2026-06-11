using System.Security.Cryptography;
using System.Text;

namespace KapoorPis.Data.Auth;

/// <summary>
/// Byte-identical port of the legacy <c>App_Code/Crypto.cs</c>. The frozen
/// login stored procedure <c>ED_System_Login_WithoutPassword</c> compares the
/// AES-encrypted Base64 of the username/password, so the new API must produce
/// exactly the same ciphertext the Web Forms app did.
///
/// Legacy algorithm: RijndaelManaged (AES-256-CBC, PKCS7) with Key+IV derived
/// sequentially from Rfc2898DeriveBytes("supersecret", fixed ASCII salt,
/// 1000 iterations, SHA1) — all .NET Framework defaults, pinned explicitly here.
/// </summary>
public static class LegacyCrypto
{
    private static readonly byte[] Salt = Encoding.ASCII.GetBytes("Ent3r your oWn S@lt v@lu# h#r3");
    private const string EncryptionPassword = "supersecret";

    public static string EncryptData(string plainText)
    {
        using var aes = CreateAlgorithm();
        using var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
        var bytes = Encoding.UTF8.GetBytes(plainText);
        return Convert.ToBase64String(encryptor.TransformFinalBlock(bytes, 0, bytes.Length));
    }

    public static string DecryptData(string encryptedText)
    {
        using var aes = CreateAlgorithm();
        using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        var bytes = Convert.FromBase64String(encryptedText);
        return Encoding.UTF8.GetString(decryptor.TransformFinalBlock(bytes, 0, bytes.Length));
    }

    /// <summary>Decrypt that tolerates plaintext/garbage input (legacy data is inconsistent).</summary>
    public static string TryDecryptData(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        try
        {
            return DecryptData(value);
        }
        catch (FormatException)
        {
            return value;
        }
        catch (CryptographicException)
        {
            return value;
        }
    }

    private static Aes CreateAlgorithm()
    {
        // Rfc2898DeriveBytes with .NET Framework defaults: 1000 iterations, SHA1.
        // Sequential GetBytes calls (32 then 16) continue the same derived
        // stream, exactly like the legacy code.
#pragma warning disable SYSLIB0060 // parity with legacy ciphertext requires the streaming KDF instance
        using var kdf = new Rfc2898DeriveBytes(EncryptionPassword, Salt, 1000, HashAlgorithmName.SHA1);
#pragma warning restore SYSLIB0060
        var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = kdf.GetBytes(32);
        aes.IV = kdf.GetBytes(16);
        return aes;
    }
}
