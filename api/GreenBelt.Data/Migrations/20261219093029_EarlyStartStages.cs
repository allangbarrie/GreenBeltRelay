using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class EarlyStartStages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // An early start now names the stage, not just the day. A day's tick can't say which stage, and nothing
            // is live yet, so the ticks are dropped rather than converted.
            migrationBuilder.DropColumn(
                name: "EarlyStartSaturday",
                table: "Runners");

            migrationBuilder.DropColumn(
                name: "EarlyStartSunday",
                table: "Runners");

            migrationBuilder.AddColumn<int>(
                name: "EarlyStartSaturdayStage",
                table: "Runners",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EarlyStartSundayStage",
                table: "Runners",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EarlyStartSaturdayStage",
                table: "Runners");

            migrationBuilder.DropColumn(
                name: "EarlyStartSundayStage",
                table: "Runners");

            migrationBuilder.AddColumn<bool>(
                name: "EarlyStartSaturday",
                table: "Runners",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EarlyStartSunday",
                table: "Runners",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
