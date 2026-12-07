using FluentResults;
using MediatR;
using Moq;
using System;
using System.Data.SQLite;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Zed.Data;
using Zed.MediatR;
using Zed.MediatR.Behaviors;
using Zed.Transaction;

namespace Zed.Tests.MediatR.Behaviors {
    public class UnitOfWorkPipelineBehaviorTests {

        private const string CONNECTION_STRING = "Data Source=:memory:;Version=3;New=True;";

        private readonly Mock<IUnitOfWorkManager> unitOfWorkManagerMock = new();
        private readonly Mock<IUnitOfWork> unitOfWorkMock = new();

        public UnitOfWorkPipelineBehaviorTests() {
            unitOfWorkManagerMock
                .Setup(manager => manager.StartAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(unitOfWorkMock.Object);
        }

        [Fact]
        public void Ctor_WithNullUnitOfWorkManager_ThrowsArgumentNullException() {
            // Act
            var exception = Assert.Throws<ArgumentNullException>(() => new UnitOfWorkPipelineBehavior<TransactionalCommand, Result>(null!));

            // Assert
            Assert.Equal("unitOfWorkManager", exception.ParamName);
        }

        [Fact]
        public async Task Handle_RequestWithoutMarker_InvokesNextWithoutUnitOfWork() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<Query, Result>(unitOfWorkManagerMock.Object);
            var nextInvocationCount = 0;

            // Act
            var response = await behavior.Handle(new Query(), _ => {
                nextInvocationCount++;
                return Task.FromResult(Result.Ok());
            }, CancellationToken.None);

            // Assert
            Assert.True(response.IsSuccess);
            Assert.Equal(1, nextInvocationCount);
            unitOfWorkManagerMock.Verify(manager => manager.StartAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_TransactionalRequestSucceeds_CommitsAndDisposes() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<TransactionalCommand, Result>(unitOfWorkManagerMock.Object);

            // Act
            var response = await behavior.Handle(new TransactionalCommand(), _ => Task.FromResult(Result.Ok()), CancellationToken.None);

            // Assert
            Assert.True(response.IsSuccess);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.RollbackAsync(It.IsAny<CancellationToken>()), Times.Never);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.DisposeAsync(), Times.Once);
        }

        [Fact]
        public async Task Handle_TransactionalRequestReturnsFailedResult_RollsBackAndReturnsFailure() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<TransactionalCommand, Result>(unitOfWorkManagerMock.Object);

            // Act
            var response = await behavior.Handle(new TransactionalCommand(), _ => Task.FromResult(Result.Fail("failed")), CancellationToken.None);

            // Assert
            Assert.True(response.IsFailed);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.DisposeAsync(), Times.Once);
        }

        [Fact]
        public async Task Handle_TransactionalRequestReturnsFailedGenericResult_RollsBack() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<TransactionalValueCommand, Result<int>>(unitOfWorkManagerMock.Object);

            // Act
            var response = await behavior.Handle(new TransactionalValueCommand(), _ => Task.FromResult(Result.Fail<int>("failed")), CancellationToken.None);

            // Assert
            Assert.True(response.IsFailed);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_TransactionalRequestWithNonResultResponse_Commits() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<TransactionalNumberCommand, int>(unitOfWorkManagerMock.Object);

            // Act
            var response = await behavior.Handle(new TransactionalNumberCommand(), _ => Task.FromResult(42), CancellationToken.None);

            // Assert
            Assert.Equal(42, response);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Handle_HandlerThrows_DisposesWithoutCommitOrRollbackAndRethrows() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<TransactionalCommand, Result>(unitOfWorkManagerMock.Object);

            // Act & Assert
            await Assert.ThrowsAsync<TimeoutException>(() =>
                behavior.Handle(new TransactionalCommand(), _ => throw new TimeoutException(), CancellationToken.None));

            unitOfWorkMock.Verify(unitOfWork => unitOfWork.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.RollbackAsync(It.IsAny<CancellationToken>()), Times.Never);
            unitOfWorkMock.Verify(unitOfWork => unitOfWork.DisposeAsync(), Times.Once);
        }

        [Fact]
        public async Task Handle_NestedRequestFailsAndOuterHandlerSucceeds_Throws() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<TransactionalCommand, Result>(CreateAdoNetUnitOfWorkManager());

            // Act & Assert
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                behavior.Handle(new TransactionalCommand(), async cancellationToken => {
                    await behavior.Handle(new TransactionalCommand(), _ => Task.FromResult(Result.Fail("inner failed")), cancellationToken);
                    return Result.Ok();
                }, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_NestedRequestFailsAndOuterHandlerReturnsFailure_ReturnsFailure() {
            // Arrange
            var behavior = new UnitOfWorkPipelineBehavior<TransactionalCommand, Result>(CreateAdoNetUnitOfWorkManager());

            // Act
            var response = await behavior.Handle(new TransactionalCommand(), async cancellationToken =>
                await behavior.Handle(new TransactionalCommand(), _ => Task.FromResult(Result.Fail("inner failed")), cancellationToken),
                CancellationToken.None);

            // Assert
            Assert.True(response.IsFailed);
        }

        private static AdoNetUnitOfWorkManager CreateAdoNetUnitOfWorkManager()
            => new(new DbConnectionFactory(() => new SQLiteConnection(CONNECTION_STRING)));

        public sealed record TransactionalCommand : IRequest<Result>, ITransactionalRequest;

        public sealed record TransactionalValueCommand : IRequest<Result<int>>, ITransactionalRequest;

        public sealed record TransactionalNumberCommand : IRequest<int>, ITransactionalRequest;

        public sealed record Query : IRequest<Result>;

    }
}
