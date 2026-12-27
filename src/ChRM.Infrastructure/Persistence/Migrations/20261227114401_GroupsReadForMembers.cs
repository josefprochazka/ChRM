using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GroupsReadForMembers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Kostel, který si práva člena nebo staršího upravil, má uložený vlastní seznam – nové právo se do něj doplní.
            foreach (var role in new[] { "Clen", "Starsi" })
            {
                migrationBuilder.Sql($"""
                    UPDATE Organizations
                    SET CustomRolePermissions = JSON_ARRAY_APPEND(CustomRolePermissions, '$.{role}', 'groups.read')
                    WHERE JSON_CONTAINS_PATH(CustomRolePermissions, 'one', '$.{role}')
                      AND NOT JSON_CONTAINS(CustomRolePermissions, '"groups.read"', '$.{role}');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Není co vracet – starší verze neznámé oprávnění ignoruje.
        }
    }
}
