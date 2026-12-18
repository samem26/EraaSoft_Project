
using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Bookings;
using TrainSystem.Api.Models.Enums;

namespace TrainSystem.Api.Services;

public class BookingService : IBookingService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IStringLocalizer _localizer;

    public BookingService(
        ApplicationDbContext dbContext,
        IStringLocalizerFactory factory)
    {
        _dbContext = dbContext;

        _localizer = factory.Create(
            "LocalizationController",
            "TrainSystem.Api");
    }

    public async Task<BookingOptionsResponse?> GetBookingOptionsAsync(
        int journeyId, int originStationId, int destinationStationId)
    {
        var journey = await _dbContext.Journeys.AsNoTracking()
            .Include(item => item.Train)
            .Include(item => item.JourneyStops)
            .FirstOrDefaultAsync(item => item.Id == journeyId);

        var origin = journey?.JourneyStops
            .FirstOrDefault(stop => stop.StationId == originStationId);

        var destination = journey?.JourneyStops
            .FirstOrDefault(stop => stop.StationId == destinationStationId);

        if (journey == null || origin == null || destination == null ||
            origin.StopOrder >= destination.StopOrder)
        {
            return null;
        }

        var classNames = Enum.GetNames<TravelClass>();

        var fares = await GetSegmentFares(
                journey.Train.TrainTypeId,
                originStationId,
                destinationStationId)
            .Where(fare => classNames.Contains(fare.TravelClass))
            .OrderBy(fare => fare.TravelClass)
            .Select(fare => new BookingFare
            {
                TravelClass = fare.TravelClass,
                Price = fare.Price,
                PriceMax = fare.PriceMax
            })
            .ToListAsync();

        var options = new BookingOptionsResponse
        {
            Capacity = journey.Train.Capacity,
            Fares = fares
        };

        if (journey.Status != JourneyStatus.Scheduled)
        {
            options.UnavailableReason =
                _localizer["JourneyNotAvailable"].Value;
        }
        else if (await IsBookingClosedAsync(journey, origin))
        {
            options.UnavailableReason =
                _localizer["BookingClosed"].Value;
        }
        else if (options.Capacity == null)
        {
            options.UnavailableReason =
                _localizer["TrainCapacityUnknown"].Value;
        }
        else if (fares.Count == 0)
        {
            options.UnavailableReason =
                _localizer["FareNotFound"].Value;
        }
        else
        {
            options.ReservedSeatNumbers = await GetReservedSeats(
                    journeyId,
                    origin.StopOrder,
                    destination.StopOrder)
                .Where(seat => seat >= 1 && seat <= options.Capacity.Value)
                .Distinct()
                .OrderBy(seat => seat)
                .ToListAsync();

            if (options.ReservedSeatNumbers.Count >= options.Capacity.Value)
            {
                options.UnavailableReason =
                    _localizer["NoSeatsAvailable"].Value;
            }
        }

        return options;
    }

    public async Task<(BookingResponse? Response, string? Error)> CreateBookingAsync(
        string userId,
        BookingRequest request)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return (null, _localizer["UserNotAuthenticated"].Value);
        }

        string? className = request.TravelClass?.Trim();

        if (!TravelClassNames.TryParse(className, out TravelClass travelClass))
        {
            return (null, _localizer["InvalidTravelClass"].Value);
        }

        string travelClassName = travelClass.ToString();

        if (request.SeatNumber <= 0)
        {
            return (null, _localizer["InvalidSeatNumber"].Value);
        }

        await using var transaction = await _dbContext.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted);

        // Serialize the availability check and insert for this seat across API instances.
        if (!await _dbContext.LockSeatAsync(
                request.JourneyId,
                request.SeatNumber))
        {
            return (null, _localizer["SeatReservationRetry"].Value);
        }

        Journey? journey = await _dbContext.Journeys
            .Include(j => j.Train)
            .Include(j => j.JourneyStops)
                .ThenInclude(js => js.Station)
            .FirstOrDefaultAsync(j => j.Id == request.JourneyId);

        if (journey == null)
        {
            return (null, _localizer["JourneyNotFound"].Value);
        }

        if (journey.Status != JourneyStatus.Scheduled)
        {
            return (null, _localizer["JourneyNotAvailable"].Value);
        }

        if (journey.Train.Capacity is not int capacity)
        {
            return (null, _localizer["TrainCapacityUnknown"].Value);
        }

        if (request.SeatNumber > capacity)
        {
            return (null, _localizer["SeatNumberExceedsCapacity"].Value);
        }

        JourneyStop? originStop = journey.JourneyStops
            .FirstOrDefault(js => js.StationId == request.OriginStationId);

        JourneyStop? destinationStop = journey.JourneyStops
            .FirstOrDefault(js => js.StationId == request.DestinationStationId);

        if (originStop == null || destinationStop == null)
        {
            return (null, _localizer["OriginDestinationNotPart"].Value);
        }

        if (originStop.StopOrder >= destinationStop.StopOrder)
        {
            return (null, _localizer["DestinationMustBeAfterOrigin"].Value);
        }

        if (await IsBookingClosedAsync(journey, originStop))
        {
            return (null, _localizer["BookingClosed"].Value);
        }

        bool seatAlreadyBooked = await GetReservedSeats(
                journey.Id,
                originStop.StopOrder,
                destinationStop.StopOrder)
            .AnyAsync(seat => seat == request.SeatNumber);

        if (seatAlreadyBooked)
        {
            return (null, _localizer["SeatAlreadyBooked"].Value);
        }

        Fare? fare = await GetSegmentFares(
                journey.Train.TrainTypeId,
                request.OriginStationId,
                request.DestinationStationId)
            .FirstOrDefaultAsync(item => item.TravelClass == travelClassName);

        if (fare == null)
        {
            return (null, _localizer["FareNotFound"].Value);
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
            return _localizer["UserNotAuthenticated"].Value;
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

        string bookingLock =
            FormattableString.Invariant($"TrainSystem:Booking:{bookingId}");

        if (!await _dbContext.AcquireTransactionLockAsync(bookingLock))
        {
            return _localizer["BookingCancelRetry"].Value;
        }

        foreach (var seat in seats)
        {
            if (!await _dbContext.LockSeatAsync(
                    seat.JourneyId,
                    seat.SeatNumber))
            {
                return _localizer["BookingCancelRetry"].Value;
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
            return _localizer["BookingNotFound"].Value;
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            return _localizer["BookingAlreadyCancelled"].Value;
        }

        if (booking.Payments.Any(
                p => p.Status == PaymentStatus.Successful))
        {
            return _localizer["CannotCancelPaidBooking"].Value;
        }

        booking.Status = BookingStatus.Cancelled;

        foreach (Ticket ticket in booking.Tickets)
        {
            ticket.IsCancelled = true;
        }

        foreach (Payment payment in booking.Payments.Where(
                     p => p.Status == PaymentStatus.Pending))
        {
            payment.Status = PaymentStatus.Cancelled;
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return null;
    }

    private async Task<bool> IsBookingClosedAsync(
        Journey journey,
        JourneyStop origin)
    {
        if (origin.ScheduledDeparture == null ||
            origin.ScheduledDeparture.Value <= DateTime.UtcNow ||
            origin.ActualDeparture.HasValue ||
            journey.JourneyStops.Any(stop =>
                stop.StopOrder > origin.StopOrder &&
                (stop.ActualArrival.HasValue ||
                 stop.ActualDeparture.HasValue)))
        {
            return true;
        }

        return await _dbContext.StationReports.AnyAsync(report =>
            report.JourneyStop.JourneyId == journey.Id &&
            (report.JourneyStop.StopOrder > origin.StopOrder ||
             (report.JourneyStopId == origin.Id &&
              (report.EventType == StationEventType.Departure ||
               report.EventType == StationEventType.Passage))));
    }

    private IQueryable<Fare> GetSegmentFares(
        int trainTypeId,
        int originStationId,
        int destinationStationId)
    {
        return _dbContext.Fares.Where(fare =>
            fare.TrainTypeId == trainTypeId &&
            fare.OriginStationId == originStationId &&
            fare.DestinationStationId == destinationStationId);
    }

    private IQueryable<int> GetReservedSeats(
        int journeyId,
        int originOrder,
        int destinationOrder)
    {
        var stops = _dbContext.JourneyStops
            .Where(stop => stop.JourneyId == journeyId);

        // Adjacent segments can share a seat. Unresolvable tickets keep the seat reserved.
        return from ticket in _dbContext.Tickets
               where ticket.JourneyId == journeyId && !ticket.IsCancelled
               join stop in stops on ticket.OriginStationId equals stop.StationId into origins
               from origin in origins.DefaultIfEmpty()
               join stop in stops on ticket.DestinationStationId equals stop.StationId into destinations
               from destination in destinations.DefaultIfEmpty()
               where origin == null ||
                     destination == null ||
                     origin.StopOrder >= destination.StopOrder ||
                     (origin.StopOrder < destinationOrder &&
                      destination.StopOrder > originOrder)
               select ticket.SeatNumber;
    }
}
