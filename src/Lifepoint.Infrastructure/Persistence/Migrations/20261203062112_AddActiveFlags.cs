using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lifepoint.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddActiveFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Specialties",
                type: "boolean",
                nullable: false,
                defaultValue: true); // existing rows stay active

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Doctors",
                type: "boolean",
                nullable: false,
                defaultValue: true); // existing rows stay active
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Specialties");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Doctors");
        }
    }
}
