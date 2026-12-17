using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabReservationSystem.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemCancellationCompensation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CompensationSourceReservationId",
                table: "Reservations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSystemCancelled",
                table: "Reservations",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompensationSourceReservationId",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "IsSystemCancelled",
                table: "Reservations");
        }
    }
}
