using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoreDAL.DataAccess.Attributes;
using CoreDAL.DataAccess.Enums;

namespace CoreDAL.DataAccess.Registry
{
    /// <summary>
    /// 프로시저 메타데이터
    /// Reflection을 통해 파라미터 클래스의 정보를 캐싱
    /// </summary>
    public class ProcedureMetadata
    {
        /// <summary>
        /// 파라미터 타입
        /// </summary>
        public Type ParameterType { get; set; } = null!;

        /// <summary>
        /// 프로시저 이름
        /// </summary>
        public string ProcedureName { get; set; } = string.Empty;

        /// <summary>
        /// 스키마 이름
        /// </summary>
        public string? Schema { get; set; }

        /// <summary>
        /// 전체 프로시저 이름 (스키마 포함)
        /// </summary>
        public string FullProcedureName => string.IsNullOrWhiteSpace(Schema)
            ? ProcedureName
            : $"{Schema}.{ProcedureName}";

        /// <summary>
        /// 명령 타임아웃
        /// </summary>
        public int? CommandTimeout { get; set; }

        /// <summary>
        /// 설명
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// 파라미터 속성 메타데이터 목록
        /// </summary>
        public List<ParameterPropertyMetadata> Parameters { get; set; } = new();

        /// <summary>
        /// OUTPUT 파라미터 메타데이터 목록
        /// </summary>
        public List<ParameterPropertyMetadata> OutputParameters { get; set; } = new();

        /// <summary>
        /// RETURN VALUE 속성
        /// </summary>
        public ParameterPropertyMetadata? ReturnValueProperty { get; set; }

        /// <summary>
        /// 결과 매핑 대상 프로퍼티 메타데이터 목록
        /// [ProcedureResult] 또는 어트리뷰트 없는 프로퍼티
        /// </summary>
        public List<ResultPropertyMetadata> ResultProperties { get; set; } = new();
    }

    /// <summary>
    /// 파라미터 속성 메타데이터
    /// </summary>
    public class ParameterPropertyMetadata
    {
        /// <summary>
        /// 속성 정보
        /// </summary>
        public PropertyInfo PropertyInfo { get; set; } = null!;

        /// <summary>
        /// 파라미터 이름 (@ 포함)
        /// </summary>
        public string ParameterName { get; set; } = string.Empty;

        /// <summary>
        /// 파라미터 방향
        /// </summary>
        public ProcedureParameterDirection Direction { get; set; }

        /// <summary>
        /// 파라미터 크기
        /// </summary>
        public int? Size { get; set; }

        /// <summary>
        /// DB 타입
        /// </summary>
        public System.Data.DbType? DbType { get; set; }

        /// <summary>
        /// 정밀도
        /// </summary>
        public byte? Precision { get; set; }

        /// <summary>
        /// 스케일
        /// </summary>
        public byte? Scale { get; set; }

        /// <summary>
        /// 필수 여부
        /// </summary>
        public bool IsRequired { get; set; }

        /// <summary>
        /// OUTPUT 파라미터 여부
        /// </summary>
        public bool IsOutput { get; set; }

        /// <summary>
        /// RETURN VALUE 여부
        /// </summary>
        public bool IsReturnValue { get; set; }

        /// <summary>
        /// 속성 값 가져오기
        /// </summary>
        public object? GetValue(object instance)
        {
            return PropertyInfo.GetValue(instance);
        }

        /// <summary>
        /// 속성 값 설정
        /// </summary>
        public void SetValue(object instance, object? value)
        {
            if (PropertyInfo.CanWrite)
            {
                PropertyInfo.SetValue(instance, value);
            }
        }
    }

    /// <summary>
    /// 결과 매핑 프로퍼티 메타데이터
    /// TParameter 단일 제네릭 실행 방식에서 SELECT 결과를 
    /// 파라미터 객체의 프로퍼티에 자동 매핑하기 위한 메타데이터입니다.
    /// </summary>
    /// <remarks>
    /// 이 클래스는 다음과 같은 프로퍼티들을 추적합니다:
    /// - [ProcedureResult] 어트리뷰트가 있는 프로퍼티
    /// - [ProcedureParam] 어트리뷰트가 있는 프로퍼티 (양방향 매핑)
    /// - 어트리뷰트가 없는 프로퍼티 (결과 매핑 전용)
    /// 
    /// ProcedureRegistry에서 타입을 스캔할 때 자동으로 생성되며,
    /// ResultMapper가 실제 매핑 작업을 수행할 때 사용됩니다.
    /// </remarks>
    public class ResultPropertyMetadata
    {
        /// <summary>
        /// 리플렉션을 통해 접근할 속성 정보
        /// 실제 값을 읽고 쓸 때 사용됩니다.
        /// </summary>
        public PropertyInfo PropertyInfo { get; set; } = null!;

        /// <summary>
        /// 매핑할 DB 결과 컬럼 이름
        /// 프로시저 SELECT 결과의 컬럼명과 매칭됩니다.
        /// 대소문자 구분 없이 비교됩니다.
        /// </summary>
        public string ColumnName { get; set; } = string.Empty;

        /// <summary>
        /// 프로퍼티에 값을 설정합니다.
        /// CanWrite가 false인 경우(읽기 전용 프로퍼티) 무시됩니다.
        /// </summary>
        /// <param name="instance">값을 설정할 대상 객체</param>
        /// <param name="value">설정할 값</param>
        public void SetValue(object instance, object? value)
        {
            if (PropertyInfo.CanWrite)
            {
                PropertyInfo.SetValue(instance, value);
            }
        }
    }
}
