using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Users.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Preferences",
                schema: "users",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Interests = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Cuisines = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MovieGenres = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MovieLanguages = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Preferences", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_Preferences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "users",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Preferences",
                schema: "users");
        }
    }
}
