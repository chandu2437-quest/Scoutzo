using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlanReminders",
                schema: "plans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeadMinutes = table.Column<int>(type: "int", nullable: false),
                    Channel = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SentForStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AttemptStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    GaveUpForStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanReminders", x => x.Id);
                    table.CheckConstraint("CK_PlanReminders_Attempts", "[Attempts] >= 0");
                    table.CheckConstraint("CK_PlanReminders_Channel", "[Channel] = 'email'");
                    table.CheckConstraint("CK_PlanReminders_Lead", "[LeadMinutes] IN (120, 1440)");
                    table.ForeignKey(
                        name: "FK_PlanReminders_Plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "plans",
                        principalTable: "Plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Plans_Status_StartDate",
                schema: "plans",
                table: "Plans",
                columns: new[] { "Status", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_PlanReminders_PlanId_LeadMinutes_Channel",
                schema: "plans",
                table: "PlanReminders",
                columns: new[] { "PlanId", "LeadMinutes", "Channel" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlanReminders",
                schema: "plans");

            migrationBuilder.DropIndex(
                name: "IX_Plans_Status_StartDate",
                schema: "plans",
                table: "Plans");
        }
    }
}
