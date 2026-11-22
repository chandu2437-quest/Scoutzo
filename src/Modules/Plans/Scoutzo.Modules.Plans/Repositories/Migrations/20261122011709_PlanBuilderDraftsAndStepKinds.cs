using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanBuilderDraftsAndStepKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClientDraftId",
                schema: "plans",
                table: "Plans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StepKind",
                schema: "plans",
                table: "PlanItems",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plans_OwnerId_ClientDraftId",
                schema: "plans",
                table: "Plans",
                columns: new[] { "OwnerId", "ClientDraftId" },
                unique: true,
                filter: "[ClientDraftId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Plans_OwnerId_ClientDraftId",
                schema: "plans",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "ClientDraftId",
                schema: "plans",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "StepKind",
                schema: "plans",
                table: "PlanItems");
        }
    }
}
