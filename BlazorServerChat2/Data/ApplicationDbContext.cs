using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace BlazorServerChat2.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Chat>();
            modelBuilder.Entity<IconMaster>();
            modelBuilder.Entity<UserChatSetting>();
            modelBuilder.Entity<NetaMastar>();
            modelBuilder.Entity<MenuMaster>();
            modelBuilder.Entity<Osaifu>();
            modelBuilder.Entity<IzakayaOrder>(entity =>
            {
                entity.Property(order => order.UserId).HasMaxLength(450);
                entity.Property(order => order.UserName).HasMaxLength(256);
                entity.Property(order => order.MenuName).HasMaxLength(200);
                entity.Property(order => order.IdempotencyKey).HasMaxLength(128);
                entity.HasIndex(order => new { order.Status, order.ReadyAt });
                entity.HasIndex(order => new { order.UserId, order.OrderedAt });
                entity.HasIndex(order => new { order.UserId, order.IdempotencyKey }).IsUnique()
                    .HasFilter("[IdempotencyKey] <> ''");
            });
            modelBuilder.Entity<UserIntoxication>();
        }

        public DbSet<Chat> Chats { get; set; }
        public DbSet<IconMaster> IconMaster { get; set; }
        public DbSet<UserChatSetting> UserChatSetting { get; set; }
        public DbSet<NetaMastar> NetaMastar { get; set; }
        public DbSet<MenuMaster> MenuMaster { get; set; }
        public DbSet<Osaifu> Osaifus { get; set; }
        /// <summary>
        /// 居酒屋の注文一覧
        /// </summary>
        public DbSet<IzakayaOrder> IzakayaOrders { get; set; }
        /// <summary>
        /// ユーザーごとの酩酊状態
        /// </summary>
        public DbSet<UserIntoxication> UserIntoxications { get; set; }
    }

    /// <summary>
    /// チャットの履歴
    /// </summary>
    public class Chat
    {
        /// <summary>
        /// 発言日時
        /// </summary>
        [Key]
        public DateTime Time { get; set; } = DateTime.Now;
        /// <summary>
        /// 発言者
        /// </summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>
        /// 発言内容
        /// </summary>
        public string Message { get; set; } = string.Empty;
        /// <summary>
        /// 発言者ID
        /// </summary>
        public string UserId { get; set; } = string.Empty;
        

    }

    /// <summary>
    /// アイコンのデータ
    /// </summary>
    public class IconMaster
    {
        /// <summary>
        /// アイコン登録連番
        /// </summary>
        [Key]
        public int IconNumber { get; set; }
        /// <summary>
        /// アイコンデータ
        /// </summary>
        public byte[]? Icon { get; set; }
        /// <summary>
        /// アイコンファイル名
        /// </summary>
        public string IconName { get; set; } = string.Empty;
    }

    /// <summary>
    /// ユーザごとのアイコン・チャット表示色の設定
    /// </summary>
    public class UserChatSetting
    {
        /// <summary>
        /// ユーザID
        /// </summary>
        [Key]
        public string? Id { get; set; }
        /// <summary>
        /// アイコン登録連番
        /// </summary>
        public int IconNumber { get; set; }
        /// <summary>
        /// チャット表示色 rgb(x,y,z) 形式
        /// </summary>
        public string BackGroundColor { get; set; } = string.Empty;
    }

    /// <summary>
    /// ネタ帳
    /// </summary>
    public class NetaMastar
    {
        /// <summary>
        /// ネタ登録連番
        /// </summary>
        [Key]
        public int NetaId { get; set;}
        /// <summary>
        /// ネタ本体
        /// </summary>
        public string? Neta { get; set; }
        /// <summary>
        /// ネタ登録日時
        /// </summary>
        public DateTime CreateDate { get; set; } = DateTime.Now;
    }

    public class MenuMaster
    {
        /// <summary>
        /// メニューID
        /// </summary>
        [Key]
        public int MenuId { get; set; }
        /// <summary>
        /// メニュー名
        /// </summary>
        public string? MenuName { get; set; }

        /// <summary>
        /// 価格
        /// </summary>
        public int Price { get; set; }
        /// <summary>
        /// 提供までの待ち時間（秒）
        /// </summary>
        public int WaitTime { get; set; }
        /// <summary>
        /// メニュー区分
        /// </summary>
        public string Category { get; set; } = "フード";
        /// <summary>
        /// メニュー説明
        /// </summary>
        public string Description { get; set; } = string.Empty;
        /// <summary>
        /// アルコール飲料かどうか
        /// </summary>
        public bool IsAlcohol { get; set; }
        /// <summary>
        /// アルコール度数
        /// </summary>
        public double AlcoholPercent { get; set; }
        /// <summary>
        /// 1杯で増加する酩酊ポイント
        /// </summary>
        public double IntoxicationPoints { get; set; }
        /// <summary>
        /// ろれつが変化する累積酩酊ポイント
        /// </summary>
        public double SlurThreshold { get; set; } = 100;
    }

    /// <summary>
    /// 居酒屋への注文
    /// </summary>
    public class IzakayaOrder
    {
        /// <summary>
        /// 注文ID
        /// </summary>
        [Key]
        public Guid OrderId { get; set; }
        /// <summary>
        /// クライアント再送を同一注文として扱うキー
        /// </summary>
        public string IdempotencyKey { get; set; } = string.Empty;
        /// <summary>
        /// 注文ユーザーID
        /// </summary>
        public string UserId { get; set; } = string.Empty;
        /// <summary>
        /// 注文ユーザー名
        /// </summary>
        public string UserName { get; set; } = string.Empty;
        /// <summary>
        /// メニューID
        /// </summary>
        public int MenuId { get; set; }
        /// <summary>
        /// 注文時のメニュー名
        /// </summary>
        public string MenuName { get; set; } = string.Empty;
        /// <summary>
        /// 注文時の価格
        /// </summary>
        public int Price { get; set; }
        /// <summary>
        /// アルコール飲料かどうか
        /// </summary>
        public bool IsAlcohol { get; set; }
        /// <summary>
        /// 酩酊ポイント
        /// </summary>
        public double IntoxicationPoints { get; set; }
        /// <summary>
        /// ろれつ変化の閾値
        /// </summary>
        public double SlurThreshold { get; set; }
        /// <summary>
        /// 注文日時
        /// </summary>
        public DateTime OrderedAt { get; set; }
        /// <summary>
        /// 提供予定日時
        /// </summary>
        public DateTime ReadyAt { get; set; }
        /// <summary>
        /// 提供日時
        /// </summary>
        public DateTime? ServedAt { get; set; }
        /// <summary>
        /// 注文状態
        /// </summary>
        public IzakayaOrderStatus Status { get; set; } = IzakayaOrderStatus.Preparing;
    }

    /// <summary>
    /// 居酒屋注文の状態
    /// </summary>
    public enum IzakayaOrderStatus
    {
        /// <summary>
        /// 調理中
        /// </summary>
        Preparing,
        /// <summary>
        /// 提供済み
        /// </summary>
        Served
    }

    /// <summary>
    /// ユーザーごとの酩酊状態
    /// </summary>
    public class UserIntoxication
    {
        /// <summary>
        /// ユーザーID
        /// </summary>
        [Key]
        public string UserId { get; set; } = string.Empty;
        /// <summary>
        /// 現在の酩酊ポイント
        /// </summary>
        public double AlcoholLoad { get; set; }
        /// <summary>
        /// 現在適用されるろれつ変化の閾値
        /// </summary>
        public double SlurThreshold { get; set; } = 100;
        /// <summary>
        /// 最後に状態を更新した時刻
        /// </summary>
        public DateTime LastUpdatedAt { get; set; }
        /// <summary>
        /// 同時更新を検出する楽観的同時実行トークン
        /// </summary>
        [Timestamp]
        public byte[] RowVersion { get; set; } = [];
    }

    public class Osaifu
    {
        [Key]
        public string? Name { get; set; }
        public int Kingaku { get; set; }
    }
}