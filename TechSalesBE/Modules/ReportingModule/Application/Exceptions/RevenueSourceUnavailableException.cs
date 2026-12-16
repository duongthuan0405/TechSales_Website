namespace ReportingModule.Application.Exceptions;

public sealed class RevenueSourceUnavailableException : Exception
{
    public const string Code = "REPORTING_REVENUE_SOURCE_UNAVAILABLE";

    public RevenueSourceUnavailableException(Exception? innerException = null)
        : base(BusinessExceptionMessage.RevenueSourceUnavailable, innerException)
    {
    }
}
