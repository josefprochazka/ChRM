using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BibleChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AboutBible",
                table: "ChatMessages",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Passages",
                table: "ChatMessages",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: true,
                collation: "utf8mb4_0900_bin");

            migrationBuilder.AddColumn<string>(
                name: "Translation",
                table: "ChatMessages",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true,
                collation: "utf8mb4_0900_bin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AboutBible",
                table: "ChatMessages");

            migrationBuilder.DropColumn(
                name: "Passages",
                table: "ChatMessages");

            migrationBuilder.DropColumn(
                name: "Translation",
                table: "ChatMessages");
        }
    }
}
