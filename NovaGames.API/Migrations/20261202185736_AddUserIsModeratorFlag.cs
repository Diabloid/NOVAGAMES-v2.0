using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaGames.API.Migrations
{
    public partial class AddUserIsModeratorFlag : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsModerator",
                table: "Users",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            // Існуючі Moderator та SuperAdmin зберігають доступ до модерації; звичайним Admin права надаються окремо
            migrationBuilder.Sql("UPDATE Users SET IsModerator = 1 WHERE Role IN ('Moderator', 'SuperAdmin');");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsModerator",
                table: "Users");
        }
    }
}
