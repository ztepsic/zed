using Zed.MediatR.Behaviors;

namespace Zed.MediatR {
    /// <summary>
    /// Marks a request whose handler runs in a unit of work, started and committed by
    /// <see cref="UnitOfWorkPipelineBehavior{TRequest, TResponse}"/>.
    /// </summary>
    /// <remarks>
    /// Put it on commands, the requests that change state. A command without it gets no unit of work from the
    /// behavior: with Entity Framework Core its changes are never saved, unless the handler starts and commits
    /// a unit of work itself.
    /// </remarks>
    public interface ITransactionalRequest { }
}
