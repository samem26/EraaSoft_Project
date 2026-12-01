namespace TrainSystem.Api.Models.Bookings;

public class BookingOptionsResponse
{
    public int? Capacity { get; set; }
    public string? UnavailableReason { get; set; }
    public List<int> ReservedSeatNumbers { get; set; } = new List<int>();
    public List<BookingFare> Fares { get; set; } = new List<BookingFare>();
}

public class BookingFare
{
    public string TravelClass { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? PriceMax { get; set; }
}
