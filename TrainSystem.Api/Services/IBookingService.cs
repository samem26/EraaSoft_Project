using TrainSystem.Api.Models.Bookings;

namespace TrainSystem.Api.Services;

public interface IBookingService
{
    Task<BookingResponse> CreateBookingAsync(
        string userId,
        BookingRequest request);

    Task CancelBookingAsync(
        string userId,
        int bookingId);
}