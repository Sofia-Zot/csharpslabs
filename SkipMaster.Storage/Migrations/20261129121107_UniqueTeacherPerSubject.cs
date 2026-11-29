using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkipMaster.Storage.Migrations
{
    /// <inheritdoc />
    public partial class UniqueTeacherPerSubject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_teacher_rules_SessionId",
                table: "teacher_rules");

            migrationBuilder.CreateIndex(
                name: "IX_teacher_rules_SessionId_Subject",
                table: "teacher_rules",
                columns: new[] { "SessionId", "Subject" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_teacher_rules_SessionId_Subject",
                table: "teacher_rules");

            migrationBuilder.CreateIndex(
                name: "IX_teacher_rules_SessionId",
                table: "teacher_rules",
                column: "SessionId");
        }
    }
}
