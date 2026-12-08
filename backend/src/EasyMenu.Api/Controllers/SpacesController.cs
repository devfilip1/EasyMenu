using EasyMenu.Api.Auth;
using EasyMenu.Api.ErrorHandling;
using EasyMenu.Application.Common;
using EasyMenu.Application.Reservations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EasyMenu.Api.Controllers;

[ApiController]
[Route("api/spaces")]
[Tags("Spaces")]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
[ProducesResponseType<ApiProblem>(StatusCodes.Status401Unauthorized, ApiProblem.MediaType)]
[ProducesResponseType<ApiProblem>(StatusCodes.Status403Forbidden, ApiProblem.MediaType)]
public sealed class SpacesController(SpaceService spaces) : ControllerBase
{
    [HttpGet(Name = "listSpaces")]
    [ProducesResponseType<IReadOnlyList<SpaceResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await spaces.ListAsync(cancellationToken));

    [HttpPost(Name = "createSpace")]
    [ProducesResponseType<SpaceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status400BadRequest, ApiProblem.MediaType)]
    public async Task<IActionResult> Create(SpaceRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await spaces.CreateAsync(request, cancellationToken));

    [HttpGet("{id:guid}", Name = "getSpace")]
    [ProducesResponseType<SpaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await spaces.GetAsync(id, cancellationToken));

    [HttpPut("{id:guid}", Name = "updateSpace")]
    [ProducesResponseType<SpaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status400BadRequest, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    public async Task<IActionResult> Update(Guid id, SpaceRequest request, CancellationToken cancellationToken) =>
        Ok(await spaces.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}", Name = "deleteSpace")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status409Conflict, ApiProblem.MediaType)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await spaces.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    // Same rules and limits as the menu item photo (002 research R6).
    [HttpPut("{id:guid}/photo", Name = "uploadSpacePhoto")]
    [Consumes("multipart/form-data")]
    [LimitedMultipartBody(MenuItemsController.PhotoRequestLimitBytes)]
    [PayloadTooLargeCode(PhotoUploads.ImageTooLarge)]
    [ProducesResponseType<SpaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status400BadRequest, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status413PayloadTooLarge, ApiProblem.MediaType)]
    public async Task<IActionResult> UploadPhoto(
        Guid id, [FromForm] MenuItemsController.PhotoUploadForm form, CancellationToken cancellationToken)
    {
        await using var content = form.File.OpenReadStream();
        return Ok(await spaces.SetPhotoAsync(id, content, form.File.Length, cancellationToken));
    }

    [HttpDelete("{id:guid}/photo", Name = "deleteSpacePhoto")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiProblem>(StatusCodes.Status404NotFound, ApiProblem.MediaType)]
    public async Task<IActionResult> DeletePhoto(Guid id, CancellationToken cancellationToken)
    {
        await spaces.DeletePhotoAsync(id, cancellationToken);
        return NoContent();
    }
}
