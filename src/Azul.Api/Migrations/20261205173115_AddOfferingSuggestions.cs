using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Azul.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOfferingSuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The similar-offerings query uses pg_trgm; make sure it exists even if an earlier migration did not create it.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");

            migrationBuilder.CreateTable(
                name: "OfferingSuggestions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Text = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NormalizedText = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ProviderId = table.Column<int>(type: "integer", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    OfferingId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OfferingSuggestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OfferingSuggestions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OfferingSuggestions_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OfferingSuggestions_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OfferingSuggestions_NormalizedText",
                table: "OfferingSuggestions",
                column: "NormalizedText");

            migrationBuilder.CreateIndex(
                name: "IX_OfferingSuggestions_OfferingId",
                table: "OfferingSuggestions",
                column: "OfferingId");

            migrationBuilder.CreateIndex(
                name: "IX_OfferingSuggestions_ProviderId",
                table: "OfferingSuggestions",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_OfferingSuggestions_ProviderId_NormalizedText_Pending",
                table: "OfferingSuggestions",
                columns: new[] { "ProviderId", "NormalizedText" },
                unique: true,
                filter: "\"Status\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_OfferingSuggestions_UserId",
                table: "OfferingSuggestions",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OfferingSuggestions");
        }
    }
}
