using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanItemEstimates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CostBasis",
                schema: "plans",
                table: "PlanItems",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationMinutes",
                schema: "plans",
                table: "PlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Quantity",
                schema: "plans",
                table: "PlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanItems_CostBasis",
                schema: "plans",
                table: "PlanItems",
                sql: "[CostBasis] IS NULL OR [CostBasis] = 'perPerson'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanItems_Duration",
                schema: "plans",
                table: "PlanItems",
                sql: "[DurationMinutes] IS NULL OR ([DurationMinutes] >= 1 AND [DurationMinutes] <= 1440)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanItems_Quantity",
                schema: "plans",
                table: "PlanItems",
                sql: "[Quantity] IS NULL OR ([Quantity] >= 1 AND [Quantity] <= 100)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanItems_CostBasis",
                schema: "plans",
                table: "PlanItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanItems_Duration",
                schema: "plans",
                table: "PlanItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanItems_Quantity",
                schema: "plans",
                table: "PlanItems");

            migrationBuilder.DropColumn(
                name: "CostBasis",
                schema: "plans",
                table: "PlanItems");

            migrationBuilder.DropColumn(
                name: "DurationMinutes",
                schema: "plans",
                table: "PlanItems");

            migrationBuilder.DropColumn(
                name: "Quantity",
                schema: "plans",
                table: "PlanItems");
        }
    }
}
