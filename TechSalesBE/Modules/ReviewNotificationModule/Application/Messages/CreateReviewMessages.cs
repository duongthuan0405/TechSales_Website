using System.Globalization;
using System.Resources;
using ReviewNotificationModule.Domain.Constants;

namespace ReviewNotificationModule.Application.Messages;

internal static class CreateReviewMessages
{
    private static readonly ResourceManager Resources =
        new ResourceManager(typeof(CreateReviewMessages).FullName!, typeof(CreateReviewMessages).Assembly);

    public static string InvalidUserId => Get(nameof(InvalidUserId));
    public static string InvalidProductId => Get(nameof(InvalidProductId));
    public static string InvalidRating => string.Format(CultureInfo.InvariantCulture, Get(nameof(InvalidRating)),
        ReviewConstants.MinRating, ReviewConstants.MaxRating);
    public static string InvalidComment => string.Format(CultureInfo.InvariantCulture, Get(nameof(InvalidComment)),
        ReviewConstants.MaxCommentLength);
    public static string PurchaseRequired => Get(nameof(PurchaseRequired));
    public static string AlreadyReviewed => Get(nameof(AlreadyReviewed));
    public static string Created => Get(nameof(Created));

    private static string Get(string name) => Resources.GetString(name)!;
}
