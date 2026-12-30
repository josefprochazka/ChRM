using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BibleBookmark : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BibleBookmarks",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Translation = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, collation: "utf8mb4_0900_bin"),
                    LastChapter = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true, collation: "utf8mb4_0900_bin"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BibleBookmarks", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_BibleBookmarks_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            // Přečtené se nově ukládá po společných kouscích: Malachiáš 3 v Bible21 = kousky 3 a 4. Kdo ho má přečteného, má přečtené oba.
            migrationBuilder.Sql("""
                INSERT INTO `BibleReadings` (`UserId`, `Year`, `Book`, `Chapter`, `ReadAt`)
                SELECT r.`UserId`, r.`Year`, r.`Book`, 4, r.`ReadAt` FROM `BibleReadings` r
                WHERE r.`Book` = 'MAL' AND r.`Chapter` = 3;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM `BibleReadings` WHERE `Book` = 'MAL' AND `Chapter` = 4;");

            migrationBuilder.DropTable(
                name: "BibleBookmarks");
        }
    }
}
