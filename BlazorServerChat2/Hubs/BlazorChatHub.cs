using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using BlazorServerChat2.Data;
using static BlazorServerChat2.Pages.Index;
using BlazorServerChat2.Shared.Models;

namespace BlazorServerChat2.Hubs
{
    /// <summary>
    /// チャット用SignalRハブ
    /// </summary>
    public class BlazorChatHub : Hub
    {
        public const string HubUrl = "/chat";
        private readonly ILogger<BlazorChatHub> _logger;
        private readonly Room _room;
        private readonly UserChatSettingCache _userChatSettingCache;
        private static readonly ConcurrentDictionary<string, string> ConnectionUsers = new();

        /// <summary>
        /// チャットハブを初期化します。
        /// </summary>
        /// <param name="logger">ロガー</param>
        /// <param name="room">在室管理</param>
        /// <param name="userChatSettingCache">ユーザー名キャッシュ</param>
        public BlazorChatHub(
            ILogger<BlazorChatHub> logger,
            Room room,
            UserChatSettingCache userChatSettingCache)
        {
            _logger = logger;
            _room = room;
            _userChatSettingCache = userChatSettingCache;
        }

        /// <summary>
        /// クライアントへメッセージ送信
        /// </summary>
        /// <param name="username"></param>
        /// <param name="message"></param>
        /// <returns></returns>
        public async Task Broadcast(string username, Message message)
        {
            _logger.LogDebug("Broadcast from {Username}: {Message}", username, message.Body);
            var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(userId))
            {
                _room.SendMsg(userId);
            }
            await Clients.All.SendAsync("Broadcast", username, message);
            await BroadcastRoomStatusAsync();
        }

        /// <summary>
        /// AIメッセージをストリーミング送信（全クライアントへ）
        /// </summary>
        public async Task BroadcastAiMessage(string agentName, string message, DateTime postTime)
        {
            _logger.LogDebug("AI Broadcast from {AgentName}: {Message}", agentName, message);
            await Clients.All.SendAsync("AiMessageReceived", agentName, message, postTime);
        }

        /// <summary>
        /// コネクション接続時
        /// </summary>
        /// <returns></returns>
        public override async Task OnConnectedAsync()
        {
            _logger.LogInformation("{ConnectionId} connected", Context.ConnectionId);
            var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(userId))
            {
                ConnectionUsers[Context.ConnectionId] = userId;
                _room.SendMsg(userId);
                await BroadcastRoomStatusAsync();
            }
            await base.OnConnectedAsync();
        }

        /// <summary>
        /// コネクション切断時
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        public override async Task OnDisconnectedAsync(Exception? e)
        {
            if (e is not null)
            {
                _logger.LogWarning(e, "Disconnected with error: {ConnectionId}", Context.ConnectionId);
            }
            else
            {
                _logger.LogInformation("Disconnected: {ConnectionId}", Context.ConnectionId);
            }
            if (ConnectionUsers.TryRemove(Context.ConnectionId, out var userId)
                && !ConnectionUsers.Values.Contains(userId))
            {
                _room.LeaveRoom(userId);
                await BroadcastRoomStatusAsync();
            }
            await base.OnDisconnectedAsync(e);
        }

        /// <summary>
        /// 最新の在室状況を接続中の全クライアントへ通知します。
        /// </summary>
        private async Task BroadcastRoomStatusAsync()
        {
            var userIds = _room.roomNames.ToArray();
            await _userChatSettingCache.LoadUserNamesAsync(userIds);
            var status = new RoomStatusDto
            {
                RoomCount = userIds.Length,
                RoomNames = userIds
                    .Select(userId => _userChatSettingCache.GetUserName(userId))
                    .Where(userName => !string.IsNullOrWhiteSpace(userName))
                    .Select(userName => userName!)
                    .ToList(),
                RoomUserIds = userIds.ToList()
            };
            await Clients.All.SendAsync("RoomStatusChanged", status);
        }
    }
}
