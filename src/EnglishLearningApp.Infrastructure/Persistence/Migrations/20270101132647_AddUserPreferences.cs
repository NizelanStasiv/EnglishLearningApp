using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishLearningApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExplanationLanguage",
                table: "UserSettings",
                type: "TEXT",
                nullable: false,
                defaultValue: "Ukrainian");

            migrationBuilder.AddColumn<bool>(
                name: "StartModelOnLaunch",
                table: "UserSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Theme",
                table: "UserSettings",
                type: "TEXT",
                nullable: false,
                defaultValue: "System");

            migrationBuilder.AddColumn<bool>(
                name: "UseCpuOnly",
                table: "UserSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExplanationLanguage",
                table: "UserSettings");

            migrationBuilder.DropColumn(
                name: "StartModelOnLaunch",
                table: "UserSettings");

            migrationBuilder.DropColumn(
                name: "Theme",
                table: "UserSettings");

            migrationBuilder.DropColumn(
                name: "UseCpuOnly",
                table: "UserSettings");
        }
    }
}
