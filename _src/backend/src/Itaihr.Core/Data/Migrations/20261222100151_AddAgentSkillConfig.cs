using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itaihr.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAgentSkillConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConfigJson",
                table: "AgentSkills",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "Enabled",
                table: "AgentSkills",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfigJson",
                table: "AgentSkills");

            migrationBuilder.DropColumn(
                name: "Enabled",
                table: "AgentSkills");
        }
    }
}
