using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itaihr.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddJobAgents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ImportSourceId",
                table: "Jobs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "Jobs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewJson",
                table: "Jobs",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "BoardToken",
                table: "ImportSources",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckMode",
                table: "ImportSources",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DiscoveredVia",
                table: "ImportSources",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmployerName",
                table: "ImportSources",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "JobsAccepted",
                table: "ImportSources",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "JobsChecked",
                table: "ImportSources",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "JobsRejected",
                table: "ImportSources",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "JobsSeen",
                table: "ImportSources",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "ImportSources",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ReliabilityJson",
                table: "ImportSources",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ReliabilityScore",
                table: "ImportSources",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SamplePercent",
                table: "ImportSources",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AgentQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Agent = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    Question = table.Column<string>(type: "TEXT", nullable: false),
                    ContextJson = table.Column<string>(type: "TEXT", nullable: false),
                    Answer = table.Column<string>(type: "TEXT", nullable: true),
                    AnsweredAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentQuestions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AgentRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    Agent = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    Fetched = table.Column<int>(type: "INTEGER", nullable: false),
                    Created = table.Column<int>(type: "INTEGER", nullable: false),
                    Reviewed = table.Column<int>(type: "INTEGER", nullable: false),
                    Flagged = table.Column<int>(type: "INTEGER", nullable: false),
                    EstimatedCostEur = table.Column<decimal>(type: "TEXT", precision: 12, scale: 6, nullable: false),
                    Message = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AgentSkills",
                columns: table => new
                {
                    Key = table.Column<string>(type: "TEXT", nullable: false),
                    Instructions = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentSkills", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "LlmUsages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Agent = table.Column<string>(type: "TEXT", nullable: false),
                    Model = table.Column<string>(type: "TEXT", nullable: false),
                    InputTokens = table.Column<int>(type: "INTEGER", nullable: false),
                    OutputTokens = table.Column<int>(type: "INTEGER", nullable: false),
                    EstimatedCostEur = table.Column<decimal>(type: "TEXT", precision: 12, scale: 6, nullable: false),
                    Ok = table.Column<bool>(type: "INTEGER", nullable: false),
                    Error = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmUsages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImportSources_Url",
                table: "ImportSources",
                column: "Url");

            migrationBuilder.CreateIndex(
                name: "IX_AgentQuestions_Status",
                table: "AgentQuestions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_AgentRuns_StartedAt",
                table: "AgentRuns",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsages_Agent_CreatedAt",
                table: "LlmUsages",
                columns: new[] { "Agent", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgentQuestions");

            migrationBuilder.DropTable(
                name: "AgentRuns");

            migrationBuilder.DropTable(
                name: "AgentSkills");

            migrationBuilder.DropTable(
                name: "LlmUsages");

            migrationBuilder.DropIndex(
                name: "IX_ImportSources_Url",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "ImportSourceId",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Region",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ReviewJson",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "BoardToken",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "CheckMode",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "DiscoveredVia",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "EmployerName",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "JobsAccepted",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "JobsChecked",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "JobsRejected",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "JobsSeen",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "Region",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "ReliabilityJson",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "ReliabilityScore",
                table: "ImportSources");

            migrationBuilder.DropColumn(
                name: "SamplePercent",
                table: "ImportSources");
        }
    }
}
