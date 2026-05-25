using System;
using System.Data;
using Microsoft.Extensions.Logging;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.DataAccess.Converters;
using CoreDAL.DataAccess.Executors;
using CoreDAL.DataAccess.Registry;

namespace CoreDAL.DataAccess.Executors.Internal
{
    /// <summary>
    /// 트랜잭션을 지원하는 동기 프로시저 실행자
    /// </summary>
    public class SyncTransactionalProcedureExecutor : SyncProcedureExecutor, ISyncTransactionalProcedureExecutor, IDisposable
    {
        private IDbConnection? _connection;
        private IDbTransaction? _transaction;
        private bool _disposed;

        public SyncTransactionalProcedureExecutor(
            DbConnectionFactory connectionFactory,
            ProcedureRegistry registry,
            DynamicProcedureBuilder parameterBuilder,
            ProcedureOptions options,
            ResultMapper resultMapper,
            DictionaryParameterBuilder dictParamBuilder,
            ILogger<SyncTransactionalProcedureExecutor>? logger = null)
            : base(connectionFactory, registry, parameterBuilder, options, resultMapper, dictParamBuilder, logger)
        {
        }

        public IDbTransaction? CurrentTransaction => _transaction;

        public bool IsInTransaction => _transaction != null;

        public IDbTransaction BeginTransaction()
        {
            return BeginTransaction(IsolationLevel.ReadCommitted);
        }

        public IDbTransaction BeginTransaction(IsolationLevel isolationLevel)
        {
            if (_transaction != null)
            {
                throw new InvalidOperationException("Transaction is already active. Complete or rollback the current transaction first.");
            }

            if (_connection == null || _connection.State != ConnectionState.Open)
            {
                _connection = _connectionFactory.CreateConnection();
                _connection.Open();
            }

            _transaction = _connection.BeginTransaction(isolationLevel);
            return _transaction;
        }

        public void Commit()
        {
            if (_transaction == null)
            {
                throw new InvalidOperationException("No active transaction to commit.");
            }

            try
            {
                _transaction.Commit();
            }
            finally
            {
                CleanupTransaction();
            }
        }

        public void Rollback()
        {
            if (_transaction == null)
            {
                throw new InvalidOperationException("No active transaction to rollback.");
            }

            try
            {
                _transaction.Rollback();
            }
            finally
            {
                CleanupTransaction();
            }
        }

        public TResult ExecuteInTransaction<TResult>(
            Func<ISyncProcedureExecutor, TResult> action,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            BeginTransaction(isolationLevel);

            try
            {
                var result = action(this);
                Commit();
                return result;
            }
            catch
            {
                Rollback();
                throw;
            }
        }

        public void ExecuteInTransaction(
            Action<ISyncProcedureExecutor> action,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            BeginTransaction(isolationLevel);

            try
            {
                action(this);
                Commit();
            }
            catch
            {
                Rollback();
                throw;
            }
        }

        private void CleanupTransaction()
        {
            _transaction?.Dispose();
            _transaction = null;

            if (_connection != null)
            {
                if (_connection.State == ConnectionState.Open)
                {
                    _connection.Close();
                }
                _connection.Dispose();
                _connection = null;
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    if (_transaction != null)
                    {
                        _transaction.Rollback();
                        CleanupTransaction();
                    }
                }

                _disposed = true;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        ~SyncTransactionalProcedureExecutor()
        {
            Dispose(false);
        }
    }
}
