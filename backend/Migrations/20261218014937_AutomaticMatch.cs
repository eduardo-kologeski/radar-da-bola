using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class AutomaticMatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AutomaticMatch",
                table: "Productions",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Productions_AutomaticMatch",
                table: "Productions",
                column: "AutomaticMatch",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Productions_AutomaticMatch",
                table: "Productions");

            migrationBuilder.DropColumn(
                name: "AutomaticMatch",
                table: "Productions");
        }
    }
}
