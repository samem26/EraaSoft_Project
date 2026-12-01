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

    public async Task<(BookingResponse? Response, string? Error)> CreateBookingAsync(
        string userId,
        BookingRequest request)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return (null, "User is not authenticated.");
        }

        string? className = request.TravelClass?.Trim();
        if (!TravelClassNames.TryParse(className, out TravelClass travelClass))
        {
            return (null, "Invalid travel class.");
        }
        string travelClassName = travelClass.ToString();

        if (request.SeatNumber <= 0)
        {
            return (null, "Invalid seat number.");
        }

        await using var transaction = await _dbContext.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted);

        // Serialize the availability check and insert for this seat across API instances.
        if (!await _dbContext.LockSeatAsync(request.JourneyId, request.SeatNumber))
        {
            return (null, "Could not reserve this seat right now. Please retry.");
        }

        Journey? journey = await _dbContext.Journeys
            .Include(j => j.Train)
            .Include(j => j.JourneyStops)
                .ThenInclude(js => js.Station)
            .FirstOrDefaultAsync(j => j.Id == request.JourneyId);

        if (journey == null)
        {
            return (null, "Journey not found.");
        }

        if (journey.Status != JourneyStatus.Scheduled)
        {
            return (null, "This journey is not available for booking.");
        }

        if (journey.Train.Capacity is not int capacity)
        {
            return (null, "Train capacity is unknown for this journey.");
        }

        if (request.SeatNumber > capacity)
        {
            return (null, "Seat number exceeds train capacity.");
        }

        JourneyStop? originStop = journey.JourneyStops
            .FirstOrDefault(js => js.StationId == request.OriginStationId);

        JourneyStop? destinationStop = journey.JourneyStops
            .FirstOrDefault(js => js.StationId == request.DestinationStationId);

        if (originStop == null || destinationStop == null)
        {
            return (null, "Origin or destination station is not part of this journey.");
        }

        if (originStop.StopOrder >= destinationStop.StopOrder)
        {
            return (null, "Destination must be after origin.");
        }

        if (originStop.ScheduledDeparture == null ||
            originStop.ScheduledDeparture.Value <= DateTime.UtcNow)
        {
            return (null, "Booking is closed for this journey segment.");
        }

        var journeyStops = _dbContext.JourneyStops.Where(stop => stop.JourneyId == journey.Id);
        var activeSegments =
            from bookedTicket in _dbContext.Tickets
            where bookedTicket.JourneyId == journey.Id &&
                  bookedTicket.SeatNumber == request.SeatNumber &&
                  !bookedTicket.IsCancelled
            join stop in journeyStops on bookedTicket.OriginStationId equals stop.StationId into ticketOrigins
            from origin in ticketOrigins.DefaultIfEmpty()
            join stop in journeyStops on bookedTicket.DestinationStationId equals stop.StationId into ticketDestinations
            from destination in ticketDestinations.DefaultIfEmpty()
            select new { Origin = origin, Destination = destination };

        // Adjacent segments can share a seat. Unresolvable tickets keep the seat reserved.
        bool seatAlreadyBooked = await activeSegments.AnyAsync(segment =>
            segment.Origin == null ||
            segment.Destination == null ||
            segment.Origin.StopOrder >= segment.Destination.StopOrder ||
            (segment.Origin.StopOrder < destinationStop.StopOrder &&
             segment.Destination.StopOrder > originStop.StopOrder));

        if (seatAlreadyBooked)
        {
            return (null, "This seat is already booked for part of this journey segment.");
        }

        Fare? fare = await _dbContext.Fares
            .FirstOrDefaultAsync(f =>
                f.TrainTypeId == journey.Train.TrainTypeId &&
                f.OriginStationId == request.OriginStationId &&
                f.DestinationStationId == request.DestinationStationId &&
                f.TravelClass == travelClassName);

        if (fare == null)
        {
            return (null, "Fare not found for this journey segment and travel class.");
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
            TravelClass = travelClassName,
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

        _dbContext.Bookings.Add(booking);
        await _dbContext.SaveChangesAsync();

        await transaction.CommitAsync();

        var response = new BookingResponse
        {
            BookingId = booking.Id,
            TicketId = ticket.Id,
            JourneyId = journey.Id,
            TrainNumber = journey.Train.TrainNumber,
            OriginStation = originStop.Station.Name,
            DestinationStation = destinationStop.Station.Name,
            SeatNumber = ticket.SeatNumber,
            TravelClass = travelClassName,
            Price = fare.Price,
            BookingStatus = booking.Status.ToString(),
            PaymentStatus = payment.Status.ToString()
        };

        return (response, null);
    }

    public async Task<string?> CancelBookingAsync(
        string userId,
        int bookingId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return "User is not authenticated.";
        }

        // Discover the seat keys before the transaction takes any ticket read locks.
        var seats = await _dbContext.Tickets
            .Where(t => t.BookingId == bookingId && t.Booking.UserId == userId)
            .Select(t => new { t.JourneyId, t.SeatNumber })
            .Distinct()
            .OrderBy(t => t.JourneyId)
            .ThenBy(t => t.SeatNumber)
            .ToListAsync();

        await using var transaction = await _dbContext.Database
            .BeginTransactionAsync(IsolationLevel.Serializable);

        string bookingLock = FormattableString.Invariant($"TrainSystem:Booking:{bookingId}");
        if (!await _dbContext.AcquireTransactionLockAsync(bookingLock))
        {
            return "Could not cancel this booking right now. Please retry.";
        }

        foreach (var seat in seats)
        {
            if (!await _dbContext.LockSeatAsync(seat.JourneyId, seat.SeatNumber))
            {
                return "Could not cancel this booking right now. Please retry.";
            }
        }

        Booking? booking = await _dbContext.Bookings
            .Include(b => b.Payments)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b =>
                b.Id == bookingId &&
                b.UserId == userId);

        if (booking == null)
        {
            return "Booking not found.";
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            return "This booking is already cancelled.";
        }

        if (booking.Payments.Any(p => p.Status == PaymentStatus.Successful))
        {
            return "Cannot cancel a paid booking. Refund is required.";
        }

        booking.Status = BookingStatus.Cancelled;

        foreach (Ticket ticket in booking.Tickets)
        {
            ticket.IsCancelled = true;
        }

        foreach (Payment payment in booking.Payments.Where(p => p.Status == PaymentStatus.Pending))
        {
            payment.Status = PaymentStatus.Cancelled;
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return null;
    }
}
