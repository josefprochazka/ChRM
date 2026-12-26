using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChildcareLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hlídač a Chůva zvlášť (dosud jen společná „Dětská služba“).
            foreach (var (code, name, color) in new[] { ("hlidac", "Hlídač", "teal"), ("chuva", "Chůva", "pink") })
            {
                migrationBuilder.Sql($"""
                    INSERT INTO `ServiceTypes` (`Id`, `Code`, `Name`, `IsActive`, `OrganizationId`, `Kind`, `Color`)
                    SELECT UUID(), '{code}', '{name}', 1, o.`Id`, 'Service', '{color}' FROM `Organizations` o
                    WHERE NOT EXISTS (SELECT 1 FROM `ServiceTypes` s WHERE s.`OrganizationId` = o.`Id` AND s.`Code` = '{code}');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Štítky zůstanou – mohou v nich už být lidé.
        }
    }
}
