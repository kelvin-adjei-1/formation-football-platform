using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FormationFootball.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StatsBombFullImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_season_status",
                table: "Seasons");

            migrationBuilder.DropCheckConstraint(
                name: "ck_match_event_minute",
                table: "MatchEvents");

            migrationBuilder.DropIndex(
                name: "IX_Matches_KickoffUtc_Id",
                table: "Matches");

            migrationBuilder.DropIndex(
                name: "IX_Matches_SeasonId_KickoffUtc_Id",
                table: "Matches");

            migrationBuilder.AlterColumn<DateTime>(
                name: "KickoffUtc",
                table: "Matches",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<DateOnly>(
                name: "KickoffLocalDate",
                table: "Matches",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "KickoffLocalTime",
                table: "Matches",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "IsActive",
                table: "Competitions",
                type: "boolean",
                nullable: true,
                defaultValue: true,
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldDefaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "KickoffSortUtc",
                table: "Matches",
                type: "timestamp with time zone",
                nullable: false,
                computedColumnSql: "COALESCE(\"KickoffUtc\", (\"KickoffLocalDate\" + COALESCE(\"KickoffLocalTime\", TIME '00:00')) AT TIME ZONE 'UTC')",
                stored: true);

            migrationBuilder.CreateTable(
                name: "StatsBombMatchData",
                columns: table => new
                {
                    MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceVersion = table.Column<string>(type: "text", nullable: true),
                    EventsJson = table.Column<string>(type: "jsonb", nullable: false),
                    LineupJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatsBombMatchData", x => x.MatchId);
                    table.ForeignKey(
                        name: "FK_StatsBombMatchData_Matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "Matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_season_status",
                table: "Seasons",
                sql: "\"Status\" IN ('upcoming', 'active', 'completed', 'unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_match_event_minute",
                table: "MatchEvents",
                sql: "\"Minute\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_KickoffSortUtc_Id",
                table: "Matches",
                columns: new[] { "KickoffSortUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Matches_SeasonId_KickoffSortUtc_Id",
                table: "Matches",
                columns: new[] { "SeasonId", "KickoffSortUtc", "Id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_match_kickoff",
                table: "Matches",
                sql: "\"KickoffUtc\" IS NOT NULL OR \"KickoffLocalDate\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Matches" WHERE "KickoffUtc" IS NULL)
                       OR EXISTS (SELECT 1 FROM "Competitions" WHERE "IsActive" IS NULL)
                       OR EXISTS (SELECT 1 FROM "Seasons" WHERE "Status" = 'unknown')
                       OR EXISTS (SELECT 1 FROM "MatchEvents" WHERE "Minute" > 130) THEN
                        RAISE EXCEPTION 'Cannot downgrade: imported data cannot be represented by the previous schema.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "StatsBombMatchData");

            migrationBuilder.DropCheckConstraint(
                name: "ck_season_status",
                table: "Seasons");

            migrationBuilder.DropCheckConstraint(
                name: "ck_match_event_minute",
                table: "MatchEvents");

            migrationBuilder.DropIndex(
                name: "IX_Matches_KickoffSortUtc_Id",
                table: "Matches");

            migrationBuilder.DropIndex(
                name: "IX_Matches_SeasonId_KickoffSortUtc_Id",
                table: "Matches");

            migrationBuilder.DropCheckConstraint(
                name: "ck_match_kickoff",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "KickoffSortUtc",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "KickoffLocalDate",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "KickoffLocalTime",
                table: "Matches");

            migrationBuilder.AlterColumn<DateTime>(
                name: "KickoffUtc",
                table: "Matches",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "IsActive",
                table: "Competitions",
                type: "boolean",
                nullable: false,
                defaultValue: true,
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldNullable: true,
                oldDefaultValue: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_season_status",
                table: "Seasons",
                sql: "\"Status\" IN ('upcoming', 'active', 'completed')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_match_event_minute",
                table: "MatchEvents",
                sql: "\"Minute\" >= 0 AND \"Minute\" <= 130");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_KickoffUtc_Id",
                table: "Matches",
                columns: new[] { "KickoffUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Matches_SeasonId_KickoffUtc_Id",
                table: "Matches",
                columns: new[] { "SeasonId", "KickoffUtc", "Id" });
        }
    }
}
