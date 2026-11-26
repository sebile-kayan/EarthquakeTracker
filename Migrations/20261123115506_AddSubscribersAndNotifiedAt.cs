using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarthquakeTracker.Migrations
{
	/// <inheritdoc />
	public partial class AddSubscribersAndNotifiedAt : Migration
	{
		/// <inheritdoc />
		protected override void Up(MigrationBuilder migrationBuilder)
		{
			migrationBuilder.AddColumn<DateTime>(
				name: "NotifiedAtUtc",
				table: "Earthquakes",
				type: "datetime2",
				nullable: true);

			migrationBuilder.AddColumn<string>(
				name: "Province",
				table: "Earthquakes",
				type: "nvarchar(100)",
				maxLength: 100,
				nullable: true);

			migrationBuilder.CreateTable(
				name: "Subscribers",
				columns: table => new
				{
					Id = table.Column<int>(type: "int", nullable: false)
						.Annotation("SqlServer:Identity", "1, 1"),
					Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
					Province = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
					MinMagnitude = table.Column<int>(type: "int", nullable: false),
					IsConfirmed = table.Column<bool>(type: "bit", nullable: false),
					ConfirmToken = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
					UnsubscribeToken = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
					CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
					ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
				},
				constraints: table =>
				{
					table.PrimaryKey("PK_Subscribers", x => x.Id);
				});

			migrationBuilder.CreateIndex(
				name: "IX_Subscribers_ConfirmToken",
				table: "Subscribers",
				column: "ConfirmToken");

			migrationBuilder.CreateIndex(
				name: "IX_Subscribers_Email",
				table: "Subscribers",
				column: "Email",
				unique: true);

			migrationBuilder.CreateIndex(
				name: "IX_Subscribers_UnsubscribeToken",
				table: "Subscribers",
				column: "UnsubscribeToken");

			// Mevcut kayıtlar "bildirildi" sayılsın, yoksa ilk çalışmada eski depremlerin hepsi için abonelere mail gider
			migrationBuilder.Sql("UPDATE Earthquakes SET NotifiedAtUtc = SYSUTCDATETIME()");
		}

		/// <inheritdoc />
		protected override void Down(MigrationBuilder migrationBuilder)
		{
			migrationBuilder.DropTable(
				name: "Subscribers");

			migrationBuilder.DropColumn(
				name: "NotifiedAtUtc",
				table: "Earthquakes");

			migrationBuilder.DropColumn(
				name: "Province",
				table: "Earthquakes");
		}
	}
}
