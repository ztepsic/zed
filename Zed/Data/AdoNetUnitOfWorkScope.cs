using System;
using System.Data;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Zed.Transaction;

namespace Zed.Data {
    /// <summary>
    /// Ado.Net Unit Of Work scope
    /// </summary>
    /// <remarks>Based on article: http://www.planetgeek.ch/2012/05/05/what-is-that-all-about-the-repository-anti-pattern/ </remarks>
    internal class AdoNetUnitOfWorkScope : IUnitOfWork {

        #region Fields and Properties

        /// <summary>
        /// Database connection factory
        /// </summary>
        private readonly IDbConnectionFactory dbConnectionFactory;

        /// <summary>
        /// Gets database connection factory
        /// </summary>
        protected IDbConnectionFactory DbConnectionFactory => dbConnectionFactory;

        /// <summary>
        /// Gets current database connection
        /// </summary>
        protected DecoratedDbConnection DbConnection => dbConnectionFactory.GetCurrentConnection();

        /// <summary>
        /// Gets Ado.Net transaction
        /// </summary>
        protected IDbTransaction DbTransaction { get; private set; }

        /// <summary>
        /// Indicates if transaction is created
        /// </summary>
        private bool isTransactionCreated;

        /// <summary>
        /// Indicates if transaction scope is completed
        /// </summary>
        private bool isScopeCompleted;

        /// <summary>
        /// An indicator if transaction is active or not
        /// </summary>
        /// <returns></returns>
        public bool IsTransactionActive => DbConnection != null && DbConnection.IsTransactionActive;

        /// <summary>
        /// An indication if implicit transactions are enabled
        /// </summary>
        private readonly bool isImplicitTransactionsEnabled;

        /// <summary>
        /// Gets an indication if implicit transactions are enabled
        /// </summary>
        public bool IsImplicitTransactionsEnabled => isImplicitTransactionsEnabled;

        /// <summary>
        /// Units of work that a nested scope has rolled back, by their connection
        /// </summary>
        /// <remarks>
        /// Every scope of one unit of work shares the current connection, so the connection carries the mark
        /// from the nested scope that rolled back to the scope that owns the transaction. The table holds its
        /// keys weakly, so a disposed connection leaves no entry behind.
        /// </remarks>
        private static readonly ConditionalWeakTable<DecoratedDbConnection, object> rolledBackUnitsOfWork = new();

        private static readonly object RolledBackMark = new();

        #endregion

        #region Constructors and Init

        /// <summary>
        /// Creates an instance of Ado.Net unit of work scope
        /// </summary>
        /// <param name="dbConnectionFactory">Database connection factory</param>
        /// <param name="isImplicitTransactionsEnabled">An indication if implicit transactions are enabled. Default is false.</param>
        public AdoNetUnitOfWorkScope(IDbConnectionFactory dbConnectionFactory, bool isImplicitTransactionsEnabled = false) {
            if (dbConnectionFactory != null) {
                this.dbConnectionFactory = dbConnectionFactory;
            } else {
                throw new ArgumentNullException(nameof(dbConnectionFactory));
            }

            this.isImplicitTransactionsEnabled = isImplicitTransactionsEnabled;

        }

        #endregion

        #region Members

        /// <summary>
        /// Begins/starts with transaction
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when this is a nested scope and another nested scope has rolled back the unit of work.</exception>
        public virtual void BeginTransaction() {
            if (IsRolledBackByNestedScope) {
                throw new InvalidOperationException(
                    "A nested unit of work scope can't begin: another nested scope has rolled back the unit of work.");
            }

            if (!IsTransactionActive) {
                isTransactionCreated = true;
                DbTransaction = DbConnection.BeginTransaction();
            }
        }

        /// <summary>
        /// This is the asynchronous version of <see cref="BeginTransaction"/>.
        /// Begins/starts with transaction
        /// </summary>
        /// <param name="cancellationToken">The cancellation instruction.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public virtual async Task BeginTransactionAsync(CancellationToken cancellationToken = default) {
            cancellationToken.ThrowIfCancellationRequested();
            BeginTransaction();
            await Task.CompletedTask.ConfigureAwait(false);
        }


