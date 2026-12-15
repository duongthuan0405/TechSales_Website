using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ReviewNotificationModule.Application.Repositories;

namespace ReviewNotificationModule.Infrastructure.Persistence;

internal sealed class ReviewUnitOfWork : IReviewUnitOfWork
{
    private readonly ReviewNotificationDbContext _db;

    public ReviewUnitOfWork(ReviewNotificationDbContext db)
    {
        _db = db;
    }

    public async Task<IReviewTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        return new ReviewTransaction(_db, transaction);
    }

    private sealed class ReviewTransaction : IReviewTransaction
    {
        private readonly ReviewNotificationDbContext _db;
        private readonly IDbContextTransaction _transaction;

        public ReviewTransaction(ReviewNotificationDbContext db, IDbContextTransaction transaction)
        {
            _db = db;
            _transaction = transaction;
        }

        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            await _db.SaveChangesAsync(cancellationToken);
            await _transaction.CommitAsync(cancellationToken);
        }

        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }
}
