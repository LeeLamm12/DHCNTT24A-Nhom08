using LabDesk.Application.Common;

namespace LabDesk.Application.Reports;

public interface ITicketReportQuery
{
    Task<TicketSummaryReportDto> GetTicketSummaryAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TopMachineReportDto>> GetTopMachinesByTicketCountAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OverdueTicketReportDto>> GetOverdueTicketsAsync(
        CancellationToken cancellationToken = default);

    Task<PagedResult<OverdueTicketReportDto>> GetOverdueTicketsAsync(
        PageRequest pageRequest,
        CancellationToken cancellationToken = default);
}

public sealed record TicketStatusCountDto(string Status, long TicketCount);

public sealed record TicketSummaryReportDto(
    IReadOnlyList<TicketStatusCountDto> Statuses,
    long TotalTickets,
    decimal? AverageResolutionHours);

public sealed record TopMachineReportDto(
    Guid MachineId,
    string MachineCode,
    string LabName,
    string LabLocation,
    long TicketCount);

public sealed record OverdueTicketReportDto(
    Guid TicketId,
    string TicketCode,
    string Title,
    string Status,
    DateTime DueAtUtc,
    DateTime? OverdueAtUtc,
    string MachineCode,
    string LabName,
    string LabLocation);
