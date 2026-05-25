using System.Data;

namespace CoreDAL.DataAccess.Converters
{
    /// <summary>
    /// IDataReader를 DataTable로 변환하는 정적 헬퍼
    /// </summary>
    /// <remarks>
    /// Dapper의 ExecuteReader 결과를 DataTable로 변환할 때 사용합니다.
    /// DataTable은 컬럼 메타데이터(이름, 타입)를 포함하며,
    /// 여러 행의 결과를 담을 수 있습니다.
    /// </remarks>
    public static class DataTableResultMapper
    {
        /// <summary>
        /// IDataReader를 DataTable로 변환
        /// </summary>
        /// <param name="reader">Dapper ExecuteReader 결과</param>
        /// <returns>결과 DataTable</returns>
        /// <remarks>
        /// DataTable.Load() 메서드를 사용하여 IDataReader의 모든 데이터를 로드합니다.
        /// 컬럼 이름과 타입이 자동으로 설정됩니다.
        /// </remarks>
        public static DataTable ToDataTable(IDataReader reader)
        {
            var dataTable = new DataTable();
            dataTable.Load(reader);
            return dataTable;
        }
    }
}
