using EasyMenu.Api.ErrorHandling;
using EasyMenu.Application.Reservations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EasyMenu.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/public/establishments/{slug}/spaces")]
[Tags("PublicReservations")]
public sealed class PublicSpacesController(PublicSpaceService publicSpaces) : ControllerBase
{
    [HttpGet(Name = "getPublicSpaces")]
    [ProducesResponseType<PublicSpaceListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    public async Task<IActionResult> List(string slug, CancellationToken cancellationToken) =>
        Ok(await publicSpaces.ListAsync(slug, cancellationToken));

    [HttpGet("{spaceId:guid}/availability", Name = "getSpaceAvailability")]
    [ProducesResponseType<SpaceAvailabilityResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    public async Task<IActionResult> GetAvailability(string slug, Guid spaceId, CancellationToken cancellationToken) =>
        Ok(await publicSpaces.GetAvailabilityAsync(slug, spaceId, cancellationToken));
}
