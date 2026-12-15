using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FormationFootball.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StatsBombImportProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DataVersion",
                table: "StatsBombMatchData",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RetrievedAtUtc",
                table: "StatsBombMatchData",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DataVersion",
                table: "StatsBombMatchData");

            migrationBuilder.DropColumn(
                name: "RetrievedAtUtc",
                table: "StatsBombMatchData");
        }
    }
}
