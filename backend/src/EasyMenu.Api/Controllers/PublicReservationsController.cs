using EasyMenu.Api.ErrorHandling;
using EasyMenu.Api.RateLimiting;
using EasyMenu.Application.Reservations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EasyMenu.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Tags("PublicReservations")]
public sealed class PublicReservationsController(ReservationService reservations) : ControllerBase
{
    [HttpPost("api/public/establishments/{slug}/reservations", Name = "placeReservation")]
    [ProducesResponseType<PublicReservationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status400BadRequest, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status402PaymentRequired, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status409Conflict, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status429TooManyRequests, ApiProblem.MediaType)]
    // Counts every attempt, including rejected ones, against the client IP (002 research).
    [EnableRateLimiting(RateLimitingSetup.ReservationPolicy)]
    public async Task<IActionResult> Place(string slug, PlaceReservationRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await reservations.PlaceAsync(slug, request, cancellationToken));

    [HttpGet("api/public/reservations/{publicToken}", Name = "getPublicReservation")]
    [ProducesResponseType<PublicReservationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    public async Task<IActionResult> Get(string publicToken, CancellationToken cancellationToken) =>
        Ok(await reservations.GetByPublicTokenAsync(publicToken, cancellationToken));
}
