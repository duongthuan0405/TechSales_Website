using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.DeliverRejectedReturnItems;
public sealed record DeliverRejectedReturnItems_UCOutput(Guid Id, List<ReturnHandoverItem> Items, [property: JsonIgnore] bool Changed = false);
public sealed record ReturnHandoverItem(Guid ItemId, DateTimeOffset? ReturnedToCustomerAt);
