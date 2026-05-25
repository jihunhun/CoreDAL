using System;
using System.Text.RegularExpressions;

namespace CoreDAL.DataAccess.Configuration
{
    /// <summary>
    /// 프로시저 네이밍 규칙
    /// 파라미터 클래스 이름을 프로시저 이름으로 자동 변환
    /// </summary>
    public class ProcedureNamingConvention
    {
        /// <summary>
        /// 프로시저 접두사 (예: "usp_", "sp_", "proc_")
        /// </summary>
        public string Prefix { get; set; } = "usp_";

        /// <summary>
        /// 기본 스키마 (SQL Server: dbo, Oracle: 소유자)
        /// </summary>
        public string? DefaultSchema { get; set; } = "dbo";

        /// <summary>
        /// 파라미터 클래스 접미사 제거 (예: "Params", "Parameters")
        /// </summary>
        public string[] SuffixesToRemove { get; set; } = new[] { "Params", "Parameters", "Parameter" };

        /// <summary>
        /// 케이스 변환 전략
        /// </summary>
        public NamingCase Case { get; set; } = NamingCase.PascalCase;

        /// <summary>
        /// 클래스 이름을 프로시저 이름으로 변환
        /// </summary>
        /// <param name="className">파라미터 클래스 이름</param>
        /// <returns>프로시저 이름</returns>
        public string ConvertToProcedureName(string className)
        {
            if (string.IsNullOrWhiteSpace(className))
                throw new ArgumentException("Class name cannot be null or empty", nameof(className));

            // 접미사 제거
            var procedureName = className;
            foreach (var suffix in SuffixesToRemove)
            {
                if (procedureName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    procedureName = procedureName.Substring(0, procedureName.Length - suffix.Length);
                    break;
                }
            }

            // 케이스 변환
            procedureName = Case switch
            {
                NamingCase.PascalCase => procedureName,
                NamingCase.CamelCase => char.ToLowerInvariant(procedureName[0]) + procedureName.Substring(1),
                NamingCase.SnakeCase => ToSnakeCase(procedureName),
                NamingCase.UpperCase => procedureName.ToUpperInvariant(),
                NamingCase.LowerCase => procedureName.ToLowerInvariant(),
                _ => procedureName
            };

            // 접두사 추가
            return Prefix + procedureName;
        }

        /// <summary>
        /// 전체 프로시저 이름 생성 (스키마 포함)
        /// </summary>
        public string GetFullProcedureName(string className, string? schema = null)
        {
            var procedureName = ConvertToProcedureName(className);
            var schemaToUse = schema ?? DefaultSchema;

            return string.IsNullOrWhiteSpace(schemaToUse)
                ? procedureName
                : $"{schemaToUse}.{procedureName}";
        }

        /// <summary>
        /// PascalCase를 snake_case로 변환
        /// </summary>
        private static string ToSnakeCase(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            var result = Regex.Replace(input, "([a-z0-9])([A-Z])", "$1_$2");
            return result.ToLowerInvariant();
        }
    }

    /// <summary>
    /// 네이밍 케이스 전략
    /// </summary>
    public enum NamingCase
    {
        /// <summary>
        /// PascalCase (기본값)
        /// 예: GetProducts
        /// </summary>
        PascalCase,

        /// <summary>
        /// camelCase
        /// 예: getProducts
        /// </summary>
        CamelCase,

        /// <summary>
        /// snake_case
        /// 예: get_products
        /// </summary>
        SnakeCase,

        /// <summary>
        /// UPPERCASE
        /// 예: GETPRODUCTS
        /// </summary>
        UpperCase,

        /// <summary>
        /// lowercase
        /// 예: getproducts
        /// </summary>
        LowerCase
    }
}
