using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace kharkiv_weekend_routes_backend.Migrations
{
    /// <inheritdoc />
    public partial class UpdateRouteModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CreatedByUserId",
                table: "Routes",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Routes");
        }
    }
}
