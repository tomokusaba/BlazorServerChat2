using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorServerChat2.Data.Migrations;

/// <summary>
/// 居酒屋注文と酩酊状態を追加するマイグレーション
/// </summary>
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261116050000_AddIzakayaOrders")]
public sealed partial class AddIzakayaOrders : Migration
{
    /// <summary>
    /// 居酒屋用の列とテーブルを作成します。
    /// </summary>
    /// <param name="migrationBuilder">移行ビルダー</param>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "AlcoholPercent",
            table: "MenuMaster",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<string>(
            name: "Category",
            table: "MenuMaster",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "フード");

        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "MenuMaster",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<double>(
            name: "IntoxicationPoints",
            table: "MenuMaster",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<bool>(
            name: "IsAlcohol",
            table: "MenuMaster",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<double>(
            name: "SlurThreshold",
            table: "MenuMaster",
            type: "float",
            nullable: false,
            defaultValue: 100.0);

        migrationBuilder.CreateTable(
            name: "IzakayaOrders",
            columns: table => new
            {
                OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IdempotencyKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                MenuId = table.Column<int>(type: "int", nullable: false),
                MenuName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Price = table.Column<int>(type: "int", nullable: false),
                IsAlcohol = table.Column<bool>(type: "bit", nullable: false),
                IntoxicationPoints = table.Column<double>(type: "float", nullable: false),
                SlurThreshold = table.Column<double>(type: "float", nullable: false),
                OrderedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                ReadyAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                ServedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IzakayaOrders", x => x.OrderId);
            });

        migrationBuilder.CreateTable(
            name: "UserIntoxications",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                AlcoholLoad = table.Column<double>(type: "float", nullable: false),
                SlurThreshold = table.Column<double>(type: "float", nullable: false),
                LastUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserIntoxications", x => x.UserId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IzakayaOrders_Status_ReadyAt",
            table: "IzakayaOrders",
            columns: new[] { "Status", "ReadyAt" });

        migrationBuilder.CreateIndex(
            name: "IX_IzakayaOrders_UserId_OrderedAt",
            table: "IzakayaOrders",
            columns: new[] { "UserId", "OrderedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_IzakayaOrders_UserId_IdempotencyKey",
            table: "IzakayaOrders",
            columns: new[] { "UserId", "IdempotencyKey" },
            unique: true,
            filter: "[IdempotencyKey] <> ''");

        migrationBuilder.Sql("""
            IF NOT EXISTS (SELECT 1 FROM MenuMaster WHERE MenuName = N'枝豆')
                INSERT INTO MenuMaster (MenuName, Price, WaitTime, AlcoholPercent, Category, Description, IntoxicationPoints, IsAlcohol, SlurThreshold)
                VALUES (N'枝豆', 300, 5, 0, N'おつまみ', N'塩ゆでした定番のおつまみ', 0, 0, 100);
            IF NOT EXISTS (SELECT 1 FROM MenuMaster WHERE MenuName = N'鶏の唐揚げ')
                INSERT INTO MenuMaster (MenuName, Price, WaitTime, AlcoholPercent, Category, Description, IntoxicationPoints, IsAlcohol, SlurThreshold)
                VALUES (N'鶏の唐揚げ', 600, 15, 0, N'おつまみ', N'外はカリッと、中はジューシー', 0, 0, 100);
            IF NOT EXISTS (SELECT 1 FROM MenuMaster WHERE MenuName = N'焼きおにぎり')
                INSERT INTO MenuMaster (MenuName, Price, WaitTime, AlcoholPercent, Category, Description, IntoxicationPoints, IsAlcohol, SlurThreshold)
                VALUES (N'焼きおにぎり', 400, 12, 0, N'ごはん', N'醤油の香ばしい大きなおにぎり', 0, 0, 100);
            IF NOT EXISTS (SELECT 1 FROM MenuMaster WHERE MenuName = N'生ビール')
                INSERT INTO MenuMaster (MenuName, Price, WaitTime, AlcoholPercent, Category, Description, IntoxicationPoints, IsAlcohol, SlurThreshold)
                VALUES (N'生ビール', 500, 4, 5, N'ドリンク', N'よく冷えた中ジョッキ', 8, 1, 30);
            IF NOT EXISTS (SELECT 1 FROM MenuMaster WHERE MenuName = N'ハイボール')
                INSERT INTO MenuMaster (MenuName, Price, WaitTime, AlcoholPercent, Category, Description, IntoxicationPoints, IsAlcohol, SlurThreshold)
                VALUES (N'ハイボール', 600, 3, 7, N'ドリンク', N'強炭酸ですっきり爽快', 12, 1, 24);
            IF NOT EXISTS (SELECT 1 FROM MenuMaster WHERE MenuName = N'赤ワイン')
                INSERT INTO MenuMaster (MenuName, Price, WaitTime, AlcoholPercent, Category, Description, IntoxicationPoints, IsAlcohol, SlurThreshold)
                VALUES (N'赤ワイン', 700, 4, 12, N'ドリンク', N'果実味のある赤ワインのグラス', 18, 1, 18);
            IF NOT EXISTS (SELECT 1 FROM MenuMaster WHERE MenuName = N'ウイスキー')
                INSERT INTO MenuMaster (MenuName, Price, WaitTime, AlcoholPercent, Category, Description, IntoxicationPoints, IsAlcohol, SlurThreshold)
                VALUES (N'ウイスキー', 800, 2, 40, N'ドリンク', N'ロックでゆっくり楽しむ一杯', 30, 1, 12);
            """);
    }

    /// <summary>
    /// 居酒屋用の列とテーブルを削除します。
    /// </summary>
    /// <param name="migrationBuilder">移行ビルダー</param>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "IzakayaOrders");
        migrationBuilder.DropTable(name: "UserIntoxications");
        migrationBuilder.DropColumn(name: "AlcoholPercent", table: "MenuMaster");
        migrationBuilder.DropColumn(name: "Category", table: "MenuMaster");
        migrationBuilder.DropColumn(name: "Description", table: "MenuMaster");
        migrationBuilder.DropColumn(name: "IntoxicationPoints", table: "MenuMaster");
        migrationBuilder.DropColumn(name: "IsAlcohol", table: "MenuMaster");
        migrationBuilder.DropColumn(name: "SlurThreshold", table: "MenuMaster");
    }
}
