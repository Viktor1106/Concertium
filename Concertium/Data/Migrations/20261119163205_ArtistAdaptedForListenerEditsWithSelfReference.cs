using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Concertium.Data.Migrations
{
    /// <inheritdoc />
    public partial class ArtistAdaptedForListenerEditsWithSelfReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OriginalArtistId",
                table: "Artist",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Artist_OriginalArtistId",
                table: "Artist",
                column: "OriginalArtistId");

            migrationBuilder.AddForeignKey(
                name: "FK_Artist_Artist_OriginalArtistId",
                table: "Artist",
                column: "OriginalArtistId",
                principalTable: "Artist",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Artist_Artist_OriginalArtistId",
                table: "Artist");

            migrationBuilder.DropIndex(
                name: "IX_Artist_OriginalArtistId",
                table: "Artist");

            migrationBuilder.DropColumn(
                name: "OriginalArtistId",
                table: "Artist");
        }
    }
}
