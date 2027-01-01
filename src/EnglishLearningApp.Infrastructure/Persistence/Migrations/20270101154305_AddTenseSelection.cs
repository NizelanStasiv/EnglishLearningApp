using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishLearningApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenseSelection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SelectedTensesJson",
                table: "LearningProfile",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "TenseMode",
                table: "LearningProfile",
                type: "TEXT",
                nullable: false,
                defaultValue: "ModelChoice");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SelectedTensesJson",
                table: "LearningProfile");

            migrationBuilder.DropColumn(
                name: "TenseMode",
                table: "LearningProfile");
        }
    }
}
