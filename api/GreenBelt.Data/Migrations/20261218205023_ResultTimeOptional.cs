using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class ResultTimeOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<TimeSpan>(
                name: "RecordedTime",
                table: "Results",
                type: "time",
                nullable: true,
                oldClrType: typeof(TimeSpan),
                oldType: "time");

            // DNF and "no runner" entries held a copy of the cutoff because the column couldn't be empty.
            // They have no real time, so clear it.
            migrationBuilder.Sql("UPDATE Results SET RecordedTime = NULL WHERE DidNotFinish = 1 OR BibId IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old shape needs a time on every entry: use the stage cutoff, as the app did before.
            migrationBuilder.Sql("UPDATE r SET r.RecordedTime = s.Cutoff FROM Results r JOIN Stages s ON s.Id = r.StageId WHERE r.RecordedTime IS NULL");

            migrationBuilder.AlterColumn<TimeSpan>(
                name: "RecordedTime",
                table: "Results",
                type: "time",
                nullable: false,
                defaultValue: new TimeSpan(0, 0, 0, 0, 0),
                oldClrType: typeof(TimeSpan),
                oldType: "time",
                oldNullable: true);
        }
    }
}
