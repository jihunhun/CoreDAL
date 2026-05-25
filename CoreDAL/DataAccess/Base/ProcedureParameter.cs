using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using CoreDAL.DataAccess.Attributes;

namespace CoreDAL.DataAccess.Base
{
    /// <summary>
    /// 프로시저 파라미터의 베이스 클래스
    /// 모든 파라미터 클래스는 이 클래스를 상속받아야 합니다
    /// </summary>
    /// <example>
    /// [Procedure("usp_GetProducts")]
    /// public class GetProductsParams : ProcedureParameter
    /// {
    ///     [ProcedureParam("@CategoryId")]
    ///     public int? CategoryId { get; set; }
    /// }
    /// </example>
    public abstract class ProcedureParameter
    {
        /// <summary>
        /// 파라미터 유효성 검증
        /// Data Annotations를 사용한 자동 검증
        /// </summary>
        /// <returns>검증 결과</returns>
        public virtual ValidationResult Validate()
        {
            var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            var context = new ValidationContext(this);

            var isValid = Validator.TryValidateObject(this, context, validationResults, validateAllProperties: true);

            // 커스텀 검증 실행
            ValidateCustomRules(validationResults);

            if (validationResults.Count > 0)
            {
                return ValidationResult.Failed(
                    validationResults.Select(v => v.ErrorMessage ?? "Unknown error").ToList()
                );
            }

            return ValidationResult.Success();
        }

        /// <summary>
        /// 커스텀 검증 로직
        /// 파생 클래스에서 오버라이드하여 복잡한 검증 구현
        /// </summary>
        /// <param name="errors">에러 목록</param>
        protected virtual void ValidateCustomRules(List<System.ComponentModel.DataAnnotations.ValidationResult> errors)
        {
            // 파생 클래스에서 구현
        }
    }

    /// <summary>
    /// 페이징을 지원하는 프로시저 파라미터 베이스 클래스
    /// </summary>
    /// <example>
    /// [Procedure("usp_SearchProducts")]
    /// public class SearchProductsParams : PagedProcedureParameter
    /// {
    ///     [ProcedureParam("@SearchText")]
    ///     public string? SearchText { get; set; }
    /// }
    /// </example>
    public abstract class PagedProcedureParameter : ProcedureParameter
    {
        private int _pageNumber = 1;
        private int _pageSize = 20;

        /// <summary>
        /// 페이지 번호 (1부터 시작)
        /// </summary>
        [ProcedureParam("@PageNumber")]
        [Range(1, int.MaxValue, ErrorMessage = "PageNumber must be greater than 0")]
        public int PageNumber
        {
            get => _pageNumber;
            set => _pageNumber = value < 1 ? 1 : value;
        }

        /// <summary>
        /// 페이지 크기 (1-100)
        /// </summary>
        [ProcedureParam("@PageSize")]
        [Range(1, 100, ErrorMessage = "PageSize must be between 1 and 100")]
        public int PageSize
        {
            get => _pageSize;
            set
            {
                if (value < 1) _pageSize = 1;
                else if (value > 100) _pageSize = 100;
                else _pageSize = value;
            }
        }

        /// <summary>
        /// 총 레코드 수 (OUTPUT 파라미터로 받음)
        /// </summary>
        [ProcedureOutput("@TotalCount")]
        public int? TotalCount { get; set; }

        /// <summary>
        /// OFFSET 계산 (헬퍼 속성, DB에 전달되지 않음)
        /// </summary>
        [ProcedureIgnore]
        public int Offset => (PageNumber - 1) * PageSize;
    }

    /// <summary>
    /// 검증 결과 클래스
    /// </summary>
    public class ValidationResult
    {
        public bool IsValid { get; set; }
        public List<string> Errors { get; set; } = new();

        public static ValidationResult Success() => new() { IsValid = true };

        public static ValidationResult Failed(List<string> errors) =>
            new() { IsValid = false, Errors = errors };

        public override string ToString()
        {
            return IsValid ? "Valid" : $"Invalid: {string.Join(", ", Errors)}";
        }
    }
}
