namespace ReviewNotificationModule.Application.Repositories;

internal interface IReviewUnitOfWork
{
    Task<IReviewTransaction> BeginAsync(CancellationToken cancellationToken);
}

internal interface IReviewTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
