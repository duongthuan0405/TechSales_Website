namespace ReportingModule.Application.Exceptions;

public sealed class OrderStatisticsSourceUnavailableException : Exception
{
    public const string Code = "REPORTING_ORDERS_SOURCE_UNAVAILABLE";

    public OrderStatisticsSourceUnavailableException(Exception? innerException = null)
        : base(BusinessExceptionMessage.OrderStatisticsSourceUnavailable, innerException)
    {
    }
}
