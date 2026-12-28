using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CARMS.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAgeBracketToChild : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "ResidenceLgus",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AgeBracketId",
                table: "Children",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "AgeBrackets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Children_AgeBracketId",
                table: "Children",
                column: "AgeBracketId");

            migrationBuilder.AddForeignKey(
                name: "FK_Children_AgeBrackets_AgeBracketId",
                table: "Children",
                column: "AgeBracketId",
                principalTable: "AgeBrackets",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Children_AgeBrackets_AgeBracketId",
                table: "Children");

            migrationBuilder.DropIndex(
                name: "IX_Children_AgeBracketId",
                table: "Children");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "ResidenceLgus");

            migrationBuilder.DropColumn(
                name: "AgeBracketId",
                table: "Children");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "AgeBrackets");
        }
    }
}
