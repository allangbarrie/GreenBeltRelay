using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class EventPenalties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DidNotFinishPenaltySeconds",
                table: "Events",
                type: "int",
                nullable: false,
                defaultValue: 2); // existing events keep the original penalties: 1, 2 and 3 seconds

            migrationBuilder.AddColumn<int>(
                name: "EarlyStartPenaltySeconds",
                table: "Events",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "NoRunnerPenaltySeconds",
                table: "Events",
                type: "int",
                nullable: false,
                defaultValue: 3);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DidNotFinishPenaltySeconds",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "EarlyStartPenaltySeconds",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "NoRunnerPenaltySeconds",
                table: "Events");
        }
    }
}
