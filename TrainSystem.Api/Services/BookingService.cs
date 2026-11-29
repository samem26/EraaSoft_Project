using System.Data;
using Microsoft.EntityFrameworkCore;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Bookings;
using TrainSystem.Api.Models.Enums;

namespace TrainSystem.Api.Services;

public class BookingService : IBookingService
{
    private readonly ApplicationDbContext _dbContext;

    public BookingService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<BookingResponse> CreateBookingAsync(
        string userId,
        BookingRequest request)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("User is not authenticated.");
        }

        if (!Enum.TryParse<TravelClass>(
                request.TravelClass, true, out TravelClass travelClass) ||
            !Enum.IsDefined(typeof(TravelClass), travelClass))
        {
            throw new InvalidOperationException("Invalid travel class.");
        }

        if (request.SeatNumber <= 0)
        {
            throw new InvalidOperationException("Invalid seat number.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        Journey? journey = await _dbContext.Journeys
            .Include(j => j.Train)
            .Include(j => j.JourneyStops)
                .ThenInclude(js => js.Station)
            .FirstOrDefaultAsync(j => j.Id == request.JourneyId);

        if (journey == null)
        {
            throw new InvalidOperationException("Journey not found.");
        }

        if (journey.Status != JourneyStatus.Scheduled)
        {
            throw new InvalidOperationException(
                "This journey is not available for booking.");
        }

        if (request.SeatNumber > journey.Train.Capacity)
        {
            throw new InvalidOperationException(
                "Seat number exceeds train capacity.");
        }

        JourneyStop? originStop = journey.JourneyStops
            .FirstOrDefault(js => js.StationId == request.OriginStationId);

        JourneyStop? destinationStop = journey.JourneyStops
            .FirstOrDefault(js => js.StationId == request.DestinationStationId);

        if (originStop == null || destinationStop == null)
        {
            throw new InvalidOperationException(
                "Origin or destination station is not part of this journey.");
        }

        if (originStop.StopOrder >= destinationStop.StopOrder)
        {
            throw new InvalidOperationException(
                "Destination must be after origin.");
        }

        if (originStop.ScheduledDeparture == null ||
            originStop.ScheduledDeparture.Value <= DateTime.UtcNow)
        {
            throw new InvalidOperationException(
                "Booking is closed for this journey segment.");
        }

        bool seatAlreadyBooked = await _dbContext.Tickets
            .AnyAsync(t =>
                t.JourneyId == request.JourneyId &&
                t.SeatNumber == request.SeatNumber &&
                !t.IsCancelled);

        if (seatAlreadyBooked)
        {
            throw new InvalidOperationException(
                "This seat is already booked for this journey.");
        }

        Fare? fare = await _dbContext.Fares
            .FirstOrDefaultAsync(f =>
                f.TrainTypeId == journey.Train.TrainTypeId &&
                f.OriginStationId == request.OriginStationId &&
                f.DestinationStationId == request.DestinationStationId &&
                f.TravelClass == travelClass);

        if (fare == null)
        {
            throw new InvalidOperationException(
                "Fare not found for this journey segment and travel class.");
        }

        var booking = new Booking
        {
            BookingDate = DateTime.UtcNow,
            TotalAmount = fare.Price,
            Status = BookingStatus.Pending,
            UserId = userId
        };

        var ticket = new Ticket
        {
            SeatNumber = request.SeatNumber,
            TravelClass = travelClass,
            PricePaid = fare.Price,
            IsCancelled = false,
            JourneyId = journey.Id,
            Journey = journey,
            OriginStationId = request.OriginStationId,
            OriginStation = originStop.Station,
            DestinationStationId = request.DestinationStationId,
            DestinationStation = destinationStop.Station,
            Booking = booking
        };

        var payment = new Payment
        {
            Amount = fare.Price,
            Status = PaymentStatus.Pending,
            Booking = booking
        };

        booking.Tickets.Add(ticket);
        booking.Payments.Add(payment);

        await _dbContext.Bookings.AddAsync(booking);
        await _dbContext.SaveChangesAsync();

        await transaction.CommitAsync();

        return new BookingResponse
        {
            BookingId = booking.Id,
            TicketId = ticket.Id,
            JourneyId = journey.Id,
            TrainNumber = journey.Train.TrainNumber,
            OriginStation = originStop.Station.Name,
            DestinationStation = destinationStop.Station.Name,
            SeatNumber = ticket.SeatNumber,
            TravelClass = travelClass.ToString(),
            Price = fare.Price,
            BookingStatus = booking.Status.ToString(),
            PaymentStatus = payment.Status.ToString()
        };
    }

    public async Task CancelBookingAsync(
        string userId,
        int bookingId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("User is not authenticated.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        Booking? booking = await _dbContext.Bookings
            .Include(b => b.Payments)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b =>
                b.Id == bookingId &&
                b.UserId == userId);

        if (booking == null)
        {
            throw new InvalidOperationException("Booking not found.");
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            throw new InvalidOperationException(
                "This booking is already cancelled.");
        }

        if (booking.Payments.Any(p =>
                p.Status == PaymentStatus.Successful))
        {
            throw new InvalidOperationException(
                "Cannot cancel a paid booking. Refund is required.");
        }

        booking.Status = BookingStatus.Cancelled;

        foreach (Ticket ticket in booking.Tickets)
        {
            ticket.IsCancelled = true;
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}