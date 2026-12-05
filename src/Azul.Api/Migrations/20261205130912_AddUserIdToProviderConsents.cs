using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Azul.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUserIdToProviderConsents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                table: "ProviderConsents",
                type: "uuid",
                nullable: true);

            // Link the consents that already exist to the account that owns the ficha.
            migrationBuilder.Sql(
                """
                UPDATE "ProviderConsents" AS c
                SET "UserId" = p."UserId"
                FROM "Providers" AS p
                WHERE c."ProviderId" = p."Id" AND p."UserId" IS NOT NULL
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderConsents_UserId",
                table: "ProviderConsents",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProviderConsents_AspNetUsers_UserId",
                table: "ProviderConsents",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProviderConsents_AspNetUsers_UserId",
                table: "ProviderConsents");

            migrationBuilder.DropIndex(
                name: "IX_ProviderConsents_UserId",
                table: "ProviderConsents");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "ProviderConsents");
        }
    }
}
