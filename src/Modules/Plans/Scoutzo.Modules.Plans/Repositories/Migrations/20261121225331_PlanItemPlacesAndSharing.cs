using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanItemPlacesAndSharing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ShareToken",
                schema: "plans",
                table: "Plans",
                type: "varchar(22)",
                unicode: false,
                maxLength: 22,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlaceId",
                schema: "plans",
                table: "PlanItems",
                type: "varchar(300)",
                unicode: false,
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlaceName",
                schema: "plans",
                table: "PlanItems",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plans_ShareToken",
                schema: "plans",
                table: "Plans",
                column: "ShareToken",
                unique: true,
                filter: "[ShareToken] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Plans_ShareToken",
                schema: "plans",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "ShareToken",
                schema: "plans",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "PlaceId",
                schema: "plans",
                table: "PlanItems");

            migrationBuilder.DropColumn(
                name: "PlaceName",
                schema: "plans",
                table: "PlanItems");
        }
    }
}
