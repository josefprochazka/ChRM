using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ElderBoard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ElderCases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Subject = table.Column<string>(type: "longtext", nullable: false),
                    Responsible = table.Column<string>(type: "longtext", nullable: false),
                    Step1 = table.Column<string>(type: "longtext", nullable: false),
                    Step2 = table.Column<string>(type: "longtext", nullable: false),
                    Step3 = table.Column<string>(type: "longtext", nullable: false),
                    Note = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_0900_bin"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ImportKey = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_0900_bin"),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElderCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElderCases_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ElderMeetings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Date = table.Column<DateTime>(type: "date", nullable: false),
                    StartMinutes = table.Column<int>(type: "int", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElderMeetings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElderMeetings_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ElderTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Date = table.Column<DateTime>(type: "date", nullable: false),
                    Who = table.Column<string>(type: "longtext", nullable: false),
                    Text = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_0900_bin"),
                    Note = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_0900_bin"),
                    Done = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ImportKey = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_0900_bin"),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElderTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElderTasks_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ElderAgendaItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    MeetingId = table.Column<Guid>(type: "char(36)", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Topic = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true, collation: "utf8mb4_0900_bin"),
                    Who = table.Column<string>(type: "longtext", nullable: false),
                    Comment = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_0900_bin"),
                    Minutes = table.Column<int>(type: "int", nullable: true),
                    Done = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Decision = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_0900_bin"),
                    ImportKey = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_0900_bin"),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElderAgendaItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElderAgendaItems_ElderMeetings_MeetingId",
                        column: x => x.MeetingId,
                        principalTable: "ElderMeetings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ElderAgendaItems_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ElderAgendaItems_MeetingId",
                table: "ElderAgendaItems",
                column: "MeetingId");

            migrationBuilder.CreateIndex(
                name: "IX_ElderAgendaItems_OrganizationId",
                table: "ElderAgendaItems",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_ElderCases_OrganizationId",
                table: "ElderCases",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_ElderMeetings_OrganizationId",
                table: "ElderMeetings",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_ElderMeetings_OrganizationId_Date",
                table: "ElderMeetings",
                columns: new[] { "OrganizationId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElderTasks_OrganizationId",
                table: "ElderTasks",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_ElderTasks_OrganizationId_Date",
                table: "ElderTasks",
                columns: new[] { "OrganizationId", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ElderAgendaItems");

            migrationBuilder.DropTable(
                name: "ElderCases");

            migrationBuilder.DropTable(
                name: "ElderTasks");

            migrationBuilder.DropTable(
                name: "ElderMeetings");
        }
    }
}
