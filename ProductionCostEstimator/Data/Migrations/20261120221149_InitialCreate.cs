using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ProductionCostEstimator.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RateCards",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    BreakRatePerHour = table.Column<decimal>(type: "TEXT", nullable: false),
                    LoadingRepresentativeFee = table.Column<decimal>(type: "TEXT", nullable: false),
                    GripDeliveryFee = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RateCards", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoleRates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RateCardId = table.Column<int>(type: "INTEGER", nullable: false),
                    RoleId = table.Column<int>(type: "INTEGER", nullable: false),
                    BaseShift = table.Column<decimal>(type: "TEXT", nullable: false),
                    Overtime1 = table.Column<decimal>(type: "TEXT", nullable: false),
                    Overtime2 = table.Column<decimal>(type: "TEXT", nullable: false),
                    Overtime3 = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleRates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoleRates_RateCards_RateCardId",
                        column: x => x.RateCardId,
                        principalTable: "RateCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RoleRates_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "RateCards",
                columns: new[] { "Id", "BreakRatePerHour", "EffectiveFrom", "GripDeliveryFee", "LoadingRepresentativeFee", "Name" },
                values: new object[] { 1, 5000m, new DateOnly(2026, 5, 1), 32000m, 16800m, "Профсоюз осветителей, ставки с 01.05.2026" });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "Code", "Name", "SortOrder" },
                values: new object[,]
                {
                    { 1, "Gaffer", "Gaffer", 1 },
                    { 2, "KeyGrip", "Key Grip", 2 },
                    { 3, "BestBoy", "Best Boy", 3 },
                    { 4, "Programmer", "Programmer", 4 },
                    { 5, "Grip", "Grip", 5 },
                    { 6, "LightingTechnician", "Осветитель", 6 }
                });

            migrationBuilder.InsertData(
                table: "RoleRates",
                columns: new[] { "Id", "BaseShift", "Overtime1", "Overtime2", "Overtime3", "RateCardId", "RoleId" },
                values: new object[,]
                {
                    { 1, 24000m, 4800m, 9600m, 19200m, 1, 1 },
                    { 2, 16800m, 3800m, 7600m, 15200m, 1, 2 },
                    { 3, 16800m, 3800m, 7600m, 15200m, 1, 3 },
                    { 4, 18600m, 3800m, 7600m, 15200m, 1, 4 },
                    { 5, 14400m, 3200m, 6400m, 12800m, 1, 5 },
                    { 6, 14400m, 3200m, 6400m, 12800m, 1, 6 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_RateCards_EffectiveFrom",
                table: "RateCards",
                column: "EffectiveFrom",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleRates_RateCardId_RoleId",
                table: "RoleRates",
                columns: new[] { "RateCardId", "RoleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleRates_RoleId",
                table: "RoleRates",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Code",
                table: "Roles",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoleRates");

            migrationBuilder.DropTable(
                name: "RateCards");

            migrationBuilder.DropTable(
                name: "Roles");
        }
    }
}
