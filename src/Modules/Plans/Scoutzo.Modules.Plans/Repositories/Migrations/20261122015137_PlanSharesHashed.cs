using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Plans.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class PlanSharesHashed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ShareToken",
                schema: "plans",
                table: "Plans",
                type: "varchar(43)",
                unicode: false,
                maxLength: 43,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(22)",
                oldUnicode: false,
                oldMaxLength: 22,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "PlanShares",
                schema: "plans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ShowCosts = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanShares", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanShares_Plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "plans",
                        principalTable: "Plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlanShares_PlanId",
                schema: "plans",
                table: "PlanShares",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanShares_TokenHash",
                schema: "plans",
                table: "PlanShares",
                column: "TokenHash",
                unique: true);

            // Existing links keep working: move each plain-text token into PlanShares as its SHA-256 hash (of the ASCII
            // text, the same as the app computes), with no expiry, then clear the plain-text copies.
            migrationBuilder.Sql("""
                INSERT INTO [plans].[PlanShares] ([Id], [PlanId], [TokenHash], [CreatedAt], [ExpiresAt], [RevokedAt], [ShowCosts])
                SELECT NEWID(), [Id], HASHBYTES('SHA2_256', CAST([ShareToken] AS varchar(64))), [UpdatedAt], NULL, NULL, 0
                FROM [plans].[Plans]
                WHERE [ShareToken] IS NOT NULL;
                UPDATE [plans].[Plans] SET [ShareToken] = NULL WHERE [ShareToken] IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlanShares",
                schema: "plans");

            migrationBuilder.AlterColumn<string>(
                name: "ShareToken",
                schema: "plans",
                table: "Plans",
                type: "varchar(22)",
                unicode: false,
                maxLength: 22,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(43)",
                oldUnicode: false,
                oldMaxLength: 43,
                oldNullable: true);
        }
    }
}
