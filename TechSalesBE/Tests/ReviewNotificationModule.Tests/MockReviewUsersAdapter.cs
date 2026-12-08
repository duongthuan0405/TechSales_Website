using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Hosting;
using ReviewNotificationModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockReviewUsersAdapter : IReviewUsers
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public MockReviewUsersAdapter(IConfiguration configuration, IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    public Task<List<ReviewUserProfile>> GetProfilesAsync(List<Guid> userIds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        List<ReviewUserProfile> profiles = new List<ReviewUserProfile>();
        if (!_environment.IsDevelopment())
        {
            return Task.FromResult(profiles);
        }

        // TODO: Replace development fixtures with the batch profile contract from Auth.
        IConfigurationSection fixtures = _configuration.GetSection("ReviewUsersMock:Profiles");
        foreach (Guid userId in userIds)
        {
            IConfigurationSection profile = fixtures.GetSection(userId.ToString("D"));
            string? fullName = profile["FullName"];
            if (!string.IsNullOrWhiteSpace(fullName))
            {
                profiles.Add(new ReviewUserProfile(userId, fullName, profile["AvatarUrl"]));
            }
        }

        return Task.FromResult(profiles);
    }
}
