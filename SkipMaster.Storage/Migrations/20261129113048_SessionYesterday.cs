using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkipMaster.Storage.Migrations
{
    /// <inheritdoc />
    public partial class SessionYesterday : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "YesterdayAsked",
                table: "semester_sessions",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "YesterdayAsked",
                table: "semester_sessions");
        }
    }
}
