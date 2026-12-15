using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class RepairTicketStatusTests
{
    [Theory]
    [InlineData("", "CHECKING")]
    [InlineData("CHECKING:0,CHECKING:0", "CHECKING")]
    [InlineData("CHECKING:0,IN_PROGRESS:0", "IN_PROGRESS")]
    [InlineData("CHECKING:0,READY_FOR_PICKUP:0", "IN_PROGRESS")]
    [InlineData("COMPLETED:1,CHECKING:0", "IN_PROGRESS")]
    [InlineData("READY_FOR_PICKUP:0,READY_FOR_PICKUP:0", "READY_FOR_PICKUP")]
    [InlineData("COMPLETED:1,READY_FOR_PICKUP:0", "READY_FOR_PICKUP")]
    [InlineData("CANCELLED:1,READY_FOR_PICKUP:0", "READY_FOR_PICKUP")]
    [InlineData("CANCELLED:0,CANCELLED:1", "READY_FOR_PICKUP")]
    [InlineData("COMPLETED:1,COMPLETED:1", "COMPLETED")]
    [InlineData("COMPLETED:1,CANCELLED:1", "COMPLETED")]
    [InlineData("CANCELLED:1,CANCELLED:1", "CANCELLED")]
    [InlineData("COMPLETED:0", "IN_PROGRESS")]
    public void Aggregates_machine_progress_and_waits_for_actual_handover(string input, string expected)
    {
        RepairTicketDbModel ticket = new RepairTicketDbModel();
        foreach (string entry in input.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = entry.Split(':');
            ticket.Items.Add(new RepairTicketItemDbModel
            {
                Status = Enum.Parse<RepairTicketItemStatus>(parts[0]),
                DeliveredToCustomerAt = parts[1] == "1" ? DateTimeOffset.UtcNow : null
            });
        }
        Assert.Equal(expected, ticket.Status.ToString());
    }

    [Fact]
    public void Progress_changes_immediately_when_a_machine_is_repaired_and_handed_over()
    {
        RepairTicketItemDbModel machine = new RepairTicketItemDbModel();
        RepairTicketDbModel ticket = new RepairTicketDbModel();
        ticket.Items.Add(machine);
        Assert.Equal(RepairTicketStatus.CHECKING, ticket.Status);
        machine.Status = RepairTicketItemStatus.IN_PROGRESS;
        Assert.Equal(RepairTicketStatus.IN_PROGRESS, ticket.Status);
        machine.Status = RepairTicketItemStatus.READY_FOR_PICKUP;
        Assert.Equal(RepairTicketStatus.READY_FOR_PICKUP, ticket.Status);
        machine.Status = RepairTicketItemStatus.COMPLETED;
        machine.DeliveredToCustomerAt = DateTimeOffset.UtcNow;
        Assert.Equal(RepairTicketStatus.COMPLETED, ticket.Status);
    }
}
