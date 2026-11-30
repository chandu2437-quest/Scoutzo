using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoutzo.Modules.Travel.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class DestinationAirports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AirportCode",
                schema: "travel",
                table: "Destinations",
                type: "nchar(3)",
                fixedLength: true,
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AirportKm",
                schema: "travel",
                table: "Destinations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AirportName",
                schema: "travel",
                table: "Destinations",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("0160797d-922b-b861-2c7e-469d7e65ac19"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "LAX", 19, "Los Angeles International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("0ac8d51b-32f4-d1ed-dcb7-a1b4f6b390a9"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "COK", 103, "Cochin International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("1285780b-a5ea-4b95-a642-140cf342ef51"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "EYW", 2, "Key West International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("1a0403a6-7ecd-e7af-3f19-6882e60b17cf"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXZ", 2, "Veer Savarkar International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("1b732e87-01a1-8e42-2bc0-9001bd3277f1"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "SGU", 52, "St George Regional Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("1c8266d3-8127-173f-1f66-a9838d61002b"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "NMI", 44, "Navi Mumbai International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("1ead7a82-6709-c92c-92c9-ec20665faf99"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "TIR", 13, "Tirupati International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("1ec66d2f-c6a4-a86d-a776-4f0ac294a70a"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "JSA", 5, "Jaisalmer Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("20ae033f-0e1f-52e8-0143-4b5776287262"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "TRV", 81, "Thiruvananthapuram International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("21a2c1bd-eefc-e084-68e1-da322273224e"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "BGR", 68, "Bangor International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("2350a22a-94f5-22dc-bca2-e42d45550c21"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MIA", 11, "Miami International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("23571378-e85e-c999-de39-0e4773d8e0e5"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MAA", 42, "Chennai International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("235fd963-9ec1-9d85-e2ec-a98aead808aa"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MEM", 14, "Frederick W. Smith International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("28892fcc-a8df-caec-267d-3b7a8498e1ef"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "LIT", 80, "Bill & Hillary Clinton National Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("28cb718c-0f94-9794-f881-d36361a07e58"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MSY", 19, "Louis Armstrong New Orleans International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("2966b0d9-ac79-a843-ed98-6f3f0ba94135"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "GOI", 106, "Goa Dabolim International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("2a89d340-d9c8-24d6-9779-37b19599e72f"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "SEA", 18, "Seattle-Tacoma International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("2c671b2d-5140-0489-1f3e-276f9e3fd2c6"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "BOS", 4, "Boston Logan International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("3181c93d-6e91-95d2-888d-72b5f26c523a"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PHX", 6, "Phoenix Sky Harbor International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("3a347eca-8b9e-1ae5-a447-605f52eaf00d"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "SAN", 3, "San Diego International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("3a4e4201-ecef-ad51-b7aa-4dda49dfd219"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PGH", 39, "Pantnagar Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("3c1a9fa0-662c-5dca-f0b9-edfbb2fe3634"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "ORF", 163, "Norfolk International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("3cd5c9f2-d256-2c98-8c0e-1bac1e4067f5"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MAF", 316, "Midland International Air and Space Port" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("42beafc6-269e-3844-13e5-0321a808b232"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "CJB", 57, "Coimbatore International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("49535bcd-fc99-6cf2-6c2c-d30a127c4c3c"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "ORD", 25, "Chicago O'Hare International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("4b06c83f-c104-53e8-4253-9fbcf62048aa"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "AGR", 5, "Agra Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("4ccea746-8e29-96cc-0ef6-ba25ebba2ce1"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "TYS", 51, "McGhee Tyson Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("4f700875-530e-cc39-1104-8ac0aa5ccd14"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "DEN", 30, "Denver International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("4f7dec67-5937-bd5b-d542-06f86775cea9"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "HYD", 137, "Rajiv Gandhi International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("4fe2584c-aa41-996a-c73f-300268032b5f"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "VTZ", 77, "Alluri Sitarama Raju International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("4ff488fb-15b2-e8d2-ed11-4e5851fb1d84"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MCO", 14, "Orlando International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("57243066-41a3-f8f2-3a6d-dbdbd7cb7ddf"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "KUU", 41, "Kullu Manali Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("57e7f94d-5d73-feed-52ad-5e35d2047bcc"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXE", 104, "Mangaluru International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("59f15e30-b04d-3262-5703-3481fd85bc7d"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXM", 10, "Madurai Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("68c3c686-a9a3-1114-90ad-415bc4df2033"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXC", 60, "Shaheed Bhagat Singh International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("69c4a72a-148a-c2d4-5dff-e934be9c6a3c"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "BUF", 30, "Buffalo Niagara International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("6c4d3266-eb43-4c87-11ac-56b71483bb67"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "BOM", 2, "Chhatrapati Shivaji Maharaj International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("6f85a6ff-0667-00fd-17e9-f7c8e6119c8c"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "DEN", 101, "Denver International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("6fbb5910-73e9-364f-5acc-ff3f142a5015"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "CCU", 12, "Netaji Subhash Chandra Bose International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("70a6b67b-e294-f1c4-f931-8aad2b89026c"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "FAT", 122, "Fresno Yosemite International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("75b5836a-7730-7205-103d-f5216e0e96c6"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "SFO", 18, "San Francisco International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("75dd9858-2632-6507-282e-af4f457899f4"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "DEL", 13, "Indira Gandhi International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("786678cf-ed48-cd09-9c0e-9d30bb770789"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "SAT", 12, "San Antonio International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("7a521822-afef-5dcb-1140-b5cdb9f6dc20"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "HYD", 18, "Rajiv Gandhi International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("83d0e7ca-3601-a7e0-9a39-7ccc24a43ea5"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "VNS", 19, "Lal Bahadur Shastri International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("8666565c-e5d6-d7cb-5b2d-d54cd237af02"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "JFK", 21, "John F. Kennedy International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("87c81066-bb2c-ead2-6352-261779646669"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IAH", 25, "George Bush Intercontinental Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("898555f3-19b2-4bb6-d1b8-beb38c4c3cbf"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PNS", 55, "Pensacola International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("8a38b7a1-8dfb-308b-1f0b-7372bf3d5d90"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MAA", 15, "Chennai International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("8d02a744-d918-80a4-48b3-95025c0a98d9"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXM", 80, "Madurai Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("8d852960-efb3-c8ab-0787-5a050542486d"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXB", 41, "Bagdogra Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("94536596-c4f8-6fc5-8ae4-14b475d97e5d"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "VTZ", 44, "Alluri Sitarama Raju International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("9590e705-7031-358c-e39e-120af5b458d5"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "COK", 29, "Cochin International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("96fdfc71-3dac-7ed0-ca52-1f0aaf5628a2"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "FLG", 31, "Flagstaff Pulliam Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("98590714-6910-32b7-2b03-33bfae964bf7"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PNQ", 10, "Pune International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("9864d4a1-3699-dd68-3734-ce20c579827b"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "CNN", 60, "Kannur International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("99602ee6-e02c-dafe-198d-b58ddb3745e8"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "FLG", 110, "Flagstaff Pulliam Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("9b34e6a0-1fcd-91df-40c4-4436b3492daf"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXL", 3, "Leh Kushok Bakula Rimpochee Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("9dc9dd4b-7591-5896-fa97-e4259775ed5a"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "SAV", 11, "Savannah Hilton Head International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("a0a41bbd-b6ed-d094-26e6-324991472fdf"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "COK", 73, "Cochin International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("a242ad06-b40e-196d-a252-8309b2e493fa"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "ABQ", 94, "Albuquerque International Sunport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("a268bbb1-0868-ed27-99b2-9124461e8a65"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "AVL", 18, "Asheville Regional Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("a3f9ffa9-6083-48d1-2b06-8399124996d1"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "UDR", 19, "Maharana Pratap Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("a63b74bc-f5b8-61eb-5c5f-f9279c75e248"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "ATQ", 11, "Sri Guru Ram Das Ji International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("aa8ba9ae-78d5-9482-5962-bc418abeaf25"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "RNO", 50, "Reno Tahoe International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("ab3baf1e-1c27-729b-0cbc-5ef6e0d7cda6"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "HOU", 60, "William P. Hobby Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("aeac1293-fd4f-0966-2add-de6baa291095"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "JAI", 10, "Jaipur International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("b0c82e12-1203-bd3f-6795-42653eeb5d07"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "LAS", 10, "Harry Reid International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("b10e3a44-d216-8497-8f9e-ad228bb5f763"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "DED", 14, "Dehradun Jolly Grant Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("b33a41f6-088f-9057-7aac-9e617b983235"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "BNA", 10, "Nashville International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("b36bfa0e-ca8e-e098-3374-45656fa6c5fa"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "MYQ", 8, "Mysore Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("b5e3620c-34cf-27fc-7e27-3d6aa2e3aed0"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "ATL", 13, "Hartsfield Jackson Atlanta International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("b6d582bb-8c9d-c644-20ad-262587aed7f5"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PNY", 3, "Pondicherry Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("be8d0626-784f-40a3-2e1e-83c789e9d583"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "CCJ", 64, "Calicut International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("bf3724c7-f810-03f1-0fb5-983af480d135"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "GOI", 12, "Goa Dabolim International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("c511ef8b-5193-1582-4d10-de496e61bcbd"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "TXK", 94, "Texarkana Regional Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("caaade91-e803-85e3-8c90-2a2271799fcb"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "VPS", 10, "Destin-Fort Walton Beach Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("cb4ecdd9-9cf6-109c-04e7-c70f9d64ee03"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "CHS", 17, "Charleston International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("cc4d8b17-b2fb-b52c-cd82-73aca1b39c94"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "HYD", 148, "Rajiv Gandhi International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("cd43a6dc-1b9d-e289-ed59-8c4dc55a42c0"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PHL", 11, "Philadelphia International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("cd5a5df5-b4b7-2c43-ab37-17c0beb21fff"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PDX", 10, "Portland International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("cf5d2256-c4b2-9ea8-8316-aa67dd44fdb1"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "DFW", 26, "Dallas Fort Worth International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("d00578a1-c501-e011-6778-2e85b907e230"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "BZN", 157, "Bozeman Yellowstone International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("d0e2cadc-45bc-c86d-d68b-df2e2996c47d"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "PNQ", 78, "Pune International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("d6d01a00-06bd-d3fe-1268-f117031ba20e"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "COK", 72, "Cochin International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("d89ce0b4-8f62-e6ac-b80b-dfabd4441252"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "BLR", 28, "Kempegowda International Airport Bengaluru" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("e3e6faca-e697-3819-503e-96551d1821bb"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "HNL", 7, "Daniel K. Inouye International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("e48a344a-ca17-c864-2adb-d6ffc065f7f8"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "HBX", 148, "Hubballi Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("e87794cb-2762-2121-c989-8716db080d5c"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "SAT", 91, "San Antonio International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("eda04cf7-c43a-ea41-ec40-9f6fd3a9645c"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "DED", 32, "Dehradun Jolly Grant Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("edc4c9f0-1c04-f38b-1919-2b586db75d71"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "IXB", 78, "Bagdogra Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("fb126e5e-6f71-f893-ed24-b0a2dff6386d"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "AUS", 11, "Austin Bergstrom International Airport" });

            migrationBuilder.UpdateData(
                schema: "travel",
                table: "Destinations",
                keyColumn: "Id",
                keyValue: new Guid("fe0d99a8-7803-9a68-6b0e-76102a9bd2d3"),
                columns: new[] { "AirportCode", "AirportKm", "AirportName" },
                values: new object[] { "DCA", 6, "Ronald Reagan Washington National Airport" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AirportCode",
                schema: "travel",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "AirportKm",
                schema: "travel",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "AirportName",
                schema: "travel",
                table: "Destinations");
        }
    }
}
