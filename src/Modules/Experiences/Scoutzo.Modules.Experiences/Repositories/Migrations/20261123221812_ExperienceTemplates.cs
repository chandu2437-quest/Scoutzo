using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Scoutzo.Modules.Experiences.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class ExperienceTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExperienceTemplates",
                schema: "experiences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Setting = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IdeaSlug = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperienceTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExperienceTemplateOccasions",
                schema: "experiences",
                columns: table => new
                {
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccasionCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperienceTemplateOccasions", x => new { x.TemplateId, x.OccasionCode });
                    table.ForeignKey(
                        name: "FK_ExperienceTemplateOccasions_ExperienceTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalSchema: "experiences",
                        principalTable: "ExperienceTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExperienceTemplateRules",
                schema: "experiences",
                columns: table => new
                {
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ParametersJson = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Blocking = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperienceTemplateRules", x => new { x.TemplateId, x.RuleCode });
                    table.CheckConstraint("CK_ExperienceTemplateRules_Json", "ISJSON([ParametersJson]) = 1");
                    table.ForeignKey(
                        name: "FK_ExperienceTemplateRules_ExperienceTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalSchema: "experiences",
                        principalTable: "ExperienceTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExperienceTemplateSteps",
                schema: "experiences",
                columns: table => new
                {
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StepKey = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Capability = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    Required = table.Column<bool>(type: "bit", nullable: false),
                    FixedStart = table.Column<bool>(type: "bit", nullable: false),
                    MinMinutes = table.Column<int>(type: "int", nullable: false),
                    DefaultMinutes = table.Column<int>(type: "int", nullable: false),
                    MaxMinutes = table.Column<int>(type: "int", nullable: false),
                    PlaceSearch = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperienceTemplateSteps", x => new { x.TemplateId, x.StepKey });
                    table.CheckConstraint("CK_ExperienceTemplateSteps_Minutes", "[MinMinutes] > 0 AND [MinMinutes] <= [DefaultMinutes] AND [DefaultMinutes] <= [MaxMinutes]");
                    table.ForeignKey(
                        name: "FK_ExperienceTemplateSteps_ExperienceTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalSchema: "experiences",
                        principalTable: "ExperienceTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "experiences",
                table: "ExperienceTemplates",
                columns: new[] { "Id", "CreatedAt", "Description", "IdeaSlug", "Name", "Setting", "Slug", "Status", "Version" },
                values: new object[,]
                {
                    { new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), new DateTimeOffset(new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "An open dessert place, then a walk somewhere pleasant nearby.", "dessert-and-a-walk", "Dessert & a walk", "Out", "dessert-and-a-walk", "Active", 1 },
                    { new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), new DateTimeOffset(new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "A museum while it's open, with a café nearby after.", "museum-afternoon", "Museum afternoon", "Out", "museum-afternoon", "Active", 1 },
                    { new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), new DateTimeOffset(new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "A market while it's open, then brunch nearby.", "market-and-brunch", "Market & brunch", "Out", "market-and-brunch", "Active", 1 },
                    { new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), new DateTimeOffset(new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "A film that's streaming in your country, with snacks and the phones away.", "at-home-movie-night", "At-home movie night", "AtHome", "at-home-movie-night", "Active", 1 },
                    { new Guid("b900c4a6-cd1b-2956-1409-1f0e502f3ed8"), new DateTimeOffset(new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Something fun nearby while it's open, then food close by.", "activity-then-food", "Activity & food", "Out", "activity-then-food", "Active", 1 },
                    { new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), new DateTimeOffset(new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Dinner near a cinema, timed around a real screening, with dessert after if there's time.", "dinner-and-a-movie", "Dinner & a movie", "Out", "dinner-and-a-movie", "Active", 1 }
                });

            migrationBuilder.InsertData(
                schema: "experiences",
                table: "ExperienceTemplateOccasions",
                columns: new[] { "OccasionCode", "TemplateId", "Priority" },
                values: new object[,]
                {
                    { "date-night", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), 2 },
                    { "tonight", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), 3 },
                    { "date-night", new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), 3 },
                    { "weekend", new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), 2 },
                    { "weekend", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), 1 },
                    { "date-night", new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), 4 },
                    { "movie-night", new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), 2 },
                    { "stay-in", new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), 1 },
                    { "tonight", new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), 4 },
                    { "tonight", new Guid("b900c4a6-cd1b-2956-1409-1f0e502f3ed8"), 2 },
                    { "weekend", new Guid("b900c4a6-cd1b-2956-1409-1f0e502f3ed8"), 2 },
                    { "date-night", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), 1 },
                    { "movie-night", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), 1 },
                    { "tonight", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), 1 },
                    { "weekend", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), 3 }
                });

            migrationBuilder.InsertData(
                schema: "experiences",
                table: "ExperienceTemplateRules",
                columns: new[] { "RuleCode", "TemplateId", "Blocking", "ParametersJson" },
                values: new object[,]
                {
                    { "daylight", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), false, "{}" },
                    { "opening-hours", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), true, "{}" },
                    { "travel-buffer", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), true, "{\"minutes\":\"5\"}" },
                    { "opening-hours", new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), true, "{}" },
                    { "time-window", new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), true, "{\"start\":\"10:00\",\"end\":\"18:00\"}" },
                    { "travel-buffer", new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), true, "{\"minutes\":\"5\"}" },
                    { "opening-hours", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), true, "{}" },
                    { "time-window", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), true, "{\"start\":\"08:00\",\"end\":\"14:00\"}" },
                    { "travel-buffer", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), true, "{\"minutes\":\"10\"}" },
                    { "streaming-in-country", new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), true, "{}" },
                    { "opening-hours", new Guid("b900c4a6-cd1b-2956-1409-1f0e502f3ed8"), true, "{}" },
                    { "travel-buffer", new Guid("b900c4a6-cd1b-2956-1409-1f0e502f3ed8"), true, "{\"minutes\":\"10\"}" },
                    { "arrival-buffer", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), true, "{\"minutes\":\"15\"}" },
                    { "opening-hours", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), true, "{}" },
                    { "screening-required", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), true, "{}" },
                    { "travel-buffer", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), true, "{\"minutes\":\"10\"}" }
                });

            migrationBuilder.InsertData(
                schema: "experiences",
                table: "ExperienceTemplateSteps",
                columns: new[] { "StepKey", "TemplateId", "Capability", "DefaultMinutes", "FixedStart", "Kind", "Label", "MaxMinutes", "MinMinutes", "PlaceSearch", "Required", "SortOrder" },
                values: new object[,]
                {
                    { "dessert", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), "Places", 30, false, "Place", "Dessert", 45, 20, "dessert shop", true, 10 },
                    { "walk", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), "Places", 45, false, "Place", "Walk", 90, 30, "park", true, 20 },
                    { "cafe", new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), "Places", 30, false, "Place", "Café", 45, 20, "cafe", false, 20 },
                    { "museum", new Guid("3a030387-f1c8-eec1-b732-ef8a2c61e566"), "Places", 120, false, "Place", "Museum", 180, 90, "museum", true, 10 },
                    { "brunch", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), "Places", 60, false, "Place", "Brunch", 90, 45, "brunch restaurant", true, 20 },
                    { "market", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), "Places", 60, false, "Place", "Market", 120, 45, "farmers market", true, 10 },
                    { "movie", new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), "Streaming", 120, false, "Streaming", "Movie", 200, 80, null, true, 20 },
                    { "snacks", new Guid("b7e9f367-35eb-f08e-62ef-424379fa41f6"), null, 20, false, "AtHome", "Snacks", 45, 15, null, false, 10 },
                    { "activity", new Guid("b900c4a6-cd1b-2956-1409-1f0e502f3ed8"), "Places", 90, false, "Place", "Activity", 150, 60, "bowling alley", true, 10 },
                    { "food", new Guid("b900c4a6-cd1b-2956-1409-1f0e502f3ed8"), "Places", 60, false, "Place", "Food", 90, 45, "restaurant", true, 20 },
                    { "dessert", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), "Places", 30, false, "Place", "Dessert", 45, 20, "dessert shop", false, 30 },
                    { "dinner", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), "Places", 75, false, "Place", "Dinner", 120, 60, "restaurant", true, 10 },
                    { "movie", new Guid("f83c8bd4-dd98-9ece-ffb0-e09f23fba83c"), "Screenings", 150, true, "Screening", "Movie", 210, 90, "movie theater", true, 20 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExperienceTemplateOccasions_OccasionCode_Priority",
                schema: "experiences",
                table: "ExperienceTemplateOccasions",
                columns: new[] { "OccasionCode", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperienceTemplates_Slug_Active",
                schema: "experiences",
                table: "ExperienceTemplates",
                column: "Slug",
                unique: true,
                filter: "[Status] = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_ExperienceTemplates_Slug_Version",
                schema: "experiences",
                table: "ExperienceTemplates",
                columns: new[] { "Slug", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExperienceTemplateOccasions",
                schema: "experiences");

            migrationBuilder.DropTable(
                name: "ExperienceTemplateRules",
                schema: "experiences");

            migrationBuilder.DropTable(
                name: "ExperienceTemplateSteps",
                schema: "experiences");

            migrationBuilder.DropTable(
                name: "ExperienceTemplates",
                schema: "experiences");
        }
    }
}
