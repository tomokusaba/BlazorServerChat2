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

        var level = Math.Clamp(
            (state.AlcoholLoad - state.SlurThreshold) / Math.Max(state.SlurThreshold, 1),
            0,
            2);
        var unlockedStyleCount = Math.Clamp(3 + (int)Math.Ceiling(level * 3.5), 3, 10);
        var styleIndex = StableHash(message, userId) % unlockedStyleCount;
        return ApplySlurStyle(message, styleIndex, level);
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
    /// 発言とユーザーIDから同じ演出番号を決定します。
    /// </summary>
    /// <param name="message">発言</param>
    /// <param name="userId">ユーザーID</param>
    /// <returns>0以上の安定したハッシュ値</returns>
    private static int StableHash(string message, string userId)
    {
        var hash = 17;
        foreach (var value in $"{userId}:{message}")
        {
            hash = unchecked(hash * 31 + value);
        }
        return hash & int.MaxValue;
    }

    /// <summary>
    /// 酩酊演出10種類のいずれかを適用します。
    /// </summary>
    /// <param name="message">元の発言</param>
    /// <param name="styleIndex">演出番号</param>
    /// <param name="level">閾値超過度</param>
    /// <returns>変換後の発言</returns>
    private static string ApplySlurStyle(string message, int styleIndex, double level)
    {
        var transformed = styleIndex switch
        {
            0 => SlowEnding(message),
            1 => StretchFirstVowel(message),
            2 => SoftenPoliteSpeech(message),
            3 => GentleQuestion(message),
            4 => WarmGreeting(message),
            5 => AddFriendlyPause(message),
            6 => SoftenSentenceEnding(message, level),
            7 => AddSelfCorrection(message),
            8 => BlushSpeech(message, level),
            _ => AddHiccups(message, level)
        };
        return transformed == message ? $"{message}…" : transformed;
    }

    /// <summary>
    /// 文末をゆっくり止めます。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string SlowEnding(string message) => $"{message.TrimEnd('。', '！', '？')}……";

    /// <summary>
    /// 最初の母音を少し伸ばします。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string StretchFirstVowel(string message)
    {
        foreach (var vowel in new[] { 'あ', 'い', 'う', 'え', 'お' })
        {
            var index = message.IndexOf(vowel);
            if (index >= 0)
            {
                return message.Insert(index + 1, "ぁー");
            }
        }
        return $"{message}…";
    }

    /// <summary>
    /// 丁寧語を少し口語化します。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string SoftenPoliteSpeech(string message) => message
        .Replace("ありがとうございます", "ありがとぅございまふ", StringComparison.Ordinal)
        .Replace("ありがとうございます。", "ありがとぉございまふ。", StringComparison.Ordinal)
        .Replace("ありがとう", "ありがとぉ", StringComparison.Ordinal)
        .Replace("です。", "ですぅ。", StringComparison.Ordinal)
        .Replace("ます。", "ますぅ。", StringComparison.Ordinal);

    /// <summary>
    /// 疑問や推量を柔らかくします。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string GentleQuestion(string message)
    {
        var transformed = message
        .Replace("かな？", "かにゃ？", StringComparison.Ordinal)
        .Replace("だろうか", "だろうかぁ", StringComparison.Ordinal)
        .Replace("でしょうか", "でしょぉか", StringComparison.Ordinal);
        return transformed == message ? $"{transformed.TrimEnd('。')}…かなぁ" : transformed;
    }

    /// <summary>
    /// 挨拶をほんのり崩します。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string WarmGreeting(string message)
    {
        var transformed = message
        .Replace("こんばんは", "こんばんわぁ", StringComparison.Ordinal)
        .Replace("こんにちは", "こんにちわぁ", StringComparison.Ordinal)
        .Replace("おはよう", "おはよぉ", StringComparison.Ordinal)
        .Replace("お疲れ様", "おつかれふぁま", StringComparison.Ordinal);
        return transformed == message ? $"やぁ、{transformed}" : transformed;
    }

    /// <summary>
    /// 文頭に短い間を入れます。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string AddFriendlyPause(string message)
    {
        if (message.Length <= 5)
        {
            return $"{message}…えっと";
        }
        return $"{message[..5]}…えっと、{message[5..]}";
    }

    /// <summary>
    /// 酩酊度に合わせて文末を変化させます。
    /// </summary>
    /// <param name="message">発言</param>
    /// <param name="level">閾値超過度</param>
    /// <returns>変換済み発言</returns>
    private static string SoftenSentenceEnding(string message, double level) => message
        .Replace("です。", level > 0.9 ? "でふ…。" : "ですぅ。", StringComparison.Ordinal)
        .Replace("ます。", level > 0.9 ? "まふ…。" : "ますぅ。", StringComparison.Ordinal)
        .Replace("ください。", "くだふぁい。", StringComparison.Ordinal);

    /// <summary>
    /// 語尾の前に短い言い直しを入れます。
    /// </summary>
    /// <param name="message">発言</param>
    /// <returns>変換済み発言</returns>
    private static string AddSelfCorrection(string message)
    {
        var punctuationIndex = message.IndexOfAny(['。', '！', '？']);
        return punctuationIndex >= 0
            ? $"{message[..punctuationIndex]}、いや、{message[..punctuationIndex]}{message[punctuationIndex..]}"
            : $"{message}、いや、{message}…";
    }

    /// <summary>
    /// 申し訳ない気持ちを表す短い語を加えます。
    /// </summary>
    /// <param name="message">発言</param>
    /// <param name="level">閾値超過度</param>
    /// <returns>変換済み発言</returns>
    private static string BlushSpeech(string message, double level) =>
        $"{message.TrimEnd()}…{(level > 0.8 ? "ふわぁ" : "えへ")}";

    /// <summary>
    /// 意味を保ちながら小さなしゃっくり記号を挿入します。
    /// </summary>
    /// <param name="message">発言</param>
    /// <param name="level">閾値超過度</param>
    /// <returns>変換済み発言</returns>
    private static string AddHiccups(string message, double level)
    {
        var punctuationIndex = message.IndexOfAny(['。', '！', '？']);
        var suffix = level > 0.9 ? "…ひっく、でもそれであってる" : "…ひっ";
        return punctuationIndex >= 0
            ? $"{message[..punctuationIndex]}{suffix}{message[punctuationIndex..]}"
            : $"{message}{suffix}";
    }
}
