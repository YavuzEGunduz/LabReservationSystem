using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabReservationSystem.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBuildingStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BuildingId",
                table: "Laboratories",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Building",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Building", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Laboratories_BuildingId",
                table: "Laboratories",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_Building_Code",
                table: "Building",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Laboratories_Building_BuildingId",
                table: "Laboratories",
                column: "BuildingId",
                principalTable: "Building",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Laboratories_Building_BuildingId",
                table: "Laboratories");

            migrationBuilder.DropTable(
                name: "Building");

            migrationBuilder.DropIndex(
                name: "IX_Laboratories_BuildingId",
                table: "Laboratories");

            migrationBuilder.DropColumn(
                name: "BuildingId",
                table: "Laboratories");
        }
    }
}
