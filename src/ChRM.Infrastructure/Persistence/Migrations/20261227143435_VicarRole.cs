using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VicarRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nová role Vikář: v kostelech, které už existují, přibude její skupina (nové ji mají od založení).
            migrationBuilder.Sql("""
                INSERT INTO `ServiceTypes` (`Id`, `Code`, `Name`, `IsActive`, `OrganizationId`, `Kind`, `Color`)
                SELECT UUID(), 'vikar', 'Vikář', 1, o.`Id`, 'Leadership', 'amber' FROM `Organizations` o
                WHERE NOT EXISTS (SELECT 1 FROM `ServiceTypes` s WHERE s.`OrganizationId` = o.`Id` AND s.`Code` = 'vikar');
                """);

            // Kostel, který si práva staršího upravil, dá vikáři stejná.
            migrationBuilder.Sql("""
                UPDATE `Organizations`
                SET `CustomRolePermissions` = JSON_SET(`CustomRolePermissions`, '$.Vikar', JSON_EXTRACT(`CustomRolePermissions`, '$.Starsi'))
                WHERE JSON_CONTAINS_PATH(`CustomRolePermissions`, 'one', '$.Starsi');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
