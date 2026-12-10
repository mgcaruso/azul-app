using Azul.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Azul.Api.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppDbContext))]
    [Migration("20261210213800_AddOfferingCreatedAt")]
    public partial class AddOfferingCreatedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing services get the date of the initial catalog load (2026-11-07), not the migration date,
            // so they do not all look "new".
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Offerings",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(2026, 11, 7, 0, 0, 0, DateTimeKind.Utc));

            // From now on the database stamps new rows with now().
            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "Offerings",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()",
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldDefaultValue: new DateTime(2026, 11, 7, 0, 0, 0, DateTimeKind.Utc));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Offerings");
        }
    }
}
