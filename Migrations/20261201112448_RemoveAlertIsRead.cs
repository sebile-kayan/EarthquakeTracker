using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarthquakeTracker.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAlertIsRead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsRead",
                table: "Alerts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRead",
                table: "Alerts",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