        /// <summary>
        /// Commits transaction
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when a nested scope has rolled back the unit of work. The unit of work stays rolled back.</exception>
        public virtual void Commit() {
            isScopeCompleted = true;
            if (isTransactionCreated) {
                if (IsRolledBackByNestedScope) {
                    Rollback();
                    throw new InvalidOperationException(
                        "The unit of work can't be committed: a nested scope has rolled it back.");
                }

                DbTransaction.Commit();

                if (isImplicitTransactionsEnabled) {
                    isScopeCompleted = false;
                    BeginTransaction();
                }
            }
        }

        /// <summary>
        /// This is the asynchronous version of <see cref="Commit"/>.
        /// Commits transaction
        /// </summary>
        /// <param name="cancellationToken">The cancellation instruction.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public async Task CommitAsync(CancellationToken cancellationToken = default) {
            cancellationToken.ThrowIfCancellationRequested();
            Commit();
            await Task.CompletedTask.ConfigureAwait(false);
        }

        /// <summary>
        /// Rollbacks transaction
        /// </summary>
        /// <remarks>
        /// In a nested scope this rolls back the whole unit of work at once, and the scope that owns the
        /// transaction then can't commit it: its <see cref="Commit"/> throws.
        /// </remarks>
        public virtual void Rollback() {
            isScopeCompleted = true;
            if (isTransactionCreated) {
                if (IsRolledBackByNestedScope) {
                    // A nested scope has already rolled the transaction back.
                    ClearRolledBackMark();
                } else {
                    DbTransaction.Rollback();
                }

                if (isImplicitTransactionsEnabled) {
                    isScopeCompleted = false;
                    BeginTransaction();
                }
            } else {
                if (IsTransactionActive) {
                    DbConnection.Transaction.Rollback();
                }

                MarkRolledBack();
            }
        }

        /// <summary>
        /// Gets an indication whether a nested scope has rolled back this unit of work
        /// </summary>
        protected bool IsRolledBackByNestedScope
            => DbConnection != null && rolledBackUnitsOfWork.TryGetValue(DbConnection, out _);

        /// <summary>
        /// Clears the mark a nested scope's rollback left, so the connection can start a new unit of work
        /// </summary>
        protected void ClearRolledBackMark() {
            if (DbConnection != null) {
                rolledBackUnitsOfWork.Remove(DbConnection);
            }
        }

        private void MarkRolledBack() {
            if (DbConnection != null) {
                rolledBackUnitsOfWork.AddOrUpdate(DbConnection, RolledBackMark);
            }
        }

        /// <summary>
        /// This is the asynchronous version of <see cref="Rollback"/>.
        /// Rollbacks transaction
        /// </summary>
        /// <param name="cancellationToken">The cancellation instruction.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public async Task RollbackAsync(CancellationToken cancellationToken = default) {
            cancellationToken.ThrowIfCancellationRequested();
            Rollback();
            await Task.CompletedTask.ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public void Dispose() {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing) {
            if (disposing) {
                // Only the scope that owns the transaction rolls back on dispose. A nested scope disposed
                // without Commit (a read-only scope, or one an exception left) leaves the decision to it.
                if (!isScopeCompleted && isTransactionCreated && DbConnection.IsTransactionActive) {
                    Rollback();
                }

                if (isTransactionCreated) {
                    DbTransaction?.Dispose();
                }
            }
        }

        /// <inheritdoc/>
        public async ValueTask DisposeAsync() {
            await DisposeAsync(true).ConfigureAwait(false);
            GC.SuppressFinalize(this);
        }

        protected virtual async ValueTask DisposeAsync(bool disposing) {
            if (disposing) {
                if (!isScopeCompleted && isTransactionCreated && DbConnection.IsTransactionActive) {
                    await RollbackAsync().ConfigureAwait(false);
                }

                if (isTransactionCreated) {
                    DbTransaction?.Dispose();
                }
            }
        }

        #endregion

    }
}
