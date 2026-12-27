using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BandRotationAndColumnTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowOthers",
                table: "ScheduleColumns",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SecondServiceTypeId",
                table: "ScheduleColumns",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BandRotationChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Date = table.Column<DateTime>(type: "date", nullable: false),
                    BandId = table.Column<Guid>(type: "char(36)", nullable: false),
                    BandName = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_0900_bin"),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BandRotationChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BandRotationChanges_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "BandRotations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    StartsOn = table.Column<DateTime>(type: "date", nullable: false),
                    Slots = table.Column<string>(type: "varchar(8000)", maxLength: 8000, nullable: false),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BandRotations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BandRotations_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleColumns_SecondServiceTypeId",
                table: "ScheduleColumns",
                column: "SecondServiceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_BandRotationChanges_OrganizationId",
                table: "BandRotationChanges",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_BandRotationChanges_OrganizationId_Date",
                table: "BandRotationChanges",
                columns: new[] { "OrganizationId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BandRotations_OrganizationId",
                table: "BandRotations",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_BandRotations_OrganizationId_StartsOn",
                table: "BandRotations",
                columns: new[] { "OrganizationId", "StartsOn" });

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduleColumns_ServiceTypes_SecondServiceTypeId",
                table: "ScheduleColumns",
                column: "SecondServiceTypeId",
                principalTable: "ServiceTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Štítky jsou jen jedny: Leadership zůstává vestavěným rolím.
            migrationBuilder.Sql("""
                UPDATE ServiceTypes SET Kind = 'Service'
                WHERE Kind = 'Leadership' AND Code NOT IN ('starsi', 'vikar', 'vedouci-kapely');
                """);

            // Koho sloupce nabízejí. Pořadí je důležité: Vyznavač se na hudebníka přepíná až po sloupci kapely.
            migrationBuilder.Sql("""
                UPDATE ScheduleColumns c
                JOIN ServiceTypes a ON a.OrganizationId = c.OrganizationId AND a.Code = 'starsi'
                JOIN ServiceTypes b ON b.OrganizationId = c.OrganizationId AND b.Code = 'vikar'
                SET c.ServiceTypeId = a.Id, c.SecondServiceTypeId = b.Id, c.AllowOthers = 1
                WHERE c.Kind = 'People' AND c.ServiceTypeId IS NULL AND c.Name IN ('Kázání', 'Preaching', 'Sermon');
                """);
            Relink(migrationBuilder, "hudebnik", "vedouci-kapely");
            Relink(migrationBuilder, "vyznavac", "hudebnik");
            migrationBuilder.Sql("""
                UPDATE ScheduleColumns c
                JOIN ServiceTypes o ON o.Id = c.ServiceTypeId AND o.Code = 'detska-sluzba'
                JOIN ServiceTypes a ON a.OrganizationId = c.OrganizationId AND a.Code = 'hlidac'
                JOIN ServiceTypes b ON b.OrganizationId = c.OrganizationId AND b.Code = 'chuva'
                SET c.ServiceTypeId = a.Id, c.SecondServiceTypeId = b.Id
                WHERE c.Kind = 'People';
                """);

            // Kostel s vlastním nastavením práv má uložený svůj seznam – nové právo se do něj doplní.
            foreach (var role in new[] { "Hudebnik", "VedouciKapely" })
            {
                migrationBuilder.Sql($"""
                    UPDATE Organizations
                    SET CustomRolePermissions = JSON_ARRAY_APPEND(CustomRolePermissions, '$.{role}', 'bands.swap')
                    WHERE JSON_CONTAINS_PATH(CustomRolePermissions, 'one', '$.{role}')
                      AND NOT JSON_CONTAINS(CustomRolePermissions, '"bands.swap"', '$.{role}');
                    """);
            }
        }

        private static void Relink(MigrationBuilder migrationBuilder, string from, string to) =>
            migrationBuilder.Sql($"""
                UPDATE ScheduleColumns c
                JOIN ServiceTypes o ON o.Id = c.ServiceTypeId AND o.Code = '{from}'
                JOIN ServiceTypes n ON n.OrganizationId = c.OrganizationId AND n.Code = '{to}'
                SET c.ServiceTypeId = n.Id
                WHERE c.Kind = 'People';
                """);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ScheduleColumns_ServiceTypes_SecondServiceTypeId",
                table: "ScheduleColumns");

            migrationBuilder.DropTable(
                name: "BandRotationChanges");

            migrationBuilder.DropTable(
                name: "BandRotations");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleColumns_SecondServiceTypeId",
                table: "ScheduleColumns");

            migrationBuilder.DropColumn(
                name: "AllowOthers",
                table: "ScheduleColumns");

            migrationBuilder.DropColumn(
                name: "SecondServiceTypeId",
                table: "ScheduleColumns");
        }
    }
}
