using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanEventFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Area",
                schema: "plans",
                table: "Plans",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "EndTime",
                schema: "plans",
                table: "Plans",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuestsJson",
                schema: "plans",
                table: "Plans",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "StartTime",
                schema: "plans",
                table: "Plans",
                type: "time",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Area",
                schema: "plans",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "EndTime",
                schema: "plans",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "GuestsJson",
                schema: "plans",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "StartTime",
                schema: "plans",
                table: "Plans");
        }
    }
}
