namespace TrainSystem.Api.Models.Bookings;

public class BookingRequest
{
    public int JourneyId { get; set; }
    public int OriginStationId { get; set; }
    public int DestinationStationId { get; set; }
    public int SeatNumber { get; set; }
    public string TravelClass { get; set; } = string.Empty;
}