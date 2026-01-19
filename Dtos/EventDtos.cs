// Dtos/EventDtos.cs
using MisterTicket1.Enums;

namespace MisterTicket1.Dtos;

public  class EventCardDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset Date { get; set; }
    public string VenueName { get; set; } = "";
    public string? DescriptionPreview { get; set; }
    public string? ImageUrl { get; set; }
}

public sealed class EventDetailDto : EventCardDto
{
    public Guid VenueId { get; set; }
    public string? Description { get; set; }
    public string? Address { get; set; }
    public string? ImageUrl { get; set; }
}



