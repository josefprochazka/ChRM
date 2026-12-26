using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "ServiceTypes",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "indigo",
                collation: "utf8mb4_0900_bin");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "ServiceTypes",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Service");

            // Vedení (starší, vedoucí) je nově ve stejném seznamu jako služby.
            foreach (var (code, name, color) in new[]
            {
                ("starsi", "Starší", "violet"),
                ("vedouci-kapely", "Vedoucí kapely", "pink"),
                ("vedouci-skupinky", "Vedoucí skupinky", "teal"),
                ("vedouci-sluzby", "Vedoucí služby", "orange"),
                ("hudebnik", "Hudebník", "sky"),
            })
            {
                migrationBuilder.Sql($"""
                    INSERT INTO `ServiceTypes` (`Id`, `Code`, `Name`, `IsActive`, `OrganizationId`)
                    SELECT UUID(), '{code}', '{name}', 1, o.`Id` FROM `Organizations` o
                    WHERE NOT EXISTS (SELECT 1 FROM `ServiceTypes` s WHERE s.`OrganizationId` = o.`Id` AND s.`Code` = '{code}');
                    """);
                migrationBuilder.Sql($"UPDATE `ServiceTypes` SET `Color` = '{color}', `IsActive` = 1 WHERE `Code` = '{code}';");
            }

            migrationBuilder.Sql("UPDATE `ServiceTypes` SET `Kind` = 'Leadership' WHERE `Code` IN ('starsi', 'vedouci-kapely', 'vedouci-skupinky', 'vedouci-sluzby');");
            migrationBuilder.Sql("""
                UPDATE `ServiceTypes` SET `Color` = CASE `Code`
                    WHEN 'vyznavac' THEN 'rose' WHEN 'detska-sluzba' THEN 'amber' WHEN 'tlumocnik' THEN 'lime'
                    WHEN 'technika' THEN 'slate' WHEN 'vitac' THEN 'emerald' WHEN 'kava' THEN 'orange' ELSE `Color` END;
                """);

            // Role Hudebník a Starší se převedou na členství ve skupině, vedoucí kapel a skupinek dostanou označení.
            foreach (var (code, source) in new[]
            {
                ("hudebnik", "SELECT `Id` FROM `People` WHERE `Roles` LIKE '%\"Hudebnik\"%'"),
                ("starsi", "SELECT `Id` FROM `People` WHERE `Roles` LIKE '%\"Starsi\"%'"),
                ("vedouci-kapely", "SELECT `PersonId` FROM `BandMembers` WHERE `IsLeader` = 1"),
                ("vedouci-skupinky", "SELECT `LeaderPersonId` FROM `Groups` WHERE `ArchivedAt` IS NULL"),
            })
            {
                migrationBuilder.Sql($"""
                    INSERT INTO `PersonServices` (`PersonId`, `ServiceTypeId`, `OrganizationId`, `AssignedOn`, `AssignedByPersonId`)
                    SELECT p.`Id`, s.`Id`, p.`OrganizationId`, CURDATE(), p.`Id`
                    FROM `People` p JOIN `ServiceTypes` s ON s.`OrganizationId` = p.`OrganizationId` AND s.`Code` = '{code}'
                    WHERE p.`Id` IN ({source})
                      AND NOT EXISTS (SELECT 1 FROM `PersonServices` x WHERE x.`PersonId` = p.`Id` AND x.`ServiceTypeId` = s.`Id`);
                    """);
            }

            // U osoby zůstává jen Správce a Člen. Zrušená role Vedoucí → Člen, ať člověk nepřijde o přístup.
            migrationBuilder.Sql("""
                UPDATE `People` SET `Roles` = CASE
                    WHEN `Roles` LIKE '%"Admin"%' AND (`Roles` LIKE '%"Clen"%' OR `Roles` LIKE '%"Vedouci"%') THEN '["Admin","Clen"]'
                    WHEN `Roles` LIKE '%"Admin"%' THEN '["Admin"]'
                    WHEN `Roles` LIKE '%"Clen"%' OR `Roles` LIKE '%"Vedouci"%' THEN '["Clen"]'
                    ELSE '[]' END
                WHERE `Roles` LIKE '%"Hudebnik"%' OR `Roles` LIKE '%"Starsi"%' OR `Roles` LIKE '%"Vedouci"%';
                """);

            // Výchozí hodnoty byly jen pro převod stávajících řádků.
            migrationBuilder.Sql("ALTER TABLE `ServiceTypes` ALTER COLUMN `Color` DROP DEFAULT, ALTER COLUMN `Kind` DROP DEFAULT;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                table: "ServiceTypes");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "ServiceTypes");
        }
    }
}
