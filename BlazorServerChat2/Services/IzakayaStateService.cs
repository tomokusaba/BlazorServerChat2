using BlazorServerChat2.Data;
using BlazorServerChat2.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorServerChat2.Services;

/// <summary>
/// ユーザーごとの酩酊状態と発話変換を管理するサービス
/// </summary>
public sealed class IzakayaStateService(
    ApplicationDbContext context,
    TimeProvider timeProvider)
{
    /// <summary>
    /// 1分あたりに減衰する酩酊ポイント
    /// </summary>
    private const double DecayPerMinute = 0.6;

    /// <summary>
    /// 現在の酩酊状態を取得します。
    /// </summary>
    /// <param name="userId">ユーザーID</param>
    /// <param name="saveChanges">減衰後の状態を保存するかどうか</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>酩酊状態</returns>
    public async Task<IntoxicationDto> GetStateAsync(
        string userId,
        bool saveChanges = true,
        CancellationToken cancellationToken = default)
    {
        var state = await context.UserIntoxications.FindAsync([userId], cancellationToken);
        if (state == null)
        {
            return CreateDto(0, 100);
        }

        ApplyDecay(state);
        if (saveChanges)
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    await context.SaveChangesAsync(cancellationToken);
                    break;
                }
                catch (DbUpdateConcurrencyException) when (attempt < 2)
                {
                    await context.Entry(state).ReloadAsync(cancellationToken);
                    ApplyDecay(state);
                }
            }
        }
        return CreateDto(state.AlcoholLoad, state.SlurThreshold);
    }

    /// <summary>
    /// 注文提供時に酩酊状態を加算します。
    /// </summary>
    /// <param name="order">提供された注文</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>更新後の酩酊状態</returns>
    public async Task<IntoxicationDto> ApplyServedOrderAsync(
        IzakayaOrder order,
        CancellationToken cancellationToken)
    {
        var state = await context.UserIntoxications.FindAsync([order.UserId], cancellationToken);
        if (state == null)
        {
            state = new UserIntoxication
            {
                UserId = order.UserId,
                LastUpdatedAt = timeProvider.GetUtcNow().UtcDateTime
            };
            context.UserIntoxications.Add(state);
        }

        ApplyDecay(state);
        state.AlcoholLoad += order.IntoxicationPoints;
        if (order.SlurThreshold > 0)
        {
            state.SlurThreshold = Math.Min(state.SlurThreshold, order.SlurThreshold);
        }
        state.LastUpdatedAt = timeProvider.GetUtcNow().UtcDateTime;
        return CreateDto(state.AlcoholLoad, state.SlurThreshold);
    }

    /// <summary>
    /// 酩酊状態に応じてユーザー発言を変換します。
    /// </summary>
    /// <param name="userId">ユーザーID</param>
    /// <param name="message">元の発言</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>変換後の発言</returns>
    public async Task<string> TransformMessageAsync(
        string userId,
        string message,
        CancellationToken cancellationToken)
    {
        var state = await GetStateAsync(userId, cancellationToken: cancellationToken);
        if (!state.IsSlurring)
        {
            return message;
        }

        var level = Math.Clamp((state.AlcoholLoad - state.SlurThreshold) / Math.Max(state.SlurThreshold, 1), 0, 2);
        var transformed = message
            .Replace("ありがとうございます", "ありがとぅございまふ", StringComparison.Ordinal)
            .Replace("ありがとう", "ありがとぉ", StringComparison.Ordinal)
            .Replace("こんばんは", "こんばんわぁ", StringComparison.Ordinal)
            .Replace("こんにちは", "こんにちわぁ", StringComparison.Ordinal)
            .Replace("です。", level > 0.65 ? "でふ…。" : "ですぅ。", StringComparison.Ordinal)
            .Replace("ます。", level > 0.65 ? "まふ…。" : "ますぅ。", StringComparison.Ordinal)
            .Replace("かな", "かにゃ", StringComparison.Ordinal);

        return level > 0.65 ? AddHiccups(transformed) : $"{transformed}…";
    }

    /// <summary>
    /// 経過時間に応じて酩酊ポイントを減衰させます。
    /// </summary>
    /// <param name="state">酩酊状態</param>
    private void ApplyDecay(UserIntoxication state)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var elapsedMinutes = Math.Max(0, (now - state.LastUpdatedAt).TotalMinutes);
        state.AlcoholLoad = Math.Max(0, state.AlcoholLoad - elapsedMinutes * DecayPerMinute);
        state.LastUpdatedAt = now;
        if (state.AlcoholLoad <= 0)
        {
            state.SlurThreshold = 100;
        }
    }

    /// <summary>
    /// DTOを作成します。
    /// </summary>
    /// <param name="load">酩酊ポイント</param>
    /// <param name="threshold">ろれつ変化の閾値</param>
    /// <returns>酩酊状態DTO</returns>
    private static IntoxicationDto CreateDto(double load, double threshold)
    {
        var isSlurring = load >= threshold;
        var level = threshold > 0
            ? (int)Math.Clamp(Math.Round(load / Math.Max(threshold * 1.8, 1) * 100), 0, 100)
            : 0;
        return new IntoxicationDto
        {
            AlcoholLoad = Math.Round(load, 1),
            SlurThreshold = threshold,
            IsSlurring = isSlurring,
            LevelPercent = level,
            Description = isSlurring ? "少しろれつが回っていない" : "しっかり会話できる"
        };
    }

    /// <summary>
    /// 意味を保ちながら小さなしゃっくり記号を挿入します。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string AddHiccups(string message)
    {
        var punctuationIndex = message.IndexOfAny(['。', '！', '？']);
        return punctuationIndex >= 0
            ? $"{message[..punctuationIndex]}…{message[(punctuationIndex + 1)..]}"
            : $"{message}…ふぅ";
    }
}
