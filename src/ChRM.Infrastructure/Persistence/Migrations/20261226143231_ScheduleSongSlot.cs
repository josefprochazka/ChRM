using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScheduleSongSlot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SongSlot",
                table: "ScheduleColumns",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true);

            // Stávající sloupce s písněmi (názvy z výchozí sady kostela) se začnou plnit ze zápisu písní.
            migrationBuilder.Sql("""
                UPDATE ScheduleColumns SET SongSlot = CASE
                    WHEN Name IN ('První píseň', 'First song') THEN 'First'
                    WHEN Name IN ('Druhá píseň', 'Second song') THEN 'Second'
                    ELSE 'Rest' END
                WHERE Kind = 'Text' AND Name IN ('První píseň', 'First song', 'Druhá píseň', 'Second song', 'Písně po kázání', 'Songs after sermon');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SongSlot",
                table: "ScheduleColumns");
        }
    }
}
