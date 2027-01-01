using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SongsHiddenPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Kostel s vlastním nastavením práv má uložený svůj seznam – kdo štítek „Nezpíváme“ viděl dosud, uvidí ho dál.
            foreach (var role in new[] { "Hudebnik", "VedouciKapely", "Starsi", "Vikar" })
            {
                migrationBuilder.Sql($"""
                    UPDATE Organizations
                    SET CustomRolePermissions = JSON_ARRAY_APPEND(CustomRolePermissions, '$.{role}', 'songs.hidden')
                    WHERE JSON_CONTAINS_PATH(CustomRolePermissions, 'one', '$.{role}')
                      AND JSON_CONTAINS(CustomRolePermissions, '"songs.read"', '$.{role}')
                      AND NOT JSON_CONTAINS(CustomRolePermissions, '"songs.hidden"', '$.{role}');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Není co vracet – starší verze neznámé právo přeskočí.
        }
    }
}
