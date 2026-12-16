using System.ComponentModel.DataAnnotations;

namespace ReportingModule.Presentation.DTOs;

public sealed class RevenueTrendQuery : ReportPeriodQuery
{
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? GroupBy { get; set; }
}
