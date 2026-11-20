using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BingeRadar.Modules.Releases.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialReleases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "releases");

            migrationBuilder.CreateTable(
                name: "ReleaseEvents",
                schema: "releases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Country = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ReleaseDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    LastVerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseEvents_Country_Channel_ReleaseDate",
                schema: "releases",
                table: "ReleaseEvents",
                columns: new[] { "Country", "Channel", "ReleaseDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseEvents_ItemId_Source",
                schema: "releases",
                table: "ReleaseEvents",
                columns: new[] { "ItemId", "Source" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReleaseEvents",
                schema: "releases");
        }
    }
}
