using System.ComponentModel.DataAnnotations;
using EasyMenu.Api.Auth;
using EasyMenu.Api.ErrorHandling;
using EasyMenu.Application.Reservations;
using EasyMenu.Domain.Reservations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EasyMenu.Api.Controllers;

[ApiController]
[Route("api/reservations")]
[Tags("Reservations")]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
[ProducesResponseType<ApiProblem>(StatusCodes.Status401Unauthorized, ApiProblem.MediaType)]
[ProducesResponseType<ApiProblem>(StatusCodes.Status403Forbidden, ApiProblem.MediaType)]
public sealed class ReservationsController(ReservationAdminService reservations) : ControllerBase
{
    [HttpGet(Name = "listReservations")]
    [ProducesResponseType<AdminReservationPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status400BadRequest, ApiProblem.MediaType)]
    public async Task<IActionResult> List(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? spaceId,
        [FromQuery] ReservationStatus? status,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, ReservationAdminService.MaxPageSize)] int pageSize = ReservationAdminService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        Ok(await reservations.ListAsync(from, to, spaceId, status, page, pageSize, cancellationToken));

    [HttpPut("{reservationId:guid}/cancel", Name = "cancelReservation")]
    [ProducesResponseType<AdminReservationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status400BadRequest, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status409Conflict, ApiProblem.MediaType)]
    public async Task<IActionResult> Cancel(Guid reservationId, CancelReservationRequest request, CancellationToken cancellationToken) =>
        Ok(await reservations.CancelAsync(reservationId, request.Reason, cancellationToken));
}
