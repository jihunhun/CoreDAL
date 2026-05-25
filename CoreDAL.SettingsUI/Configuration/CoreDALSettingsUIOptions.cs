namespace CoreDAL.SettingsUI.Configuration
{
    /// <summary>
    /// CoreDAL Settings UI 옵션 설정
    /// </summary>
    public class CoreDALSettingsUIOptions
    {
        /// <summary>
        /// UI 접근 경로 (예: "coredal-settings")
        /// </summary>
        public string RoutePrefix { get; set; } = "coredal-settings";

        /// <summary>
        /// appsettings.json 파일 경로
        /// </summary>
        public string SettingsFilePath { get; set; } = "appsettings.json";

        /// <summary>
        /// 로컬 IP(127.0.0.1, ::1)에서만 접근 허용
        /// </summary>
        public bool LocalHostOnly { get; set; } = true;

        /// <summary>
        /// 읽기 전용 모드 (운영 환경용 - 수정/삭제 불가)
        /// </summary>
        public bool ReadOnlyMode { get; set; } = false;

        /// <summary>
        /// UI 제목
        /// </summary>
        public string Title { get; set; } = "CoreDAL Settings";

        /// <summary>
        /// 연결 문자열 암호화 활성화 (CoreDAL.Security IConnectionStringProtector 사용)
        /// </summary>
        public bool EnableConnectionStringEncryption { get; set; } = false;

        /// <summary>
        /// 화면 표시 시 비밀번호 마스킹 (기본값: true)
        /// </summary>
        public bool MaskPasswordInDisplay { get; set; } = true;
    }
}
