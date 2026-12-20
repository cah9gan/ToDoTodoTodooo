using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TimeManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class OccurrenceRescheduleAndSkip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "task_occurrence_overrides",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.AddColumn<bool>(
                name: "IsSkipped",
                table: "task_occurrence_overrides",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RescheduledEndAtUtc",
                table: "task_occurrence_overrides",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RescheduledStartAtUtc",
                table: "task_occurrence_overrides",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RescheduledStartDate",
                table: "task_occurrence_overrides",
                type: "date",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_task_occurrence_overrides_TaskItemId_RescheduledStartDate",
                table: "task_occurrence_overrides",
                columns: new[] { "TaskItemId", "RescheduledStartDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_task_occurrence_overrides_TaskItemId_RescheduledStartDate",
                table: "task_occurrence_overrides");

            migrationBuilder.DropColumn(
                name: "IsSkipped",
                table: "task_occurrence_overrides");

            migrationBuilder.DropColumn(
                name: "RescheduledEndAtUtc",
                table: "task_occurrence_overrides");

            migrationBuilder.DropColumn(
                name: "RescheduledStartAtUtc",
                table: "task_occurrence_overrides");

            migrationBuilder.DropColumn(
                name: "RescheduledStartDate",
                table: "task_occurrence_overrides");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "task_occurrence_overrides",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);
        }
    }
}
