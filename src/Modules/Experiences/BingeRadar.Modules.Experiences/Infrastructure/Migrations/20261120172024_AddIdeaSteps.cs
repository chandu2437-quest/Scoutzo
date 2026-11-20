using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BingeRadar.Modules.Experiences.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddIdeaSteps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StepsJson",
                schema: "experiences",
                table: "Experiences",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("075e5fb0-14cc-2616-9530-deff3c1d3b2d"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("0a38d646-0ea0-b461-9982-91cdf32c0f28"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("17057482-0d26-f606-bbba-8b361bd17d85"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("199eda00-386e-4530-8921-44affb3d7e86"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("1fc571bf-a25d-bd2e-5ff4-e3f322cb8a16"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("261b3146-0a4b-00bf-07af-41f42c0a045b"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("264b3a92-5515-a40a-8873-fafc9d2ec026"),
                column: "StepsJson",
                value: "[{\"Label\":\"Bowling\",\"PlaceSearch\":\"bowling alley\",\"Minutes\":60},{\"Label\":\"Food\",\"PlaceSearch\":\"restaurant\",\"Minutes\":60}]");

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("2706aca4-7d2f-3a1b-ddee-ebdba49db217"),
                column: "StepsJson",
                value: "[{\"Label\":\"Market\",\"PlaceSearch\":\"farmers market\",\"Minutes\":60},{\"Label\":\"Brunch\",\"PlaceSearch\":\"brunch restaurant\",\"Minutes\":60}]");

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("30dd8515-27b8-7d77-7008-06ca57a434a6"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("34337542-bff8-f7a1-1b17-40999ee9584a"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("3c22a90c-208a-7b19-c1ae-675b74b2cd5f"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("4508be49-a5db-6231-b84e-91464b05aacf"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("4b87de00-9ee6-78fe-57be-b48172173aa2"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("5eb5dfeb-8355-c730-d4ae-7d00cf30fbb6"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("6bebe997-2c36-9fcf-fcc3-ee173f435923"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("6e10d956-18ae-28b5-2974-0f7026a85d2a"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("738c2d94-fe49-a73a-a9cb-72c2377d359f"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("7e2d3178-8ac6-2f10-48ff-500321b9cd7a"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("809165cd-98d4-52fc-7df0-7ab3a181d8fc"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("861923ce-4d6d-bb1d-0e7d-51f7b6e6ef9e"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("87434a74-ad4b-7ee4-c540-14ce53af5a9e"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("9195941f-dc73-a79a-a780-390a85b421f4"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("9c1c13b9-c3ea-bda7-e2b3-59720bb295a2"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("bbc6deaa-dac2-860a-e4ca-803b4952eb76"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("c27b44f9-a8c0-d2fd-01e1-9df6b6f2a8ff"),
                column: "StepsJson",
                value: "[{\"Label\":\"Dessert\",\"PlaceSearch\":\"dessert shop\",\"Minutes\":30},{\"Label\":\"Walk\",\"PlaceSearch\":\"park\",\"Minutes\":45}]");

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("c5dcbf0a-2cd3-7e4d-4687-e1316421dec2"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("d07bd6c5-fc1c-ab95-57e2-0457dda34e49"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("d55e04cc-3f68-3f92-0a43-50619931ce8b"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("d8047be0-9eba-5f93-9032-91d44deb6c47"),
                column: "StepsJson",
                value: "[{\"Label\":\"Dinner\",\"PlaceSearch\":\"restaurant\",\"Minutes\":60},{\"Label\":\"Movie\",\"PlaceSearch\":\"movie theater\",\"Minutes\":150}]");

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("da5ebdd7-b251-0192-1495-23b7fd838d32"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("dc34cbaf-7bcf-f68e-0180-a08cf8f6bf65"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("dddfe127-c4c0-ff33-57e1-33693bd43966"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("e0de283f-98a0-865c-912e-935b50792e42"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("e5608290-650a-cc98-0dd5-b95d2577fe98"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("ed2ea95b-23ab-28f7-febc-cde6b58ece7e"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("f5d5e560-0c16-8114-229b-be18b0fab467"),
                column: "StepsJson",
                value: null);

            migrationBuilder.UpdateData(
                schema: "experiences",
                table: "Experiences",
                keyColumn: "Id",
                keyValue: new Guid("fe63f98d-375d-1932-0916-30fe736fc722"),
                column: "StepsJson",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StepsJson",
                schema: "experiences",
                table: "Experiences");
        }
    }
}
