using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class RaceDayAndEarlyStarts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Stages: which day each is run. Existing stages get theirs from the stage number (1-11 Saturday).
            migrationBuilder.AddColumn<string>(
                name: "Day",
                table: "Stages",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Saturday");

            migrationBuilder.Sql("UPDATE Stages SET Day = CASE WHEN Number <= 11 THEN 'Saturday' ELSE 'Sunday' END");

            // 2. Runners: the old Saturday/Sunday numbers were early-start flags. Add the new yes/no columns,
            //    copy the old values across (anything set and non-zero means "started early"), then drop the old columns.
            //    Adding before dropping means no existing flag is lost.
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

            migrationBuilder.Sql("""
                UPDATE Runners SET
                    EarlyStartSaturday = CASE WHEN ISNULL(Saturday, 0) <> 0 THEN 1 ELSE 0 END,
                    EarlyStartSunday   = CASE WHEN ISNULL(Sunday, 0)   <> 0 THEN 1 ELSE 0 END
                """);

            migrationBuilder.DropColumn(
                name: "Saturday",
                table: "Runners");

            migrationBuilder.DropColumn(
                name: "Sunday",
                table: "Runners");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reverse order: restore the old columns, copy the flags back (1 = started early), then drop the new ones.
            migrationBuilder.AddColumn<int>(
                name: "Saturday",
                table: "Runners",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Sunday",
                table: "Runners",
                type: "int",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE Runners SET
                    Saturday = CASE WHEN EarlyStartSaturday = 1 THEN 1 END,
                    Sunday   = CASE WHEN EarlyStartSunday = 1 THEN 1 END
                """);

            migrationBuilder.DropColumn(
                name: "EarlyStartSaturday",
                table: "Runners");

            migrationBuilder.DropColumn(
                name: "EarlyStartSunday",
                table: "Runners");

            migrationBuilder.DropColumn(
                name: "Day",
                table: "Stages");
        }
    }
}
