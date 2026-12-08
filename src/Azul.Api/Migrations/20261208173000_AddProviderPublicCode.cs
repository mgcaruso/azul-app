using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Azul.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderPublicCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. The column starts nullable: the fichas that already exist have no code yet.
            migrationBuilder.AddColumn<string>(
                name: "PublicCode",
                table: "Providers",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            // 2. A code for each existing ficha, with the same rules as PublicCodeGenerator: 8
            //    characters, the first one a letter, no look-alikes (0 O o 1 l I). The WHERE on "Id"
            //    ties the subquery to each row, so Postgres draws a new code per row instead of one
            //    for all.
            migrationBuilder.Sql("""
                UPDATE "Providers" AS p
                SET "PublicCode" = (
                    SELECT substr(letters, 1 + floor(random() * length(letters))::int, 1)
                        || string_agg(substr(alphabet, 1 + floor(random() * length(alphabet))::int, 1), '')
                    FROM (SELECT 'abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ' AS letters,
                                 'abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789' AS alphabet) AS a,
                         generate_series(1, 7) AS g
                    WHERE p."Id" IS NOT NULL
                    GROUP BY letters
                )
                WHERE p."PublicCode" IS NULL;
                """);

            // 3. Now every row has one: required from here on, and unique.
            migrationBuilder.AlterColumn<string>(
                name: "PublicCode",
                table: "Providers",
                type: "character varying(12)",
                maxLength: 12,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(12)",
                oldMaxLength: 12,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Providers_PublicCode",
                table: "Providers",
                column: "PublicCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Providers_PublicCode",
                table: "Providers");

            migrationBuilder.DropColumn(
                name: "PublicCode",
                table: "Providers");
        }
    }
}
