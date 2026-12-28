using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itaihr.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogValidity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "Trainings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "Trainings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "Trainings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "Trainings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "Software",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "Software",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "Software",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "Software",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "ServiceProviders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "ServiceProviders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "ServiceProviders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "ServiceProviders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "Projects",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "Projects",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "Projects",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "Projects",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "News",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "News",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "News",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "News",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "Jobs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "Jobs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "Jobs",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "Jobs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "Events",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "Events",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "Events",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "Events",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "AiTools",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LinkCheckedAt",
                table: "AiTools",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkFailures",
                table: "AiTools",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValidUntil",
                table: "AiTools",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "Software");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "Software");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "Software");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "Software");

            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "ServiceProviders");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "ServiceProviders");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "ServiceProviders");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "ServiceProviders");

            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "News");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "News");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "News");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "News");

            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "ArchiveReason",
                table: "AiTools");

            migrationBuilder.DropColumn(
                name: "LinkCheckedAt",
                table: "AiTools");

            migrationBuilder.DropColumn(
                name: "LinkFailures",
                table: "AiTools");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "AiTools");
        }
    }
}
