using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanInvitationsAndRsvp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlanInvitations",
                schema: "plans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TokenHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    ResponseName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ExtrasRequested = table.Column<int>(type: "int", nullable: false),
                    ExtrasApproved = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RespondedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanInvitations", x => x.Id);
                    table.CheckConstraint("CK_PlanInvitations_Extras", "[ExtrasRequested] >= 0 AND [ExtrasApproved] >= 0 AND [ExtrasApproved] <= [ExtrasRequested]");
                    table.ForeignKey(
                        name: "FK_PlanInvitations_Plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "plans",
                        principalTable: "Plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanRsvpSettings",
                schema: "plans",
                columns: table => new
                {
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AllowExtras = table.Column<bool>(type: "bit", nullable: false),
                    MaxExtras = table.Column<int>(type: "int", nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: true),
                    RequireApproval = table.Column<bool>(type: "bit", nullable: false),
                    DeadlineUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DeadlineLocal = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanRsvpSettings", x => x.PlanId);
                    table.CheckConstraint("CK_PlanRsvpSettings_Limits", "[MaxExtras] BETWEEN 0 AND 5 AND ([Capacity] IS NULL OR [Capacity] >= 1)");
                    table.ForeignKey(
                        name: "FK_PlanRsvpSettings_Plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "plans",
                        principalTable: "Plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlanInvitations_PlanId",
                schema: "plans",
                table: "PlanInvitations",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanInvitations_TokenHash",
                schema: "plans",
                table: "PlanInvitations",
                column: "TokenHash",
                unique: true,
                filter: "[TokenHash] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlanInvitations",
                schema: "plans");

            migrationBuilder.DropTable(
                name: "PlanRsvpSettings",
                schema: "plans");
        }
    }
}
