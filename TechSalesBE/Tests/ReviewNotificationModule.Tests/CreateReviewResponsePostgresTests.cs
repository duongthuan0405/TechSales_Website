using Npgsql;
using Xunit;

namespace ReviewNotificationModule.Tests;

public sealed class CreateReviewResponsePostgresTests : IClassFixture<CreateReviewTestApp>
{
    private readonly CreateReviewTestApp _app;

    public CreateReviewResponsePostgresTests(CreateReviewTestApp app)
    {
        _app = app;
    }

    [ReviewPostgresFact(DisplayName = "REV-REPLY-06 Replies reject reviews deleted while waiting for the parent lock")]
    public async Task CannotReplyAfterConcurrentSoftDeleteCommits()
    {
        Guid reviewId = (Guid)(await _app.SeedReviewAsync(_app.Customer.Id, Guid.NewGuid(), "VISIBLE"))!;
        ReviewTestActor staff = await _app.CreateActorAsync(Guid.NewGuid(), "Staff");

        await using NpgsqlConnection blocker = await _app.OpenAsync();
        await using NpgsqlTransaction transaction = await blocker.BeginTransactionAsync();
        await using var update = new NpgsqlCommand("""
            UPDATE review_notification."Review" SET "Status" = 'DELETED' WHERE "Id" = $1
            """, blocker, transaction);
        update.Parameters.Add(new NpgsqlParameter { Value = reviewId });
        Assert.Equal(1, await update.ExecuteNonQueryAsync());

        Task<ReviewHttpResult> reply = _app.CreateReviewResponseAsync(reviewId, staff.Token);
        await _app.WaitForBlockedQueryAsync("FOR SHARE");
        await transaction.CommitAsync();

        ReviewHttpResult result = await reply;
        Assert.Equal(409, result.StatusCode);
        Assert.Equal("CONFLICT", result.Body.GetProperty("code").GetString());
        Assert.Equal(0L, await CountResponsesAsync(reviewId));
    }

    [ReviewPostgresFact(DisplayName = "REV-REPLY-07 Soft delete waits for a reply holding the parent lock")]
    public async Task ReplyHoldingParentLockCommitsBeforeConcurrentSoftDelete()
    {
        Guid reviewId = (Guid)(await _app.SeedReviewAsync(_app.Customer.Id, Guid.NewGuid(), "VISIBLE"))!;
        ReviewTestActor staff = await _app.CreateActorAsync(Guid.NewGuid(), "Staff");

        await using NpgsqlConnection blocker = await _app.OpenAsync();
        await using NpgsqlTransaction transaction = await blocker.BeginTransactionAsync();
        await using var lockResponses = new NpgsqlCommand("""
            LOCK TABLE review_notification."ReviewResponse" IN SHARE MODE
            """, blocker, transaction);
        await lockResponses.ExecuteNonQueryAsync();

        Task<ReviewHttpResult> reply = _app.CreateReviewResponseAsync(reviewId, staff.Token);
        await _app.WaitForBlockedQueryAsync("""INSERT INTO review_notification."ReviewResponse" """);
        Task<ReviewHttpResult> deletion = _app.DeleteReviewAsync(reviewId, staff.Token);
        await _app.WaitForBlockedQueryAsync("""UPDATE review_notification."Review" """);
        await transaction.CommitAsync();

        Assert.Equal(201, (await reply).StatusCode);
        Assert.Equal(200, (await deletion).StatusCode);
        Assert.Equal("DELETED", await _app.ScalarAsync("""
            SELECT "Status" FROM review_notification."Review" WHERE "Id" = $1
            """, reviewId));
        Assert.Equal(1L, await CountResponsesAsync(reviewId));
    }

    private async Task<long> CountResponsesAsync(Guid reviewId) => (long)(await _app.ScalarAsync("""
        SELECT count(*) FROM review_notification."ReviewResponse" WHERE "ReviewId" = $1
        """, reviewId))!;
}
