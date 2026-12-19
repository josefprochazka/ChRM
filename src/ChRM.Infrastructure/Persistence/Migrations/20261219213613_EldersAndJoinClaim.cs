using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EldersAndJoinClaim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClaimedPersonId",
                table: "JoinRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ElderNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MeetingOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                    AuthorPersonId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElderNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElderNotes_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElderNotes_People_AuthorPersonId",
                        column: x => x.AuthorPersonId,
                        principalTable: "People",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ElderNotes_AuthorPersonId",
                table: "ElderNotes",
                column: "AuthorPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ElderNotes_OrganizationId",
                table: "ElderNotes",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_ElderNotes_OrganizationId_MeetingOn",
                table: "ElderNotes",
                columns: new[] { "OrganizationId", "MeetingOn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ElderNotes");

            migrationBuilder.DropColumn(
                name: "ClaimedPersonId",
                table: "JoinRequests");
        }
    }
}
