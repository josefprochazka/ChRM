using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WholeRotaEditing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rozpis se upravuje celý, nebo vůbec: samostatné právo na střídání kapel končí a kdo ho měl, upravuje celý rozpis.
            migrationBuilder.Sql("""
                UPDATE Organizations
                SET CustomRolePermissions = REPLACE(CustomRolePermissions, '"bands.swap"', '"schedule.edit"')
                WHERE CustomRolePermissions LIKE '%"bands.swap"%';
                """);

            // Kostel s vlastním nastavením práv má uložený svůj seznam – hudebníkům se právo doplní i tam.
            foreach (var role in new[] { "Hudebnik", "VedouciKapely" })
            {
                migrationBuilder.Sql($"""
                    UPDATE Organizations
                    SET CustomRolePermissions = JSON_ARRAY_APPEND(CustomRolePermissions, '$.{role}', 'schedule.edit')
                    WHERE JSON_CONTAINS_PATH(CustomRolePermissions, 'one', '$.{role}')
                      AND NOT JSON_CONTAINS(CustomRolePermissions, '"schedule.edit"', '$.{role}');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Není co vracet – starší verze právo na úpravy rozpisu zná.
        }
    }
}
