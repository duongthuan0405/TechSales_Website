using ReviewNotificationModule.Application.Ports;
using ReviewNotificationModule.Application.Repositories;

namespace ReviewNotificationModule.Application.UseCases.Reviews;

internal static class ReviewPageProfiles
{
    public static async Task<Dictionary<Guid, ReviewUserProfile>> LoadAsync(List<ProductReviewPage.Item> items,
        IReviewUsers users, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return new Dictionary<Guid, ReviewUserProfile>();
        }

        List<Guid> userIds = items.Select(item => item.Review.UserId)
            .Concat(items.SelectMany(item => item.Responses.Select(response => response.UserId)))
            .Distinct()
            .ToList();
        List<ReviewUserProfile> profiles = await users.GetProfilesAsync(userIds, cancellationToken);
        return profiles.ToDictionary(profile => profile.UserId);
    }
}
