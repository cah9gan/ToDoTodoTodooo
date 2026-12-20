using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Профиль текущего пользователя и управление аккаунтом.
/// </summary>
[ApiController]
[Route("api/profile")]
[Authorize]
[Produces("application/json")]
public sealed class ProfileController : ControllerBase
{
    private readonly IProfileService _profileService;

    public ProfileController(IProfileService profileService)
    {
        _profileService = profileService;
    }

    /// <summary>Получить данные своего профиля.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> Get(CancellationToken cancellationToken)
    {
        return Ok(await _profileService.GetProfileAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Обновить отображаемое имя и IANA-часовой пояс.</summary>
    [HttpPut]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> Update(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _profileService.UpdateProfileAsync(User.GetUserId(), request, cancellationToken));
    }

    /// <summary>Сменить пароль (отзывает все активные refresh-токены).</summary>
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await _profileService.ChangePasswordAsync(User.GetUserId(), request, cancellationToken);
        return NoContent();
    }

    /// <summary>Запросить смену email (проверяет текущий пароль и отправляет токен на новый email).</summary>
    [HttpPost("change-email")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserProfileResponse>> ChangeEmail(ChangeEmailRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _profileService.RequestEmailChangeAsync(User.GetUserId(), request, cancellationToken));
    }

    /// <summary>Жёсткое удаление аккаунта и всех связанных данных пользователя.</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        await _profileService.DeleteAccountAsync(User.GetUserId(), cancellationToken);
        return NoContent();
    }
}
