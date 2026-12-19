using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeamCategoryRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MinimumAge",
                table: "TeamCategories",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MinimumWomen",
                table: "TeamCategories",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "WomenOnly",
                table: "TeamCategories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MinimumAge",
                table: "Categories",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 1,
                column: "MinimumAge",
                value: 0);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 2,
                column: "MinimumAge",
                value: 0);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 3,
                column: "MinimumAge",
                value: 35);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 4,
                column: "MinimumAge",
                value: 35);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 5,
                column: "MinimumAge",
                value: 45);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 6,
                column: "MinimumAge",
                value: 45);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 7,
                column: "MinimumAge",
                value: 55);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 8,
                column: "MinimumAge",
                value: 55);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 9,
                column: "MinimumAge",
                value: 65);

            migrationBuilder.UpdateData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 10,
                column: "MinimumAge",
                value: 65);

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "MinimumAge", "MinimumWomen", "Name", "WomenOnly" },
                values: new object[] { 0, 0, "Open", false });

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "MinimumAge", "MinimumWomen", "Name", "WomenOnly" },
                values: new object[] { 0, 0, "Women", true });

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "MinimumAge", "MinimumWomen", "Name", "WomenOnly" },
                values: new object[] { 0, 2, "Mixed", false });

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "MinimumAge", "MinimumWomen", "WomenOnly" },
                values: new object[] { 35, 0, false });

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "MinimumAge", "MinimumWomen", "WomenOnly" },
                values: new object[] { 55, 0, false });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MinimumAge",
                table: "TeamCategories");

            migrationBuilder.DropColumn(
                name: "MinimumWomen",
                table: "TeamCategories");

            migrationBuilder.DropColumn(
                name: "WomenOnly",
                table: "TeamCategories");

            migrationBuilder.DropColumn(
                name: "MinimumAge",
                table: "Categories");

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 1,
                column: "Name",
                value: "Open Men");

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 2,
                column: "Name",
                value: "Open Women");

            migrationBuilder.UpdateData(
                table: "TeamCategories",
                keyColumn: "Id",
                keyValue: 3,
                column: "Name",
                value: "Open Mixed");
        }
    }
}
