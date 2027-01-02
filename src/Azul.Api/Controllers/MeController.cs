using Azul.Api.Common.Security;
using Azul.Api.DTOs.Auth;
using Azul.Api.DTOs.Providers;
using Azul.Api.Services.Auth;
using Azul.Api.Services.Auth.GooglePhoto;
using Azul.Api.Services.Providers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azul.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/me")]
public class MeController(
    IAuthService authService,
    IProviderReadService providerReadService,
    IProviderWriteService providerWriteService,
    IProviderPhotoService providerPhotoService,
    IGooglePhotoService googlePhotoService) : ControllerBase
{
    // A bit over the 5 MB photo limit, so a slightly bigger file still reaches the service and gets photo_too_large.
    private const long PhotoRequestLimitBytes = 10 * 1024 * 1024;

    [HttpGet]
    [ProducesResponseType<MeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MeDto>> Get()
    {
        return Ok(await authService.GetMeAsync(User));
    }

    // The Google account picture at 512 px, to offer it as the ficha photo (the front crops and uploads it).
    // 204 when there is nothing to offer: no picture, Google's default initial, or it could not be downloaded.
    [HttpGet("google-photo")]
    [EnableRateLimiting("google-photo")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> GetGooglePhoto(CancellationToken cancellationToken)
    {
        var photo = await googlePhotoService.GetAsync(User.GetUserId(), cancellationToken);
        if (photo is null)
        {
            return NoContent();
        }

        return File(photo.Bytes, photo.ContentType);
    }

    // La ficha de quien ingresó, con su estado (en revisión, publicada...). 404 si todavía no creó una.
    [HttpGet("provider")]
    [ProducesResponseType<MyProviderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MyProviderDto>> GetProvider()
    {
        return Ok(await providerReadService.GetMineAsync(User.GetUserId()));
    }

    // Edit the signed-in user's own ficha. There is no id in the route, so nobody can edit someone else's.
    [HttpPut("provider")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> UpdateProvider([FromBody] ProviderSaveDto dto)
    {
        await providerWriteService.UpdateMineAsync(User.GetUserId(), dto);
        return NoContent();
    }

    // Delete the signed-in user's own ficha.
    [HttpDelete("provider")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteProvider()
    {
        await providerWriteService.DeleteMineAsync(User.GetUserId());
        return NoContent();
    }

    // Upload or replace the photo of the signed-in user's own ficha (multipart/form-data, field "photo").
    // No body in the answer: the photo URL is part of the ficha (GET /api/me/provider).
    [HttpPut("provider/photo")]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("photo-upload")]
    [RequestSizeLimit(PhotoRequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoRequestLimitBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> UploadProviderPhoto(IFormFile? photo)
    {
        await providerPhotoService.UploadMineAsync(User.GetUserId(), photo);
        return NoContent();
    }

    // Remove the photo of the signed-in user's own ficha.
    [HttpDelete("provider/photo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> DeleteProviderPhoto()
    {
        await providerPhotoService.DeleteMineAsync(User.GetUserId());
        return NoContent();
    }
}
