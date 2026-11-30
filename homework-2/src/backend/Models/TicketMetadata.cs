namespace SupportTickets.Api.Models;

public sealed class TicketMetadata
{
    public TicketSource Source { get; set; } = TicketSource.Api;
    public string Browser { get; set; } = "Unknown";
    public DeviceType DeviceType { get; set; } = DeviceType.Desktop;

    public TicketMetadata Clone() => new()
    {
        Source = Source,
        Browser = Browser,
        DeviceType = DeviceType
    };
}
