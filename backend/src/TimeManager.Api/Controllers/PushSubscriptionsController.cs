using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Управление подписками Web Push (VAPID) для браузерных уведомлений.
/// </summary>
[ApiController]
[Route("api/push-subscriptions")]
[Authorize]
[Produces("application/json")]
public sealed class PushSubscriptionsController : ControllerBase
{
    private readonly IPushSubscriptionService _pushService;

    public PushSubscriptionsController(IPushSubscriptionService pushService)
    {
        _pushService = pushService;
    }

    /// <summary>Получить публичный VAPID-ключ для оформления подписки в браузере.</summary>
    [HttpGet("public-key")]
    [ProducesResponseType(typeof(VapidPublicKeyResponse), StatusCodes.Status200OK)]
    public ActionResult<VapidPublicKeyResponse> GetPublicKey()
    {
        return Ok(_pushService.GetPublicKey());
    }

    /// <summary>Список активных Web Push подписок пользователя.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PushSubscriptionResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PushSubscriptionResponse>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await _pushService.GetAllAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Создать или обновить Web Push подписку.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(PushSubscriptionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PushSubscriptionResponse>> Subscribe(
        CreatePushSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _pushService.SubscribeAsync(
            User.GetUserId(),
            request,
            Request.Headers.UserAgent.ToString(),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Удалить Web Push подписку.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _pushService.DeleteAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }
}
