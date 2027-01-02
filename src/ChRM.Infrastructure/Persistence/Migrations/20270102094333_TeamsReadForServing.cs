using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TeamsReadForServing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Kostel s vlastním nastavením práv má uložený svůj seznam – „Role a štítky“ se do něj doplní.
            foreach (var role in new[] { "Sluzba", "Starsi", "Vikar" })
            {
                migrationBuilder.Sql($"""
                    UPDATE Organizations
                    SET CustomRolePermissions = JSON_ARRAY_APPEND(CustomRolePermissions, '$.{role}', 'teams.read')
                    WHERE JSON_CONTAINS_PATH(CustomRolePermissions, 'one', '$.{role}')
                      AND NOT JSON_CONTAINS(CustomRolePermissions, '"teams.read"', '$.{role}');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Není co vracet – právo jde odebrat v „Co kdo smí“.
        }
    }
}
