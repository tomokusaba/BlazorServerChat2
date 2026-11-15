namespace BlazorServerChat2.Shared.Models;

/// <summary>
/// 居酒屋メニューDTO
/// </summary>
public sealed class IzakayaMenuDto
{
    /// <summary>メニューID</summary>
    public int MenuId { get; set; }
    /// <summary>メニュー名</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>メニュー区分</summary>
    public string Category { get; set; } = string.Empty;
    /// <summary>説明</summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>価格</summary>
    public int Price { get; set; }
    /// <summary>提供までの秒数</summary>
    public int WaitSeconds { get; set; }
    /// <summary>アルコール飲料かどうか</summary>
    public bool IsAlcohol { get; set; }
    /// <summary>アルコール度数</summary>
    public double AlcoholPercent { get; set; }
}

/// <summary>
/// 注文作成要求
/// </summary>
public sealed class CreateIzakayaOrderRequest
{
    /// <summary>注文するメニューID</summary>
    public int MenuId { get; set; }
    /// <summary>アルコール演出の確認フラグ</summary>
    public bool AlcoholConfirmed { get; set; }
    /// <summary>再送時も同一注文として扱うキー</summary>
    public string IdempotencyKey { get; set; } = string.Empty;
}

/// <summary>
/// 注文DTO
/// </summary>
public sealed class IzakayaOrderDto
{
    /// <summary>注文ID</summary>
    public Guid OrderId { get; set; }
    /// <summary>メニュー名</summary>
    public string MenuName { get; set; } = string.Empty;
    /// <summary>注文状態</summary>
    public string Status { get; set; } = string.Empty;
    /// <summary>注文日時</summary>
    public DateTime OrderedAt { get; set; }
    /// <summary>提供予定日時</summary>
    public DateTime ReadyAt { get; set; }
    /// <summary>提供日時</summary>
    public DateTime? ServedAt { get; set; }
    /// <summary>価格</summary>
    public int Price { get; set; }
    /// <summary>アルコール飲料かどうか</summary>
    public bool IsAlcohol { get; set; }
}

/// <summary>
/// 注文作成結果
/// </summary>
public sealed class CreateIzakayaOrderResponse
{
    /// <summary>注文結果</summary>
    public bool Success { get; set; }
    /// <summary>エラーメッセージ</summary>
    public string? ErrorMessage { get; set; }
    /// <summary>作成された注文</summary>
    public IzakayaOrderDto? Order { get; set; }
    /// <summary>注文後の残高</summary>
    public int RemainingBalance { get; set; }
}

/// <summary>
/// 酩酊状態DTO
/// </summary>
public sealed class IntoxicationDto
{
    /// <summary>現在の酩酊ポイント</summary>
    public double AlcoholLoad { get; set; }
    /// <summary>現在の閾値</summary>
    public double SlurThreshold { get; set; }
    /// <summary>ろれつ変化中かどうか</summary>
    public bool IsSlurring { get; set; }
    /// <summary>酩酊度（0～100）</summary>
    public int LevelPercent { get; set; }
    /// <summary>状態の説明</summary>
    public string Description { get; set; } = string.Empty;
}
