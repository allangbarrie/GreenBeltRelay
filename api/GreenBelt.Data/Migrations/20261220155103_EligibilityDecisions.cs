using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class EligibilityDecisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EligibilityDecision",
                table: "Teams",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "None"); // existing teams: no decision

            migrationBuilder.AddColumn<string>(
                name: "EligibilityNote",
                table: "Teams",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EligibilityDecision",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "EligibilityNote",
                table: "Teams");
        }
    }
}
