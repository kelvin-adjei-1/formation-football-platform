using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FormationFootball.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReadApiCursorIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Teams_CountryCode_Name_Id",
                table: "Teams",
                columns: new[] { "CountryCode", "Name", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Teams_Name_Id",
                table: "Teams",
                columns: new[] { "Name", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Seasons_CompetitionId_Status_StartDate_Id",
                table: "Seasons",
                columns: new[] { "CompetitionId", "Status", "StartDate", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Players_DisplayName_Id",
                table: "Players",
                columns: new[] { "DisplayName", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Competitions_Name_Id",
                table: "Competitions",
                columns: new[] { "Name", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Teams_CountryCode_Name_Id",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Teams_Name_Id",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Seasons_CompetitionId_Status_StartDate_Id",
                table: "Seasons");

            migrationBuilder.DropIndex(
                name: "IX_Players_DisplayName_Id",
                table: "Players");

            migrationBuilder.DropIndex(
                name: "IX_Competitions_Name_Id",
                table: "Competitions");
        }
    }
}
