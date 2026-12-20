using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabReservationSystem.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationalImprovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ExcuseStatus",
                table: "Reservations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExcuseSubmittedAt",
                table: "Reservations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExcuseText",
                table: "Reservations",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReminderSentAt",
                table: "Reservations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LateCancellationPenalty",
                table: "PrioritySettings",
                type: "int",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "ClosingTime",
                table: "Equipment",
                type: "time",
                nullable: false,
                defaultValue: new TimeSpan(20, 0, 0));

            migrationBuilder.AddColumn<TimeSpan>(
                name: "OpeningTime",
                table: "Equipment",
                type: "time",
                nullable: false,
                defaultValue: new TimeSpan(8, 0, 0));

            migrationBuilder.AddColumn<int>(
                name: "LateCancellationCount",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UserEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RecordName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs",
                column: "CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "ExcuseStatus",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ExcuseSubmittedAt",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ExcuseText",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ReminderSentAt",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "LateCancellationPenalty",
                table: "PrioritySettings");

            migrationBuilder.DropColumn(
                name: "ClosingTime",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "OpeningTime",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "LateCancellationCount",
                table: "AspNetUsers");
        }
    }
}
