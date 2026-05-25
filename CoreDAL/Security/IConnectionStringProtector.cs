namespace CoreDAL.Security;

/// <summary>
/// 연결 문자열 암복호화 인터페이스
/// ENC: 접두사를 사용하는 기존 방식과 100% 호환됩니다.
/// </summary>
public interface IConnectionStringProtector
{
    /// <summary>
    /// 평문 텍스트를 암호화합니다.
    /// </summary>
    /// <param name="plainText">암호화할 평문</param>
    /// <returns>암호화된 텍스트 (ENC: 접두사 포함)</returns>
    string Encrypt(string plainText);

    /// <summary>
    /// 암호화된 텍스트를 복호화합니다.
    /// ENC: 접두사가 없으면 평문 그대로 반환합니다.
    /// </summary>
    /// <param name="maybeEncryptedText">복호화할 텍스트 (ENC: 접두사 있을 수도 없을 수도 있음)</param>
    /// <returns>복호화된 평문</returns>
    string Decrypt(string maybeEncryptedText);

    /// <summary>
    /// 텍스트가 ENC: 접두사를 가진 암호화된 값인지 확인합니다.
    /// </summary>
    /// <param name="text">확인할 텍스트</param>
    /// <returns>암호화된 값이면 true</returns>
    bool IsEncrypted(string text);
}
