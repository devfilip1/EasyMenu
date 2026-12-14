using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EasyMenu.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationGuestList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "guest_list_enabled",
                table: "spaces",
                type: "boolean",
                nullable: false,
                defaultValue: true); // existing spaces ask for the guest list, like new ones

            migrationBuilder.AlterColumn<int>(
                name: "party_size",
                table: "reservations",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<List<string>>(
                name: "guests",
                table: "reservations",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'"); // existing reservations have no guests
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "guest_list_enabled",
                table: "spaces");

            migrationBuilder.DropColumn(
                name: "guests",
                table: "reservations");

            migrationBuilder.AlterColumn<int>(
                name: "party_size",
                table: "reservations",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
