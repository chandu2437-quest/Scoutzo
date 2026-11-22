using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanItemPlaceKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PlaceKind",
                schema: "plans",
                table: "PlanItems",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PlaceKind",
                schema: "plans",
                table: "PlanItems");
        }
    }
}
