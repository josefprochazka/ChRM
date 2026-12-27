using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetirePreacherTag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Štítek Kazatel se už nepoužívá: kdo káže, je vidět v rozpisu. Jen se vypne, kdo ho měl, zůstává v databázi.
            migrationBuilder.Sql("""
                UPDATE `ScheduleColumns` SET `ServiceTypeId` = NULL
                WHERE `ServiceTypeId` IN (SELECT `Id` FROM `ServiceTypes` WHERE `Code` = 'kazatel');
                """);
            migrationBuilder.Sql("UPDATE `ServiceTypes` SET `IsActive` = 0 WHERE `Code` = 'kazatel';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
