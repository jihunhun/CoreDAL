namespace CoreDAL.DataAccess.Enums
{
    /// <summary>
    /// 저장 프로시저를 지원하는 데이터베이스 타입
    /// </summary>
    public enum DatabaseType
    {
        /// <summary>
        /// Microsoft SQL Server
        /// </summary>
        SqlServer,

        /// <summary>
        /// Oracle Database
        /// </summary>
        Oracle
    }

    /// <summary>
    /// 프로시저 파라미터 방향
    /// </summary>
    public enum ProcedureParameterDirection
    {
        /// <summary>
        /// 입력 파라미터 (기본값)
        /// </summary>
        Input = 0,

        /// <summary>
        /// 출력 파라미터
        /// </summary>
        Output = 1,

        /// <summary>
        /// 입출력 파라미터
        /// </summary>
        InputOutput = 2,

        /// <summary>
        /// 반환 값
        /// </summary>
        ReturnValue = 3
    }
}
