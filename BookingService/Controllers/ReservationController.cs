using BookingService.BE;
using BookingService.BLL.Interfaces;
using FestivalBooking.BookingService.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;
using BookingService.DTO;

namespace BookingService.Controllers;

[ApiController]
[Route("api/reservations")]
public class ReservationsController : ControllerBase
{
    private readonly IReservationLogic _logic;
    private readonly IBookingSaga _bookingSaga;

    public ReservationsController(
        IReservationLogic logic,
        IBookingSaga bookingSaga)
    {
        _logic = logic;
        _bookingSaga = bookingSaga;
    }

    [HttpGet("{id:guid}")]
    public ActionResult<Reservation> GetById(Guid id)
    {
        var reservation = _logic.GetById(id);

        // Giv klienten et svar, hvis ID'et ikke findes.
        if (reservation is null)
            return NotFound();

        return Ok(reservation);
    }
    [HttpPost]
    public async Task<ActionResult<Reservation>> Create(
        CreateReservationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty)
            return BadRequest("CustomerId skal være udfyldt.");

        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(30);

        Reservation reservation;

        try
        {
            // Opret reservationen og send betalingsanmodningen via RabbitMQ.
            // Vi venter på publiceringen, mens betalingen behandles senere.
            reservation = await _bookingSaga.StartAsync(
                request.CustomerId,
                expiresAt,
                cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return Conflict("Der er ingen ledige billetter.");
        }

        // Kunden får reservationens ID og kan bruge GET til at følge status.
        return CreatedAtAction(
            nameof(GetById),
            new { id = reservation.Id },
            reservation);
    }
}