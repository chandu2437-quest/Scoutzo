using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Availability.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class InitialAvailability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "availability");

            migrationBuilder.CreateTable(
                name: "Checks",
                schema: "availability",
                columns: table => new
                {
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CheckedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Checks", x => new { x.ItemId, x.Source });
                });

            migrationBuilder.CreateTable(
                name: "Offers",
                schema: "availability",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Country = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    ProviderId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProviderName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    LogoPath = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    AccessType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Link = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    DisplayPriority = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SeenAtFirstCheck = table.Column<bool>(type: "bit", nullable: false),
                    FirstObservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastVerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RemovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Offers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Offers_Country_FirstObservedAt",
                schema: "availability",
                table: "Offers",
                columns: new[] { "Country", "FirstObservedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Offers_ItemId_Country_ProviderId_AccessType_Source",
                schema: "availability",
                table: "Offers",
                columns: new[] { "ItemId", "Country", "ProviderId", "AccessType", "Source" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Checks",
                schema: "availability");

            migrationBuilder.DropTable(
                name: "Offers",
                schema: "availability");
        }
    }
}
