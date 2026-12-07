using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PixelFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImageVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_private",
                table: "images",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_private",
                table: "images");
        }
    }
}
