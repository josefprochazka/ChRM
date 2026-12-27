using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BandLeaderRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Štítek Vedoucí kapely je nově i role, musí proto existovat všude a být zapnutý.
            migrationBuilder.Sql("""
                INSERT INTO `ServiceTypes` (`Id`, `Code`, `Name`, `IsActive`, `OrganizationId`, `Kind`, `Color`)
                SELECT UUID(), 'vedouci-kapely', 'Vedoucí kapely', 1, o.`Id`, 'Leadership', 'pink' FROM `Organizations` o
                WHERE NOT EXISTS (SELECT 1 FROM `ServiceTypes` s WHERE s.`OrganizationId` = o.`Id` AND s.`Code` = 'vedouci-kapely');
                """);
            migrationBuilder.Sql("UPDATE `ServiceTypes` SET `IsActive` = 1 WHERE `Code` = 'vedouci-kapely';");

            // Vedoucí kapely je vždy i Hudebník.
            migrationBuilder.Sql("""
                INSERT INTO `PersonServices` (`PersonId`, `ServiceTypeId`, `OrganizationId`, `AssignedOn`, `AssignedByPersonId`)
                SELECT ps.`PersonId`, m.`Id`, ps.`OrganizationId`, CURDATE(), ps.`AssignedByPersonId`
                FROM `PersonServices` ps
                JOIN `ServiceTypes` l ON l.`Id` = ps.`ServiceTypeId` AND l.`Code` = 'vedouci-kapely'
                JOIN `ServiceTypes` m ON m.`OrganizationId` = ps.`OrganizationId` AND m.`Code` = 'hudebnik'
                WHERE NOT EXISTS (SELECT 1 FROM (SELECT `PersonId`, `ServiceTypeId` FROM `PersonServices`) x
                                  WHERE x.`PersonId` = ps.`PersonId` AND x.`ServiceTypeId` = m.`Id`);
                """);

            // Stejnojmenná role tu kdysi byla – případná stará nastavení práv nesmí ožít.
            migrationBuilder.Sql("""
                UPDATE `Organizations` SET `CustomRolePermissions` = JSON_REMOVE(`CustomRolePermissions`, '$.VedouciKapely')
                WHERE JSON_CONTAINS_PATH(`CustomRolePermissions`, 'one', '$.VedouciKapely');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
