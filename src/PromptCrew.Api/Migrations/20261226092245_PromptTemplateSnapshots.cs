using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromptCrew.Api.Migrations
{
    /// <inheritdoc />
    public partial class PromptTemplateSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TemplateSnapshotJson",
                table: "Rounds",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TemplateSnapshotJson",
                table: "Rounds");
        }
    }
}
