using BlazorServerChat2.Data;
using BlazorServerChat2.Hubs;
using BlazorServerChat2.Shared.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace BlazorServerChat2.Services;

/// <summary>
/// 準備完了した居酒屋注文を提供するバックグラウンドサービス
/// </summary>
public sealed class IzakayaOrderWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<IzakayaOrderWorker> logger,
    TimeProvider timeProvider) : BackgroundService
{
    /// <summary>
    /// 注文の完了を定期的に検出します。
    /// </summary>
    /// <param name="stoppingToken">停止トークン</param>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ServeReadyOrdersAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "居酒屋注文の提供処理中にエラーが発生しました。");
                await Task.Delay(TimeSpan.FromSeconds(5), timeProvider, stoppingToken);
            }
        }
    }

    /// <summary>
    /// 提供時刻に到達した注文を処理します。
    /// </summary>
    /// <param name="cancellationToken">キャンセルトークン</param>
    private async Task ServeReadyOrdersAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<BlazorChatHub>>();
        var outputCache = scope.ServiceProvider.GetRequiredService<IOutputCacheStore>();
        var stateService = scope.ServiceProvider.GetRequiredService<IzakayaStateService>();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var orders = await context.IzakayaOrders
            .Where(order => order.Status == IzakayaOrderStatus.Preparing && order.ReadyAt <= now)
            .OrderBy(order => order.ReadyAt)
            .Take(25)
            .Select(order => order.OrderId)
            .ToListAsync(cancellationToken);

        foreach (var orderId in orders)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var claimed = await context.IzakayaOrders
                .Where(order =>
                    order.OrderId == orderId
                    && order.Status == IzakayaOrderStatus.Preparing
                    && order.ReadyAt <= now)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(order => order.Status, IzakayaOrderStatus.Served)
                        .SetProperty(order => order.ServedAt, now),
                    cancellationToken);
            if (claimed != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
            }

            var order = await context.IzakayaOrders
                .FirstAsync(order => order.OrderId == orderId, cancellationToken);
            var serviceMessage = $"[ほのか] : {order.UserName}さんの「{order.MenuName}」をお持ちしました！";
            var chat = new Chat
            {
                Time = timeProvider.GetLocalNow().LocalDateTime,
                Name = "ほのか",
                Message = serviceMessage,
                UserId = "AI_HONOKA"
            };
            context.Chats.Add(chat);

            var intoxication = order.IsAlcohol
                ? await stateService.ApplyServedOrderAsync(order, cancellationToken)
                : await stateService.GetStateAsync(order.UserId, saveChanges: false, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var orderDto = ToDto(order);
            try
            {
                await hub.Clients.User(order.UserId).SendAsync(
                    "IzakayaOrderServed",
                    orderDto,
                    intoxication,
                    cancellationToken);
                await hub.Clients.All.SendAsync(
                    "AiMessageReceived",
                    "ほのか",
                    serviceMessage,
                    chat.Time,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "注文 {OrderId} の提供通知に失敗しました。DB処理は完了しています。", order.OrderId);
            }
        }

        if (orders.Count > 0)
        {
            await outputCache.EvictByTagAsync("chats", cancellationToken);
        }
    }

    /// <summary>
    /// 注文エンティティをDTOへ変換します。
    /// </summary>
    /// <param name="order">注文エンティティ</param>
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
