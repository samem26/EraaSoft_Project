namespace TrainSystem.Api.Models.Bookings;

public class BookingResponse
{
    public int BookingId { get; set; }
    public int TicketId { get; set; }
    public int JourneyId { get; set; }
    public string TrainNumber { get; set; } = string.Empty;
    public string OriginStation { get; set; } = string.Empty;
    public string DestinationStation { get; set; } = string.Empty;
    public int SeatNumber { get; set; }
    public string TravelClass { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string BookingStatus { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
}