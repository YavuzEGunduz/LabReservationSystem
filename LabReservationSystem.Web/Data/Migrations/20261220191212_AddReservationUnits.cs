using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabReservationSystem.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReservationUnits",
                columns: table => new
                {
                    AssignedUnitsId = table.Column<int>(type: "int", nullable: false),
                    ReservationsId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservationUnits", x => new { x.AssignedUnitsId, x.ReservationsId });
                    table.ForeignKey(
                        name: "FK_ReservationUnits_EquipmentUnits_AssignedUnitsId",
                        column: x => x.AssignedUnitsId,
                        principalTable: "EquipmentUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReservationUnits_Reservations_ReservationsId",
                        column: x => x.ReservationsId,
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReservationUnits_ReservationsId",
                table: "ReservationUnits",
                column: "ReservationsId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReservationUnits");
        }
    }
}
