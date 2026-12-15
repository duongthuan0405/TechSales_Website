namespace ReviewNotificationModule.Presentation.Authorization;

internal static class RoleAccess
{
    private const string Staff = "Staff";
    private const string BusinessAdmin = "Business Admin";
    private const string TechnicalAdmin = "Technical Admin";
    public const string ReviewManagers = Staff + "," + BusinessAdmin + "," + TechnicalAdmin;
    public const string Customer = "Customer";
}
