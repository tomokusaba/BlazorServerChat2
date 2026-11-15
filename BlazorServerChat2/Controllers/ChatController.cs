using BlazorServerChat2.Data;
using BlazorServerChat2.Services;
using BlazorServerChat2.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Markdig;
using Ganss.Xss;
using System.Text.RegularExpressions;

namespace BlazorServerChat2.Controllers;

/// <summary>
/// チャット関連のWeb APIコントローラー
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "ApiPolicy")]
[EnableRateLimiting("api")]
public class ChatController(
    ApplicationDbContext context,
    Room room,
    UserChatSettingCache userChatSettingCache,
    IOutputCacheStore outputCacheStore,
    HtmlSanitizer htmlSanitizer,
    IzakayaStateService izakayaStateService,
    ILogger<ChatController> logger) : ControllerBase
{
    /// <summary>
    /// 一度に取得できるチャット数の上限
    /// </summary>
    private const int MaxPageSize = 200;

    /// <summary>
    /// チャット一覧を取得
    /// </summary>
    /// <param name="page">ページ番号（デフォルト: 1）</param>
    /// <param name="pageSize">ページサイズ（デフォルト: 50）</param>
    /// <returns>チャット一覧</returns>
    [HttpGet]
    [AllowAnonymous]
    [OutputCache(PolicyName = "public-chat")]
    public async Task<ActionResult<IEnumerable<ChatDto>>> GetChats(
        [FromQuery] int page = 1, 
        [FromQuery] int pageSize = 50)
    {
        page = Math.Clamp(page, 1, 10_000);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        logger.LogInformation("Getting chats - Page: {Page}, PageSize: {PageSize}", page, pageSize);
        
        var chats = await context.Chats
            .AsNoTracking()
            .OrderByDescending(c => c.Time)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new ChatDto
            {
                Time = c.Time,
                Name = c.Name,
                Message = c.Message,
                UserId = c.UserId
            })
            .ToListAsync(HttpContext.RequestAborted);

        RenderAiMessages(chats);
        return Ok(chats);
    }

    /// <summary>
    /// 指定日時より新しいチャットを取得
    /// </summary>
    /// <param name="afterTime">この日時以降のチャットを取得</param>
    /// <param name="pageSize">一度に取得するチャット数</param>
    /// <returns>チャット一覧</returns>
    [HttpGet("after")]
    public async Task<ActionResult<IEnumerable<ChatDto>>> GetChatsAfter(
        [FromQuery] DateTime afterTime,
        [FromQuery] int pageSize = 100)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var chats = await context.Chats
            .AsNoTracking()
            .Where(c => c.Time > afterTime)
            .OrderBy(c => c.Time)
            .Take(pageSize)
            .Select(c => new ChatDto
            {
                Time = c.Time,
                Name = c.Name,
                Message = c.Message,
                UserId = c.UserId
            })
            .ToListAsync(HttpContext.RequestAborted);

        RenderAiMessages(chats);
        return Ok(chats);
    }

    /// <summary>
    /// 最新のチャット時刻を取得
    /// </summary>
    /// <returns>最新チャット時刻</returns>
    [HttpGet("latest-time")]
    public async Task<ActionResult<DateTime?>> GetLatestTime()
    {
        var latestTime = await context.Chats
            .AsNoTracking()
            .OrderByDescending(c => c.Time)
            .Select(c => (DateTime?)c.Time)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);

        return Ok(latestTime);
    }

    /// <summary>
    /// 在室状況を取得
    /// </summary>
    /// <returns>在室状況</returns>
    [HttpGet("room-status")]
    [AllowAnonymous]
    public async Task<ActionResult<RoomStatusDto>> GetRoomStatus()
    {
        var userIds = room.roomNames.ToArray();
        await userChatSettingCache.LoadUserNamesAsync(userIds);
        // UserIdからユーザー名に変換
        var userNames = userIds
            .Select(userId => userChatSettingCache.GetUserName(userId))
            .Where(userName => !string.IsNullOrWhiteSpace(userName))
            .Select(userName => userName!)
            .ToList();
            
        return Ok(new RoomStatusDto
        {
            RoomCount = userIds.Length,
            RoomNames = userNames,
            RoomUserIds = userIds.ToList()
        });
    }

    /// <summary>
    /// チャットを送信（通常発言 - 100円獲得）
    /// </summary>
    [HttpPost("send")]
    public async Task<ActionResult<SendChatResponse>> SendChat([FromBody] SendChatRequest request)
    {
        var userName = User.Identity?.Name;
        var userId = User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")?.Value;
        if (!string.IsNullOrEmpty(userId))
        {
            room.SendMsg(userId);
        }
        
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest(new SendChatResponse { Success = false, ErrorMessage = "メッセージを入力してください" });
        }

        // [ほのか]から始まるメッセージは送信不可
        if (request.Message.StartsWith("[ほのか]"))
        {
            return BadRequest(new SendChatResponse { Success = false, ErrorMessage = "このメッセージは送信できません" });
        }

        if (!string.IsNullOrEmpty(userId))
        {
            request.Message = await izakayaStateService.TransformMessageAsync(
                userId,
                request.Message,
                HttpContext.RequestAborted);
        }

        // チャットを保存
        var chat = new Chat
        {
            Name = userName ?? string.Empty,
            Message = request.Message,
            UserId = userId ?? string.Empty
        };
        context.Chats.Add(chat);

        // お財布に100円追加
        var osaifu = await context.Osaifus.FindAsync(userName);
        if (osaifu != null)
        {
            osaifu.Kingaku += 100;
        }
        else
        {
            context.Osaifus.Add(new Osaifu { Name = userName, Kingaku = 100 });
        }

        await context.SaveChangesAsync(HttpContext.RequestAborted);
        await outputCacheStore.EvictByTagAsync("chats", HttpContext.RequestAborted);

        return Ok(new SendChatResponse 
        { 
            Success = true, 
            RemainingBalance = osaifu?.Kingaku ?? 100,
            Chat = new ChatDto
            {
                Time = chat.Time,
                Name = chat.Name,
                Message = chat.Message,
                UserId = chat.UserId
            }
        });
    }

    /// <summary>
    /// ネタをランダムで取得（ほのかが質問）
    /// </summary>
    [HttpPost("neta")]
    public async Task<ActionResult<SendChatResponse>> GetRandomNeta()
    {
        var userName = User.Identity?.Name;
        var userId = User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")?.Value;

        var neta = await context.NetaMastar
            .AsNoTracking()
            .OrderBy(_ => Guid.NewGuid())
            .Select(n => n.Neta)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);

        if (neta == null)
        {
            return Ok(new SendChatResponse { Success = false, ErrorMessage = "ネタがありません" });
        }

        var message = $"[ほのか] : {userName}さん{neta}";

        // チャットを保存
        var chat = new Chat
        {
            Name = userName ?? string.Empty,
            Message = message,
            UserId = userId ?? string.Empty
        };
        context.Chats.Add(chat);
        await context.SaveChangesAsync(HttpContext.RequestAborted);
        await outputCacheStore.EvictByTagAsync("chats", HttpContext.RequestAborted);

        return Ok(new SendChatResponse 
        { 
            Success = true, 
            Chat = new ChatDto
            {
                Time = chat.Time,
                Name = chat.Name,
                Message = chat.Message,
                UserId = chat.UserId
            }
        });
    }

    /// <summary>
    /// 入室（おかえりメッセージ生成）
    /// </summary>
    [HttpPost("enter")]
    public async Task<ActionResult<SendChatResponse>> Enter()
    {
        var userName = User.Identity?.Name;
        var userId = User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")?.Value;

        // ルームに追加（Roomクラスのメソッドを使用）
        if (!string.IsNullOrEmpty(userId))
        {
            room.SendMsg(userId);
        }

        // 入室メッセージを保存
        var message = $"[ほのか] : {userName}さん おかえりなさい";
        var chat = new Chat
        {
            Name = userName ?? string.Empty,
            Message = message,
            UserId = userId ?? string.Empty
        };
        context.Chats.Add(chat);
        await context.SaveChangesAsync(HttpContext.RequestAborted);
        await outputCacheStore.EvictByTagAsync("chats", HttpContext.RequestAborted);

        return Ok(new SendChatResponse 
        { 
            Success = true, 
            Chat = new ChatDto
            {
                Time = chat.Time,
                Name = chat.Name,
                Message = chat.Message,
                UserId = chat.UserId
            }
        });
    }

    /// <summary>
    /// 退室
    /// </summary>
    [HttpPost("exit")]
    public async Task<ActionResult<SendChatResponse>> Exit()
    {
        var userName = User.Identity?.Name;
        var userId = User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")?.Value;

        // ルームから削除（Roomクラスのメソッドを使用）
        if (!string.IsNullOrEmpty(userId))
        {
            room.LeaveRoom(userId);
        }

        // 退室メッセージを保存
        var message = $"[ほのか] : {userName}さん いってらっしゃい";
        var chat = new Chat
        {
            Name = userName ?? string.Empty,
            Message = message,
            UserId = userId ?? string.Empty
        };
        context.Chats.Add(chat);
        await context.SaveChangesAsync(HttpContext.RequestAborted);
        await outputCacheStore.EvictByTagAsync("chats", HttpContext.RequestAborted);

        return Ok(new SendChatResponse 
        { 
            Success = true, 
            Chat = new ChatDto
            {
                Time = chat.Time,
                Name = chat.Name,
                Message = chat.Message,
                UserId = chat.UserId
            }
        });
    }

    /// <summary>
    /// AI投稿のみMarkdownをHTMLへ変換し、安全なタグと属性に限定します。
    /// </summary>
    /// <param name="messages">変換対象のチャット一覧</param>
    private void RenderAiMessages(IEnumerable<ChatDto> messages)
    {
        foreach (var message in messages.Where(IsAiMessage))
        {
            var pipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .UseEmphasisExtras()
                .UseBootstrap()
                .UseAutoLinks()
                .Build();
            var source = Regex.Replace(
                message.Message,
                @"<p\b[^>]*>(?<content>.*?)</p>",
                match => Markdown.ToHtml(match.Groups["content"].Value, pipeline),
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            source = Regex.Replace(
                source,
                @"\*\*(?<text>.+?)\*\*",
                "<strong>${text}</strong>",
                RegexOptions.Singleline);
            source = Regex.Replace(
                source,
                @"__(?<text>.+?)__",
                "<strong>${text}</strong>",
                RegexOptions.Singleline);
            message.HtmlMessage = htmlSanitizer.Sanitize(Markdown.ToHtml(source, pipeline));
        }
    }

    /// <summary>
    /// サーバーが付与したAIユーザーIDを持つ投稿か判定します。
    /// </summary>
    /// <param name="message">判定対象のチャット</param>
    /// <returns>AI投稿の場合はtrue</returns>
    private static bool IsAiMessage(ChatDto message) =>
        message.UserId.StartsWith("AI_", StringComparison.Ordinal);
}
