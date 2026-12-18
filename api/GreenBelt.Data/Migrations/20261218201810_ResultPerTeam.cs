using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenBelt.Data.Migrations
{
    /// <inheritdoc />
    public partial class ResultPerTeam : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Results_StageId_BibId",
                table: "Results");

            migrationBuilder.AlterColumn<int>(
                name: "BibId",
                table: "Results",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "TeamId",
                table: "Results",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Hand-written: every existing result has a bib, and the bib knows its team. This has to run before the
            // unique (StageId, TeamId) index below, which would otherwise see every row as team 0.
            // If a team already had two runners on one stage, the index fails and the migration stops with nothing
            // changed; remove the wrong result first.
            migrationBuilder.Sql("""
                UPDATE r SET r.TeamId = b.TeamId
                FROM Results r
                JOIN Bibs b ON b.Id = r.BibId
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Results_StageId_TeamId",
                table: "Results",
                columns: new[] { "StageId", "TeamId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Results_TeamId",
                table: "Results",
                column: "TeamId");

            migrationBuilder.AddForeignKey(
                name: "FK_Results_Teams_TeamId",
                table: "Results",
                column: "TeamId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Hand-written: the old shape can't hold "no runner" entries (every result had a bib), so they go.
            migrationBuilder.Sql("DELETE FROM Results WHERE BibId IS NULL");

            migrationBuilder.DropForeignKey(
                name: "FK_Results_Teams_TeamId",
                table: "Results");

            migrationBuilder.DropIndex(
                name: "IX_Results_StageId_TeamId",
                table: "Results");

            migrationBuilder.DropIndex(
                name: "IX_Results_TeamId",
                table: "Results");

            migrationBuilder.DropColumn(
                name: "TeamId",
                table: "Results");

            migrationBuilder.AlterColumn<int>(
                name: "BibId",
                table: "Results",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Results_StageId_BibId",
                table: "Results",
                columns: new[] { "StageId", "BibId" },
                unique: true);
        }
    }
}
