using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChRM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChatMentionsAndUnread : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "BibleChatSeenAt",
                table: "People",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChatSeenAt",
                table: "People",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RolesCheckedAt",
                table: "People",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mentions",
                table: "ChatMessages",
                type: "varchar(4000)",
                maxLength: 4000,
                nullable: true,
                collation: "utf8mb4_0900_bin");

            // Zprávy napsané před touhle verzí nikomu nesvítí jako nové.
            migrationBuilder.Sql("UPDATE `People` SET `ChatSeenAt` = UTC_TIMESTAMP(6), `BibleChatSeenAt` = UTC_TIMESTAMP(6);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BibleChatSeenAt",
                table: "People");

            migrationBuilder.DropColumn(
                name: "ChatSeenAt",
                table: "People");

            migrationBuilder.DropColumn(
                name: "RolesCheckedAt",
                table: "People");

            migrationBuilder.DropColumn(
                name: "Mentions",
                table: "ChatMessages");
        }
    }
}
