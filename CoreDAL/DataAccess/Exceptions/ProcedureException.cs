using System;

namespace CoreDAL.DataAccess.Exceptions
{
    /// <summary>
    /// 프로시저 실행 관련 기본 예외 클래스
    /// </summary>
    public class ProcedureException : Exception
    {
        public string? ProcedureName { get; set; }

        public ProcedureException() : base() { }

        public ProcedureException(string message) : base(message) { }

        public ProcedureException(string message, Exception innerException)
            : base(message, innerException) { }

        public ProcedureException(string procedureName, string message)
            : base(message)
        {
            ProcedureName = procedureName;
        }

        public ProcedureException(string procedureName, string message, Exception innerException)
            : base(message, innerException)
        {
            ProcedureName = procedureName;
        }
    }

    /// <summary>
    /// 프로시저를 찾을 수 없을 때 발생하는 예외
    /// </summary>
    public class ProcedureNotFoundException : ProcedureException
    {
        public ProcedureNotFoundException(string procedureName)
            : base(procedureName, $"Stored procedure '{procedureName}' not found in the database.")
        {
        }

        public ProcedureNotFoundException(string procedureName, Exception innerException)
            : base(procedureName, $"Stored procedure '{procedureName}' not found in the database.", innerException)
        {
        }
    }

    /// <summary>
    /// 프로시저 실행 중 오류가 발생했을 때 발생하는 예외
    /// </summary>
    public class ProcedureExecutionException : ProcedureException
    {
        public int? ErrorNumber { get; set; }
        public int? ErrorState { get; set; }
        public int? ErrorSeverity { get; set; }

        public ProcedureExecutionException(string procedureName, string message)
            : base(procedureName, message)
        {
        }

        public ProcedureExecutionException(string procedureName, string message, Exception innerException)
            : base(procedureName, message, innerException)
        {
        }

        public ProcedureExecutionException(
            string procedureName,
            string message,
            int errorNumber,
            int errorState,
            int errorSeverity)
            : base(procedureName, message)
        {
            ErrorNumber = errorNumber;
            ErrorState = errorState;
            ErrorSeverity = errorSeverity;
        }
    }

    /// <summary>
    /// 프로시저 파라미터 관련 오류가 발생했을 때 발생하는 예외
    /// </summary>
    public class ProcedureParameterException : ProcedureException
    {
        public string? ParameterName { get; set; }

        public ProcedureParameterException(string message)
            : base(message)
        {
        }

        public ProcedureParameterException(string procedureName, string parameterName, string message)
            : base(procedureName, $"Parameter '{parameterName}': {message}")
        {
            ParameterName = parameterName;
        }

        public ProcedureParameterException(string procedureName, string parameterName, string message, Exception innerException)
            : base(procedureName, $"Parameter '{parameterName}': {message}", innerException)
        {
            ParameterName = parameterName;
        }

        public ProcedureParameterException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
