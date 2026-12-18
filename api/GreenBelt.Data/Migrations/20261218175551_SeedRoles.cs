using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AspNetRoles",
                columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { "8b1e2c55-0b5f-4a43-9a4e-0d6c2f4d3a01", "a3f6c1de-6a0e-4f0b-8f43-1c2b3d4e5f01", "Administrator", "ADMINISTRATOR" },
                    { "8b1e2c55-0b5f-4a43-9a4e-0d6c2f4d3a02", "a3f6c1de-6a0e-4f0b-8f43-1c2b3d4e5f02", "Captain", "CAPTAIN" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: "8b1e2c55-0b5f-4a43-9a4e-0d6c2f4d3a01");

            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: "8b1e2c55-0b5f-4a43-9a4e-0d6c2f4d3a02");
        }
    }
}
