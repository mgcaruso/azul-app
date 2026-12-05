using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Azul.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceSuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Similar-service lookup uses pg_trgm. Already created by an earlier migration; repeated so this one stands on its own.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");

            migrationBuilder.CreateTable(
                name: "ServiceSuggestions",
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
                    table.PrimaryKey("PK_ServiceSuggestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceSuggestions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ServiceSuggestions_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ServiceSuggestions_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceSuggestions_NormalizedText",
                table: "ServiceSuggestions",
                column: "NormalizedText");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceSuggestions_OfferingId",
                table: "ServiceSuggestions",
                column: "OfferingId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceSuggestions_ProviderId",
                table: "ServiceSuggestions",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceSuggestions_ProviderId_NormalizedText_Pending",
                table: "ServiceSuggestions",
                columns: new[] { "ProviderId", "NormalizedText" },
                unique: true,
                filter: "\"Status\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceSuggestions_UserId",
                table: "ServiceSuggestions",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceSuggestions");
        }
    }
}
