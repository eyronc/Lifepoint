using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lifepoint.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrescriptionItemLine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Line",
                table: "PrescriptionItem",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Line",
                table: "PrescriptionItem");
        }
    }
}
