using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BingeRadar.Modules.Catalog.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "ContentKinds",
                schema: "catalog",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentKinds", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Vocabularies",
                schema: "catalog",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vocabularies", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Items",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KindCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    OriginalTitle = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    OriginalLanguage = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Overview = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReleaseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReleaseYear = table.Column<int>(type: "int", nullable: true),
                    RuntimeMinutes = table.Column<int>(type: "int", nullable: true),
                    PosterPath = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    BackdropPath = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    AttributesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    VoteAverage = table.Column<double>(type: "float", nullable: false),
                    VoteCount = table.Column<int>(type: "int", nullable: false),
                    Popularity = table.Column<double>(type: "float", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Items", x => x.Id);
                    table.CheckConstraint("CK_Items_AttributesJson_IsJson", "[AttributesJson] IS NULL OR ISJSON([AttributesJson]) = 1");
                    table.ForeignKey(
                        name: "FK_Items_ContentKinds_KindCode",
                        column: x => x.KindCode,
                        principalSchema: "catalog",
                        principalTable: "ContentKinds",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaxonomyTerms",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VocabularyCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxonomyTerms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxonomyTerms_Vocabularies_VocabularyCode",
                        column: x => x.VocabularyCode,
                        principalSchema: "catalog",
                        principalTable: "Vocabularies",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExternalIds",
                schema: "catalog",
                columns: table => new
                {
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalIds", x => new { x.Source, x.Value });
                    table.ForeignKey(
                        name: "FK_ExternalIds_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "catalog",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ItemTerms",
                schema: "catalog",
                columns: table => new
                {
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TermId = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Confidence = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItemTerms", x => new { x.ItemId, x.TermId, x.Source });
                    table.ForeignKey(
                        name: "FK_ItemTerms_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "catalog",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ItemTerms_TaxonomyTerms_TermId",
                        column: x => x.TermId,
                        principalSchema: "catalog",
                        principalTable: "TaxonomyTerms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "ContentKinds",
                columns: new[] { "Code", "DisplayName" },
                values: new object[,]
                {
                    { "movie", "Movie" },
                    { "series", "Series" }
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "Vocabularies",
                columns: new[] { "Code", "Description", "DisplayName" },
                values: new object[,]
                {
                    { "audience", "Who the title suits best.", "Audience" },
                    { "genre", "Broad genre, imported from the metadata provider.", "Genre" },
                    { "mood", "How a title feels to watch.", "Mood" },
                    { "pacing", "How fast the story moves.", "Pacing" },
                    { "theme", "Recurring subjects and ideas.", "Theme" },
                    { "tone", "The overall attitude of the storytelling.", "Tone" }
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "TaxonomyTerms",
                columns: new[] { "Id", "Code", "DisplayName", "VocabularyCode" },
                values: new object[,]
                {
                    { 1, "action", "Action", "genre" },
                    { 2, "adventure", "Adventure", "genre" },
                    { 3, "animation", "Animation", "genre" },
                    { 4, "comedy", "Comedy", "genre" },
                    { 5, "crime", "Crime", "genre" },
                    { 6, "documentary", "Documentary", "genre" },
                    { 7, "drama", "Drama", "genre" },
                    { 8, "family", "Family", "genre" },
                    { 9, "fantasy", "Fantasy", "genre" },
                    { 10, "history", "History", "genre" },
                    { 11, "horror", "Horror", "genre" },
                    { 12, "music", "Music", "genre" },
                    { 13, "mystery", "Mystery", "genre" },
                    { 14, "romance", "Romance", "genre" },
                    { 15, "science-fiction", "Science Fiction", "genre" },
                    { 16, "tv-movie", "TV Movie", "genre" },
                    { 17, "thriller", "Thriller", "genre" },
                    { 18, "war", "War", "genre" },
                    { 19, "western", "Western", "genre" },
                    { 20, "kids", "Kids", "genre" },
                    { 21, "news", "News", "genre" },
                    { 22, "reality", "Reality", "genre" },
                    { 23, "soap", "Soap", "genre" },
                    { 24, "talk", "Talk", "genre" },
                    { 25, "politics", "Politics", "genre" },
                    { 101, "tense", "Tense", "mood" },
                    { 102, "feel-good", "Feel-good", "mood" },
                    { 103, "dark", "Dark", "mood" },
                    { 104, "heartwarming", "Heartwarming", "mood" },
                    { 105, "thought-provoking", "Thought-provoking", "mood" },
                    { 106, "uplifting", "Uplifting", "mood" },
                    { 107, "exciting", "Exciting", "mood" },
                    { 201, "slow-burn", "Slow burn", "pacing" },
                    { 202, "steady", "Steady", "pacing" },
                    { 203, "fast-paced", "Fast-paced", "pacing" },
                    { 301, "revenge", "Revenge", "theme" },
                    { 302, "family", "Family", "theme" },
                    { 303, "friendship", "Friendship", "theme" },
                    { 304, "survival", "Survival", "theme" },
                    { 305, "justice", "Justice", "theme" },
                    { 306, "class-divide", "Class divide", "theme" },
                    { 307, "forbidden-love", "Forbidden love", "theme" },
                    { 308, "investigation", "Investigation", "theme" },
                    { 309, "rural-life", "Rural life", "theme" },
                    { 401, "gritty", "Gritty", "tone" },
                    { 402, "light-hearted", "Light-hearted", "tone" },
                    { 403, "serious", "Serious", "tone" },
                    { 404, "epic", "Epic", "tone" },
                    { 501, "kids", "Kids", "audience" },
                    { 502, "family", "Family", "audience" },
                    { 503, "teens", "Teens", "audience" },
                    { 504, "adults", "Adults", "audience" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIds_ItemId_Source",
                schema: "catalog",
                table: "ExternalIds",
                columns: new[] { "ItemId", "Source" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Items_KindCode",
                schema: "catalog",
                table: "Items",
                column: "KindCode");

            migrationBuilder.CreateIndex(
                name: "IX_Items_OriginalLanguage_ReleaseYear",
                schema: "catalog",
                table: "Items",
                columns: new[] { "OriginalLanguage", "ReleaseYear" });

            migrationBuilder.CreateIndex(
                name: "IX_Items_Popularity",
                schema: "catalog",
                table: "Items",
                column: "Popularity");

            migrationBuilder.CreateIndex(
                name: "IX_Items_ReleaseDate",
                schema: "catalog",
                table: "Items",
                column: "ReleaseDate");

            migrationBuilder.CreateIndex(
                name: "IX_Items_Title",
                schema: "catalog",
                table: "Items",
                column: "Title");

            migrationBuilder.CreateIndex(
                name: "IX_ItemTerms_TermId",
                schema: "catalog",
                table: "ItemTerms",
                column: "TermId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxonomyTerms_VocabularyCode_Code",
                schema: "catalog",
                table: "TaxonomyTerms",
                columns: new[] { "VocabularyCode", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExternalIds",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "ItemTerms",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Items",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "TaxonomyTerms",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "ContentKinds",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Vocabularies",
                schema: "catalog");
        }
    }
}
