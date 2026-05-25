using System.Security.Cryptography;
using System.Text;
using CoreDAL.Security.Options;

namespace CoreDAL.Security;

/// <summary>
/// BCL AES를 사용하는 연결 문자열 암복호화 구현체
/// 기존 CryptoManager.AesCryptoProvider와 동일한 AES-256/CBC/PKCS7 사양을 사용하므로
/// 기존 ENC: 접두사 연결 문자열과 100% 호환됩니다.
///
/// 암호화 데이터 형식: "ENC:Base64(IV):Base64(EncryptedData)"
/// - IV: AES-128 (16 bytes), CBC 모드에서 각 암호화마다 랜덤 생성
/// - Key: SHA-256 파생 (32 bytes)
/// - Padding: PKCS7
/// </summary>
public class AesConnectionStringProtector : IConnectionStringProtector
{
    private const string EncPrefix = "ENC:";
    private readonly byte[] _key;

    public AesConnectionStringProtector(CoreDALSecurityOptions options)
    {
        if (options == null)
            throw new ArgumentNullException(nameof(options));

        options.Validate();
        _key = DeriveKey(options.EncryptionKey);
    }

    /// <inheritdoc />
    public string Encrypt(string plainText)
    {
        if (plainText == null)
            throw new ArgumentNullException(nameof(plainText));

        if (IsEncrypted(plainText))
            return plainText;

        using var aes = Aes.Create();
        aes.Key = _key;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        byte[] iv = aes.IV;

        using var encryptor = aes.CreateEncryptor(aes.Key, iv);
        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] encryptedBytes = PerformTransform(plainBytes, encryptor);

        return $"{EncPrefix}{Convert.ToBase64String(iv)}:{Convert.ToBase64String(encryptedBytes)}";
    }

    /// <inheritdoc />
    public string Decrypt(string maybeEncryptedText)
    {
        if (maybeEncryptedText == null)
            throw new ArgumentNullException(nameof(maybeEncryptedText));

        if (!IsEncrypted(maybeEncryptedText))
            return maybeEncryptedText;

        var withoutPrefix = maybeEncryptedText.Substring(EncPrefix.Length);
        var parts = withoutPrefix.Split(':');

        if (parts.Length != 2)
            throw new FormatException($"Invalid encrypted format. Expected 'ENC:Base64IV:Base64Data', got: {maybeEncryptedText}");

        try
        {
            byte[] iv = Convert.FromBase64String(parts[0]);
            byte[] encryptedBytes = Convert.FromBase64String(parts[1]);

            using var aes = Aes.Create();
            aes.Key = _key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
            byte[] decryptedBytes = PerformTransform(encryptedBytes, decryptor);

            return Encoding.UTF8.GetString(decryptedBytes);
        }
        catch (FormatException)
        {
            throw new FormatException($"Invalid Base64 data in encrypted connection string: {maybeEncryptedText}");
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                "Decryption failed. The encryption key may not match the one used to encrypt this connection string.",
                ex);
        }
    }

    /// <inheritdoc />
    public bool IsEncrypted(string text)
    {
        return !string.IsNullOrEmpty(text) && text.StartsWith(EncPrefix, StringComparison.Ordinal);
    }

    private static byte[] PerformTransform(byte[] data, ICryptoTransform transform)
    {
        using var ms = new MemoryStream();
        using var cs = new CryptoStream(ms, transform, CryptoStreamMode.Write);
        cs.Write(data, 0, data.Length);
        cs.FlushFinalBlock();
        return ms.ToArray();
    }

    private static byte[] DeriveKey(string password)
    {
        using var sha256 = SHA256.Create();
        return sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
    }
}
