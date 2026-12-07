using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SenCloud.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddGitUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GitUrl",
                table: "Apps",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GitUrl",
                table: "Apps");
        }
    }
}
