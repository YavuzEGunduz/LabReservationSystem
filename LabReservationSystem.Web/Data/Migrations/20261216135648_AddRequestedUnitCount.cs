using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabReservationSystem.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRequestedUnitCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RequestedUnitCount",
                table: "Reservations",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "RequestedUnitCount",
                table: "RecurringReservationSeries",
                type: "int",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequestedUnitCount",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "RequestedUnitCount",
                table: "RecurringReservationSeries");
        }
    }
}
