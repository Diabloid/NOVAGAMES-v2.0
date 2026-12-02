using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaGames.API.Migrations
{
    /// <inheritdoc />
    public partial class AddSubscriptionsPoolAndLibraryFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "UserSubscriptions",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastPaymentStatus",
                table: "UserSubscriptions",
                type: "varchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "UserSubscriptions",
                type: "varchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "AcquiredViaSubscription",
                table: "UserLibraries",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SourceSubscriptionId",
                table: "UserLibraries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IncludesAllDigitalGames",
                table: "Products",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SubscriptionCatalogGames",
                columns: table => new
                {
                    SubscriptionProductId = table.Column<int>(type: "int", nullable: false),
                    IncludedGameId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionCatalogGames", x => new { x.SubscriptionProductId, x.IncludedGameId });
                    table.ForeignKey(
                        name: "FK_SubscriptionCatalogGames_Products_IncludedGameId",
                        column: x => x.IncludedGameId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SubscriptionCatalogGames_Products_SubscriptionProductId",
                        column: x => x.SubscriptionProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCatalogGames_IncludedGameId",
                table: "SubscriptionCatalogGames",
                column: "IncludedGameId");

            // Backfill існуючих підписок у TPH-таблиці Products, щоб не було NULL у non-nullable bool
            migrationBuilder.Sql(
                "UPDATE `Products` SET `IncludesAllDigitalGames` = 1 WHERE `ProductType` = 'Subscription' AND `IncludesAllDigitalGames` IS NULL;");

            // Backfill для вже існуючих записів UserSubscriptions
            migrationBuilder.Sql(
                "UPDATE `UserSubscriptions` SET `PaymentMethod` = 'Wallet' WHERE `PaymentMethod` = '' OR `PaymentMethod` IS NULL;");
            migrationBuilder.Sql(
                "UPDATE `UserSubscriptions` SET `LastPaymentStatus` = 'Оплачено' WHERE `LastPaymentStatus` = '' OR `LastPaymentStatus` IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubscriptionCatalogGames");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "LastPaymentStatus",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "AcquiredViaSubscription",
                table: "UserLibraries");

            migrationBuilder.DropColumn(
                name: "SourceSubscriptionId",
                table: "UserLibraries");

            migrationBuilder.DropColumn(
                name: "IncludesAllDigitalGames",
                table: "Products");
        }
    }
}
