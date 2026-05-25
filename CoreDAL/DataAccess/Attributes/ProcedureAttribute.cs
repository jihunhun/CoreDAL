using System;

namespace CoreDAL.DataAccess.Attributes
{
    /// <summary>
    /// 프로시저 정보를 정의하는 속성
    /// 파라미터 클래스에 적용하여 실행할 프로시저를 지정합니다
    /// </summary>
    /// <example>
    /// [Procedure("usp_GetProducts")]
    /// public class GetProductsParams : ProcedureParameter { }
    ///
    /// [Procedure("dbo", "usp_GetOrders")]
    /// public class GetOrdersParams : ProcedureParameter { }
    /// </example>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public class ProcedureAttribute : Attribute
    {
        /// <summary>
        /// 프로시저 이름
        /// null인 경우 클래스 이름에서 자동 생성됩니다
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// 스키마 이름 (SQL Server: dbo, Oracle: 소유자)
        /// </summary>
        public string? Schema { get; set; }

        /// <summary>
        /// 프로시저 설명 (문서화용)
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// 명령 타임아웃 (초 단위)
        /// </summary>
        public int? CommandTimeout { get; set; }

        /// <summary>
        /// 기본 생성자
        /// </summary>
        public ProcedureAttribute() { }

        /// <summary>
        /// 프로시저 이름을 지정하는 생성자
        /// </summary>
        public ProcedureAttribute(string name)
        {
            Name = name;
        }

        /// <summary>
        /// 스키마와 프로시저 이름을 지정하는 생성자
        /// </summary>
        public ProcedureAttribute(string schema, string name)
        {
            Schema = schema;
            Name = name;
        }
    }
}
