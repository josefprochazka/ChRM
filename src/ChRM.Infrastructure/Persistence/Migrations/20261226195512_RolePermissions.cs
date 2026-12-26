using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RolePermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CustomRolePermissions",
                table: "Organizations",
                type: "varchar(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustomRolePermissions",
                table: "Organizations");
        }
    }
}
