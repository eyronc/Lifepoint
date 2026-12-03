using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lifepoint.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPatientReadyAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PatientReadyAt",
                table: "Appointments",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PatientReadyAt",
                table: "Appointments");
        }
    }
}
