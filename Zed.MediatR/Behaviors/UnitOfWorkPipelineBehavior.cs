using FluentResults;
using MediatR;
using Zed.Transaction;

namespace Zed.MediatR.Behaviors {

    /// <summary>
    /// A MediatR pipeline behavior that runs the handler of an <see cref="ITransactionalRequest"/> in a unit of work.
    /// It commits when the handler succeeds, and rolls back when the handler returns a failed result.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Requests that don't implement <see cref="ITransactionalRequest"/> pass through unchanged.
    /// </para>
    /// <para>
    /// A request sent from inside another transactional request's handler gets a nested scope of the same unit
    /// of work, so only the outermost request commits. When a nested request fails, its rollback rolls back the
    /// whole unit of work. The outer handler should then return a failure too: if it returns a success, its
    /// commit throws <see cref="InvalidOperationException"/>.
    /// </para>
    /// <para>
    /// When the handler throws, the unit of work is disposed without a commit, which rolls it back, and the
    /// exception propagates.
    /// </para>
    /// <para>
    /// Register <see cref="IUnitOfWorkManager"/> per scope (one per HTTP request or job), and register this
    /// behavior after <see cref="FluentValidationPipelineBehavior{TRequest, TResponse}"/>, so an invalid request
    /// is rejected before a unit of work starts.
    /// </para>
    /// </remarks>
    /// <typeparam name="TRequest">The type of the request being handled.</typeparam>
    /// <typeparam name="TResponse">The type of the response returned by the handler.</typeparam>
    public class UnitOfWorkPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull {

        #region Fields and Properties

        /// <summary>
        /// The unit of work manager of the current scope.
        /// </summary>
        private readonly IUnitOfWorkManager unitOfWorkManager;

        #endregion

        #region Constructors and Init

        /// <summary>
        /// Initializes a new instance of <see cref="UnitOfWorkPipelineBehavior{TRequest, TResponse}"/>.
        /// </summary>
        /// <param name="unitOfWorkManager">The unit of work manager of the current scope.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="unitOfWorkManager"/> is <see langword="null"/>.</exception>
        public UnitOfWorkPipelineBehavior(IUnitOfWorkManager unitOfWorkManager)
            => this.unitOfWorkManager = unitOfWorkManager ?? throw new ArgumentNullException(nameof(unitOfWorkManager));

        #endregion

        #region Methods

        /// <summary>
        /// Runs the next delegate in a unit of work when <paramref name="request"/> is an
        /// <see cref="ITransactionalRequest"/>, then commits it, or rolls it back when the response is a failed
        /// <see cref="IResultBase"/>.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <param name="next">The delegate for the next action in the pipeline.</param>
        /// <param name="cancellationToken">A cancellation token.</param>
        /// <returns>The response from the next delegate.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="request"/> or <paramref name="next"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the handler succeeds but a nested request has rolled back the unit of work.
        /// </exception>
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken) {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(next);

            if (request is not ITransactionalRequest) {
                return await next(cancellationToken);
            }

            await using var unitOfWork = await unitOfWorkManager.StartAsync(cancellationToken);

            var response = await next(cancellationToken);

            if (response is IResultBase { IsFailed: true }) {
                await unitOfWork.RollbackAsync(cancellationToken);
            } else {
                await unitOfWork.CommitAsync(cancellationToken);
            }

            return response;
        }

        #endregion
    }
}
