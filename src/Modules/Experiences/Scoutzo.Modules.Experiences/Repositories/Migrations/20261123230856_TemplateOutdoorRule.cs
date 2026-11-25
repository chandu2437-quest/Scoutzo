using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Scoutzo.Modules.Experiences.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class TemplateOutdoorRule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "experiences",
                table: "ExperienceTemplateRules",
                keyColumns: new[] { "RuleCode", "TemplateId" },
                keyValues: new object[] { "daylight", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f") });

            migrationBuilder.InsertData(
                schema: "experiences",
                table: "ExperienceTemplateRules",
                columns: new[] { "RuleCode", "TemplateId", "Blocking", "ParametersJson" },
                values: new object[,]
                {
                    { "outdoor", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), false, "{\"steps\":\"walk\"}" },
                    { "outdoor", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa"), false, "{\"steps\":\"market\"}" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "experiences",
                table: "ExperienceTemplateRules",
                keyColumns: new[] { "RuleCode", "TemplateId" },
                keyValues: new object[] { "outdoor", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f") });

            migrationBuilder.DeleteData(
                schema: "experiences",
                table: "ExperienceTemplateRules",
                keyColumns: new[] { "RuleCode", "TemplateId" },
                keyValues: new object[] { "outdoor", new Guid("b6978fa4-d126-3798-1915-160e734dc1fa") });

            migrationBuilder.InsertData(
                schema: "experiences",
                table: "ExperienceTemplateRules",
                columns: new[] { "RuleCode", "TemplateId", "Blocking", "ParametersJson" },
                values: new object[] { "daylight", new Guid("157dcdef-7b69-f268-9003-70d1dfb4222f"), false, "{}" });
        }
    }
}
