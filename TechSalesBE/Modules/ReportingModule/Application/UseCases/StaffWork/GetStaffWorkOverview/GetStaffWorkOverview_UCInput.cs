using MediatR;

namespace ReportingModule.Application.UseCases.StaffWork.GetStaffWorkOverview;

internal sealed record GetStaffWorkOverview_UCInput() : IRequest<GetStaffWorkOverview_UCOutput>;
