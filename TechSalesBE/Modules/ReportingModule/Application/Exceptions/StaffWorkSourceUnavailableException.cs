namespace ReportingModule.Application.Exceptions;

public sealed class StaffWorkSourceUnavailableException : Exception
{
    public const string Code = "REPORTING_STAFF_WORK_SOURCE_UNAVAILABLE";

    public StaffWorkSourceUnavailableException()
        : base(BusinessExceptionMessage.StaffWorkSourceUnavailable)
    {
    }
}
