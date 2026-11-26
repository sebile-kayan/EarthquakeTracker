using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarthquakeTracker.Migrations
{
    /// <inheritdoc />
    public partial class AddConfirmationMailLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ConfirmationSentCount",
                table: "Subscribers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastConfirmationSentAtUtc",
                table: "Subscribers",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfirmationSentCount",
                table: "Subscribers");

            migrationBuilder.DropColumn(
                name: "LastConfirmationSentAtUtc",
                table: "Subscribers");
        }
    }
}
