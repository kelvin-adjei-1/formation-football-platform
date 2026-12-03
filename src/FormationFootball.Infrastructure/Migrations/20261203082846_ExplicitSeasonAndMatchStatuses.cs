using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FormationFootball.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ExplicitSeasonAndMatchStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_match_score",
                table: "Matches");

            migrationBuilder.AddCheckConstraint(
                name: "ck_season_status",
                table: "Seasons",
                sql: "\"Status\" IN ('upcoming', 'active', 'completed')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_match_score",
                table: "Matches",
                sql: "(\"Status\" IN ('scheduled', 'postponed', 'cancelled') AND \"HomeScore\" IS NULL AND \"AwayScore\" IS NULL) OR (\"Status\" = 'finished' AND \"HomeScore\" IS NOT NULL AND \"AwayScore\" IS NOT NULL AND \"HomeScore\" >= 0 AND \"AwayScore\" >= 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_season_status",
                table: "Seasons");

            migrationBuilder.DropCheckConstraint(
                name: "ck_match_score",
                table: "Matches");

            migrationBuilder.AddCheckConstraint(
                name: "ck_match_score",
                table: "Matches",
                sql: "(\"Status\" = 'scheduled' AND \"HomeScore\" IS NULL AND \"AwayScore\" IS NULL) OR (\"Status\" = 'finished' AND \"HomeScore\" IS NOT NULL AND \"AwayScore\" IS NOT NULL AND \"HomeScore\" >= 0 AND \"AwayScore\" >= 0)");
        }
    }
}
