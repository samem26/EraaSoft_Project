using TrainSystem.Api.Models.Bookings;

namespace TrainSystem.Api.Services;

public interface IBookingService
{
    Task<BookingOptionsResponse?> GetBookingOptionsAsync(int journeyId, int originStationId, int destinationStationId);

    Task<(BookingResponse? Response, string? Error)> CreateBookingAsync(
        string userId,
        BookingRequest request);

    Task<string?> CancelBookingAsync(
        string userId,
        int bookingId);
}
