namespace ReportingModule.Application.Exceptions;

public sealed class CashFlowSourceUnavailableException : Exception
{
    public const string Code = "REPORTING_CASH_FLOW_SOURCE_UNAVAILABLE";

    public CashFlowSourceUnavailableException(Exception? innerException = null)
        : base(BusinessExceptionMessage.CashFlowSourceUnavailable, innerException)
    {
    }
}
