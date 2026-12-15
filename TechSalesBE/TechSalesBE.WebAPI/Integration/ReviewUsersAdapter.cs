using ReviewNotificationModule.Application.Ports;
using AuthModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class ReviewUsersAdapter : IReviewUsers
{
    private readonly IUserProfiles _users;
    public ReviewUsersAdapter(IUserProfiles users)
    {
        _users = users;
    }
    public async Task<List<ReviewUserProfile>> GetProfilesAsync(List<Guid> userIds, CancellationToken cancellationToken)
    {
        var rows = await _users.GetAsync(userIds, cancellationToken);
        return rows.Select(row => new ReviewUserProfile(row.UserId, row.FullName, row.AvatarUrl)).ToList();
    }
}
