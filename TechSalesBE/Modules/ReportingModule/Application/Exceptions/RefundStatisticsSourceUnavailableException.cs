namespace ReportingModule.Application.Exceptions;

public sealed class RefundStatisticsSourceUnavailableException : Exception
{
    public const string Code = "REPORTING_REFUNDS_SOURCE_UNAVAILABLE";

    public RefundStatisticsSourceUnavailableException(Exception? innerException = null)
        : base(BusinessExceptionMessage.RefundStatisticsSourceUnavailable, innerException)
    {
    }
}
