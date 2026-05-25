using System;
using System.Data;

namespace CoreDAL.DataAccess.Executors
{
    /// <summary>
    /// 트랜잭션을 지원하는 동기 프로시저 실행자 인터페이스
    /// </summary>
    public interface ISyncTransactionalProcedureExecutor : ISyncProcedureExecutor
    {
        /// <summary>
        /// 트랜잭션 시작
        /// </summary>
        IDbTransaction BeginTransaction();

        /// <summary>
        /// 트랜잭션 시작 (격리 수준 지정)
        /// </summary>
        IDbTransaction BeginTransaction(IsolationLevel isolationLevel);

        /// <summary>
        /// 트랜잭션 커밋
        /// </summary>
        void Commit();

        /// <summary>
        /// 트랜잭션 롤백
        /// </summary>
        void Rollback();

        /// <summary>
        /// 트랜잭션 내에서 작업 실행 (자동 커밋/롤백)
        /// </summary>
        TResult ExecuteInTransaction<TResult>(
            Func<ISyncProcedureExecutor, TResult> action,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted);

        /// <summary>
        /// 트랜잭션 내에서 작업 실행 (반환 값 없음)
        /// </summary>
        void ExecuteInTransaction(
            Action<ISyncProcedureExecutor> action,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted);

        /// <summary>
        /// 현재 활성 트랜잭션
        /// </summary>
        IDbTransaction? CurrentTransaction { get; }

        /// <summary>
        /// 트랜잭션 활성 여부
        /// </summary>
        bool IsInTransaction { get; }
    }
}
