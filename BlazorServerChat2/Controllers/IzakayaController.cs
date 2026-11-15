using System.Security.Claims;
using BlazorServerChat2.Data;
using BlazorServerChat2.Hubs;
using BlazorServerChat2.Services;
using BlazorServerChat2.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BlazorServerChat2.Controllers;

/// <summary>
/// 居酒屋メニューと注文を管理するコントローラー
/// </summary>
[ApiController]
[Route("api/izakaya")]
[Authorize(Policy = "ApiPolicy")]
[EnableRateLimiting("api")]
public sealed class IzakayaController(
    ApplicationDbContext context,
    IzakayaStateService stateService,
    TimeProvider timeProvider,
    IHubContext<BlazorChatHub> hubContext,
    IOutputCacheStore outputCacheStore,
    ILogger<IzakayaController> logger) : ControllerBase
{
    /// <summary>
    /// メニューを取得します。
    /// </summary>
    /// <returns>居酒屋メニュー</returns>
    [HttpGet("menu")]
    public async Task<ActionResult<IEnumerable<IzakayaMenuDto>>> GetMenu()
    {
        var menu = await context.MenuMaster
            .AsNoTracking()
            .OrderBy(item => item.IsAlcohol)
            .ThenBy(item => item.Category)
            .ThenBy(item => item.MenuId)
            .ToListAsync(HttpContext.RequestAborted);
        return Ok(menu.Select(ToDto));
    }

    /// <summary>
    /// ログインユーザーの注文履歴を取得します。
    /// </summary>
    /// <returns>注文一覧</returns>
    [HttpGet("orders")]
    public async Task<ActionResult<IEnumerable<IzakayaOrderDto>>> GetOrders()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var orders = await context.IzakayaOrders
            .AsNoTracking()
            .Where(order => order.UserId == userId)
            .OrderByDescending(order => order.OrderedAt)
            .Take(20)
            .ToListAsync(HttpContext.RequestAborted);
        return Ok(orders.Select(ToDto));
    }

    /// <summary>
    /// 現在の酩酊状態を取得します。
    /// </summary>
    /// <returns>酩酊状態</returns>
    [HttpGet("intoxication")]
    public async Task<ActionResult<IntoxicationDto>> GetIntoxication()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        return Ok(await stateService.GetStateAsync(userId, cancellationToken: HttpContext.RequestAborted));
    }

    /// <summary>
    /// 飲食物を注文します。
    /// </summary>
    /// <param name="request">注文要求</param>
    /// <returns>注文結果</returns>
    [HttpPost("orders")]
    public async Task<ActionResult<CreateIzakayaOrderResponse>> CreateOrder(
        [FromBody] CreateIzakayaOrderRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var userName = User.Identity?.Name;
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(userName))
        {
            return Unauthorized();
        }

        var menu = await context.MenuMaster.FindAsync([request.MenuId], HttpContext.RequestAborted);
        if (menu == null)
        {
            return NotFound(new CreateIzakayaOrderResponse
            {
                ErrorMessage = "メニューが見つかりません。"
            });
        }

        if (menu.IsAlcohol && !request.AlcoholConfirmed)
        {
            return BadRequest(new CreateIzakayaOrderResponse
            {
                ErrorMessage = "お酒の提供演出には成人向け表示の確認が必要です。"
            });
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 128)
        {
            return BadRequest(new CreateIzakayaOrderResponse
            {
                ErrorMessage = "注文識別キーが不正です。画面を再読み込みしてください。"
            });
        }

        var existingOrder = await context.IzakayaOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(
                order => order.UserId == userId && order.IdempotencyKey == request.IdempotencyKey,
                HttpContext.RequestAborted);
        if (existingOrder != null)
        {
            var existingBalance = await context.Osaifus
                .AsNoTracking()
                .Where(wallet => wallet.Name == userName)
                .Select(wallet => wallet.Kingaku)
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
            return Ok(new CreateIzakayaOrderResponse
            {
                Success = true,
                Order = ToDto(existingOrder),
                RemainingBalance = existingBalance
            });
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var order = new IzakayaOrder
        {
            OrderId = Guid.NewGuid(),
            IdempotencyKey = request.IdempotencyKey,
            UserId = userId,
            UserName = userName,
            MenuId = menu.MenuId,
            MenuName = menu.MenuName ?? "メニュー",
            Price = menu.Price,
            IsAlcohol = menu.IsAlcohol,
            IntoxicationPoints = menu.IntoxicationPoints,
            SlurThreshold = menu.SlurThreshold,
            OrderedAt = now,
            ReadyAt = now.AddSeconds(Math.Max(menu.WaitTime, 1)),
            Status = IzakayaOrderStatus.Preparing
        };

        await using var transaction = await context.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        var charged = await context.Osaifus
            .Where(wallet => wallet.Name == userName && wallet.Kingaku >= order.Price)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(wallet => wallet.Kingaku, wallet => wallet.Kingaku - order.Price),
                HttpContext.RequestAborted);
        if (charged != 1)
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            var balance = await context.Osaifus
                .AsNoTracking()
                .Where(wallet => wallet.Name == userName)
                .Select(wallet => wallet.Kingaku)
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
            return BadRequest(new CreateIzakayaOrderResponse
            {
                ErrorMessage = $"残高が足りません。現在 {balance} 円、注文には {order.Price} 円必要です。",
                RemainingBalance = balance
            });
        }

        context.IzakayaOrders.Add(order);
        var acceptedMessage = $"[ほのか] : {userName}さんのご注文「{order.MenuName}」を承りました。";
        var chat = new Chat
        {
            Time = timeProvider.GetLocalNow().LocalDateTime,
            Name = "ほのか",
            Message = acceptedMessage,
            UserId = "AI_HONOKA"
        };
        context.Chats.Add(chat);
        await context.SaveChangesAsync(HttpContext.RequestAborted);
        var remainingBalance = await context.Osaifus
            .AsNoTracking()
            .Where(wallet => wallet.Name == userName)
            .Select(wallet => wallet.Kingaku)
            .FirstAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);

        var orderDto = ToDto(order);
        try
        {
            await outputCacheStore.EvictByTagAsync("chats", HttpContext.RequestAborted);
            await hubContext.Clients.User(userId).SendAsync(
                "IzakayaOrderAccepted",
                orderDto,
                HttpContext.RequestAborted);
            await hubContext.Clients.All.SendAsync(
                "AiMessageReceived",
                "ほのか",
                acceptedMessage,
                chat.Time,
                HttpContext.RequestAborted);
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("注文 {OrderId} は保存後にクライアント接続が切断されました。", order.OrderId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "注文 {OrderId} の通知に失敗しました。注文自体は保存済みです。", order.OrderId);
        }

        logger.LogInformation(
            "Izakaya order {OrderId} accepted for {UserName}: {MenuName}",
            order.OrderId,
            userName,
            order.MenuName);

        return Ok(new CreateIzakayaOrderResponse
        {
            Success = true,
            Order = orderDto,
            RemainingBalance = remainingBalance
        });
    }

    /// <summary>
    /// メニューをDTOへ変換します。
    /// </summary>
    /// <param name="menu">メニュー</param>
    /// <returns>メニューDTO</returns>
    private static IzakayaMenuDto ToDto(MenuMaster menu) => new()
    {
        MenuId = menu.MenuId,
        Name = menu.MenuName ?? "メニュー",
        Category = menu.Category,
        Description = menu.Description,
        Price = menu.Price,
        WaitSeconds = menu.WaitTime,
        IsAlcohol = menu.IsAlcohol,
        AlcoholPercent = menu.AlcoholPercent
    };

    /// <summary>
    /// 注文をDTOへ変換します。
    /// </summary>
    /// <param name="order">注文</param>
    /// <returns>注文DTO</returns>
    private static IzakayaOrderDto ToDto(IzakayaOrder order) => new()
    {
        OrderId = order.OrderId,
        MenuName = order.MenuName,
        Status = order.Status.ToString(),
        OrderedAt = order.OrderedAt,
        ReadyAt = order.ReadyAt,
        ServedAt = order.ServedAt,
        Price = order.Price,
        IsAlcohol = order.IsAlcohol
    };

}
