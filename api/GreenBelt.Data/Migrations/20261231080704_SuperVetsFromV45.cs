using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class SuperVetsFromV45 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 5,
                column: "MinimumAge",
                value: 45);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 5,
                column: "MinimumAge",
                value: 55);
        }
    }
}
