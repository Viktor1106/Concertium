using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Concertium.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIsOfficialToPerformanceRecording : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsOfficial",
                table: "PerformanceRecordings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsOfficial",
                table: "PerformanceRecordings");
        }
    }
}
