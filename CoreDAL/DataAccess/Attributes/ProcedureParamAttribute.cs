using System;
using System.Data;
using CoreDAL.DataAccess.Enums;

namespace CoreDAL.DataAccess.Attributes
{
    /// <summary>
    /// 프로시저 파라미터를 정의하는 속성
    /// </summary>
    /// <example>
    /// [ProcedureParam("@ProductId")]
    /// public int ProductId { get; set; }
    ///
    /// [ProcedureParam("@Name", Size = 100, IsRequired = true)]
    /// public string Name { get; set; }
    /// </example>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class ProcedureParamAttribute : Attribute
    {
        /// <summary>
        /// 파라미터 이름 (@ 접두사 포함)
        /// null인 경우 속성 이름을 사용합니다
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// 파라미터 방향 (Input, Output, InputOutput, ReturnValue)
        /// </summary>
        public ProcedureParameterDirection Direction { get; set; } = ProcedureParameterDirection.Input;

        /// <summary>
        /// 파라미터 크기 (문자열, 바이너리용)
        /// </summary>
        public int? Size { get; set; }

        /// <summary>
        /// 데이터베이스 타입
        /// </summary>
        public DbType? DbType { get; set; }

        /// <summary>
        /// 정밀도 (Decimal, Numeric용)
        /// </summary>
        public byte? Precision { get; set; }

        /// <summary>
        /// 소수점 자릿수 (Decimal, Numeric용)
        /// </summary>
        public byte? Scale { get; set; }

        /// <summary>
        /// 필수 파라미터 여부
        /// true인 경우 null 값이면 예외 발생
        /// </summary>
        public bool IsRequired { get; set; } = false;

        /// <summary>
        /// 기본 생성자
        /// </summary>
        public ProcedureParamAttribute() { }

        /// <summary>
        /// 파라미터 이름을 지정하는 생성자
        /// </summary>
        public ProcedureParamAttribute(string name)
        {
            Name = name;
        }
    }

    /// <summary>
    /// OUTPUT 파라미터를 정의하는 속성
    /// </summary>
    /// <example>
    /// [ProcedureOutput("@NewId")]
    /// public int? NewId { get; set; }
    /// </example>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class ProcedureOutputAttribute : Attribute
    {
        public string? Name { get; set; }
        public int? Size { get; set; }
        public DbType? DbType { get; set; }

        public ProcedureOutputAttribute() { }

        public ProcedureOutputAttribute(string name)
        {
            Name = name;
        }
    }

    /// <summary>
    /// RETURN VALUE를 받는 속성
    /// </summary>
    /// <example>
    /// [ProcedureReturn]
    /// public int? ReturnCode { get; set; }
    /// </example>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class ProcedureReturnAttribute : Attribute
    {
    }

    /// <summary>
    /// 프로시저 매핑에서 제외할 속성
    /// </summary>
    /// <example>
    /// [ProcedureIgnore]
    /// public string HelperProperty { get; set; }
    /// </example>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class ProcedureIgnoreAttribute : Attribute
    {
    }

    /// <summary>
    /// 프로시저 결과 매핑 전용 속성
    /// SELECT 결과의 컬럼을 프로퍼티에 매핑합니다.
    /// 
    /// 이 어트리뷰트는 TParameter 단일 제네릭 실행 방식에서 사용됩니다.
    /// - 입력 파라미터가 아닌 결과 값만 받을 프로퍼티에 사용
    /// - 프로시저의 SELECT 결과 컬럼과 프로퍼티를 자동 매핑
    /// - 컬럼명이 프로퍼티명과 다른 경우 명시적으로 지정 가능
    /// 
    /// 참고: 어트리뷰트가 없는 프로퍼티도 자동으로 결과 매핑 대상이 됩니다.
    /// </summary>
    /// <remarks>
    /// Convention 기반 매핑 규칙:
    /// - [ProcedureParam] 있음: 입력 파라미터로 전송 + 결과 매핑
    /// - [ProcedureResult] 있음: 결과 매핑 전용 (입력 전송 안함)
    /// - 어트리뷰트 없음: 결과 매핑 전용 (기본 동작)
    /// - [ProcedureIgnore] 있음: 입력/출력 모두 제외
    /// </remarks>
    /// <example>
    /// <code>
    /// [Procedure("usp_GetUserById")]
    /// public class GetUserParams : ProcedureParameter
    /// {
    ///     [ProcedureParam("@UserId")]
    ///     public int UserId { get; set; }  // 입력 + 결과 매핑
    ///     
    ///     [ProcedureResult]
    ///     public string? UserName { get; set; }  // 결과만 매핑
    ///     
    ///     [ProcedureResult("email_address")]
    ///     public string? Email { get; set; }  // 컬럼명이 다른 경우
    ///     
    ///     public DateTime? CreatedAt { get; set; }  // 어트리뷰트 없어도 결과 매핑
    ///     
    ///     [ProcedureIgnore]
    ///     public bool IsLoaded => UserName != null;  // 제외
    /// }
    /// 
    /// // 사용 예시
    /// var param = new GetUserParams { UserId = 123 };
    /// await executor.ExecuteAsync(param);
    /// Console.WriteLine(param.UserName);  // 자동 매핑된 결과
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class ProcedureResultAttribute : Attribute
    {
        /// <summary>
        /// 매핑할 컬럼 이름
        /// null이면 프로퍼티 이름을 그대로 사용합니다.
        /// 대소문자 구분 없이 매칭됩니다.
        /// </summary>
        public string? ColumnName { get; set; }

        /// <summary>
        /// 기본 생성자
        /// 프로퍼티 이름과 동일한 컬럼명을 사용합니다.
        /// </summary>
        public ProcedureResultAttribute() { }

        /// <summary>
        /// 컬럼 이름을 명시적으로 지정하는 생성자
        /// 프로퍼티명과 DB 컬럼명이 다를 때 사용합니다.
        /// </summary>
        /// <param name="columnName">매핑할 DB 컬럼 이름</param>
        public ProcedureResultAttribute(string columnName)
        {
            ColumnName = columnName;
        }
    }
}
