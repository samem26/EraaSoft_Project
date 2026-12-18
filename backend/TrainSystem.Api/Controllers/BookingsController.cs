
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Bookings;
using TrainSystem.Api.Models.Enums;
using TrainSystem.Api.Services;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Passenger")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public BookingsController(
        IBookingService bookingService,
        ApplicationDbContext context,
        IStringLocalizerFactory factory)
    {
        _bookingService = bookingService;
        _context = context;

        _localizer = factory.Create(
            "LocalizationController",
            "TrainSystem.Api");
    }

    private string? UserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? User.FindFirstValue("sub");

    [HttpGet]
    public async Task<IActionResult> GetMyBookings()
    {
        var userId = UserId;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var bookings = await _context.Bookings
            .Where(booking => booking.UserId == userId)
            .OrderByDescending(booking => booking.BookingDate)
            .ThenByDescending(booking => booking.Id)
            .Select(booking => new
            {
                booking.Id,
                booking.BookingDate,
                booking.TotalAmount,
                booking.Status,
                TicketCount = booking.Tickets.Count,
                PaymentStatuses = booking.Payments
                    .Select(payment => payment.Status)
                    .ToList()
            })
            .ToListAsync();

        return Ok(bookings.Select(booking => new
        {
            booking.Id,
            BookingDate = DateTime.SpecifyKind(
                booking.BookingDate,
                DateTimeKind.Utc),
            booking.TotalAmount,
            Status = booking.Status.ToString(),
            booking.TicketCount,
            PaymentStatuses = booking.PaymentStatuses
                .Select(status => status.ToString())
        }));
    }

    [HttpGet("{bookingId:int}")]
    public async Task<IActionResult> GetById(int bookingId)
    {
        var userId = UserId;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var booking = await _context.Bookings
            .AsNoTracking()
            .AsSingleQuery()
            .Include(item => item.Tickets)
                .ThenInclude(ticket => ticket.Journey)
                .ThenInclude(journey => journey.Train)
            .Include(item => item.Tickets)
                .ThenInclude(ticket => ticket.OriginStation)
            .Include(item => item.Tickets)
                .ThenInclude(ticket => ticket.DestinationStation)
            .Include(item => item.Payments)
            .FirstOrDefaultAsync(
                item => item.Id == bookingId && item.UserId == userId);

        if (booking == null)
        {
            return NotFound();
        }

        return Ok(new
        {
            booking.Id,
            BookingDate = DateTime.SpecifyKind(
                booking.BookingDate,
                DateTimeKind.Utc),
            booking.TotalAmount,
            Status = booking.Status.ToString(),
            CanCancel = booking.Status != BookingStatus.Cancelled &&
                !booking.Payments.Any(
                    payment => payment.Status == PaymentStatus.Successful),
            Tickets = booking.Tickets
                .OrderBy(ticket => ticket.Id)
                .Select(TicketDetails),
            Payments = booking.Payments
                .OrderBy(payment => payment.Id)
                .Select(PaymentDetails)
        });
    }

    [HttpGet("tickets")]
    public async Task<IActionResult> GetMyTickets()
    {
        var userId = UserId;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var tickets = await _context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.Booking.UserId == userId)
            .Include(ticket => ticket.Journey)
                .ThenInclude(journey => journey.Train)
            .Include(ticket => ticket.OriginStation)
            .Include(ticket => ticket.DestinationStation)
            .OrderByDescending(ticket => ticket.Id)
            .ToListAsync();

        return Ok(tickets.Select(TicketDetails));
    }

    [HttpGet("payments")]
    public async Task<IActionResult> GetMyPayments()
    {
        var userId = UserId;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var payments = await _context.Payments
            .AsNoTracking()
            .Where(payment => payment.Booking.UserId == userId)
            .OrderByDescending(payment => payment.Id)
            .ToListAsync();

        return Ok(payments.Select(PaymentDetails));
    }

    [HttpPost]
    public async Task<IActionResult> CreateBooking(BookingRequest request)
    {
        string? userId = UserId;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var (response, error) =
            await _bookingService.CreateBookingAsync(userId, request);

        if (error is not null)
        {
            return BadRequest(new { message = error });
        }

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("{bookingId:int}/cancel")]
    public async Task<IActionResult> CancelBooking(int bookingId)
    {
        string? userId = UserId;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        string? error =
            await _bookingService.CancelBookingAsync(userId, bookingId);

        if (error is not null)
        {
            return BadRequest(new { message = error });
        }

        return Ok(new
        {
            message = _localizer["BookingCancelledSuccessfully"].Value,
            bookingId
        });
    }

    private static object TicketDetails(Ticket ticket)
    {
        return new
        {
            ticket.Id,
            ticket.BookingId,
            ticket.JourneyId,
            ticket.Journey.JourneyDate,
            ticket.Journey.Train.TrainNumber,
            OriginStation = ticket.OriginStation.Name,
            DestinationStation = ticket.DestinationStation.Name,
            ticket.SeatNumber,
            ticket.TravelClass,
            ticket.IsCancelled,
            ticket.PricePaid
        };
    }

    private static object PaymentDetails(Payment payment)
    {
        return new
        {
            payment.Id,
            payment.BookingId,
            payment.Amount,
            Status = payment.Status.ToString(),
            PaidAt = payment.PaidAt.HasValue
                ? DateTime.SpecifyKind(
                    payment.PaidAt.Value,
                    DateTimeKind.Utc)
                : (DateTime?)null
        };
    }
}
