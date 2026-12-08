using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EasyMenu.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSpacesAndReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "spaces",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    establishment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    photo_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    capacity = table.Column<int>(type: "integer", nullable: false),
                    price_cents = table.Column<long>(type: "bigint", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    weekdays_mask = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_spaces", x => x.id);
                    table.UniqueConstraint("ak_spaces_establishment_id_id", x => new { x.establishment_id, x.id });
                    table.CheckConstraint("ck_spaces_capacity", "capacity BETWEEN 1 AND 500");
                    table.CheckConstraint("ck_spaces_price_cents", "price_cents >= 0");
                    table.CheckConstraint("ck_spaces_weekdays_mask", "weekdays_mask BETWEEN 1 AND 127");
                    table.ForeignKey(
                        name: "fk_spaces_establishments_establishment_id",
                        column: x => x.establishment_id,
                        principalTable: "establishments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    establishment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    space_id = table.Column<Guid>(type: "uuid", nullable: false),
                    public_token = table.Column<string>(type: "character(43)", fixedLength: true, maxLength: 43, nullable: false),
                    code = table.Column<string>(type: "character(6)", fixedLength: true, maxLength: 6, nullable: false),
                    reservation_date = table.Column<DateOnly>(type: "date", nullable: false),
                    party_size = table.Column<int>(type: "integer", nullable: false),
                    customer_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    customer_phone = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    space_name_snapshot = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    price_cents = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    payment_transaction_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    refunded_cents = table.Column<long>(type: "bigint", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reservations", x => x.id);
                    table.ForeignKey(
                        name: "fk_reservations_establishments_establishment_id",
                        column: x => x.establishment_id,
                        principalTable: "establishments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reservations_spaces_establishment_id_space_id",
                        columns: x => new { x.establishment_id, x.space_id },
                        principalTable: "spaces",
                        principalColumns: new[] { "establishment_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reservations_establishment_id_reservation_date_created_at",
                table: "reservations",
                columns: new[] { "establishment_id", "reservation_date", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reservations_establishment_id_space_id",
                table: "reservations",
                columns: new[] { "establishment_id", "space_id" });

            migrationBuilder.CreateIndex(
                name: "ux_reservations_establishment_code",
                table: "reservations",
                columns: new[] { "establishment_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_reservations_public_token",
                table: "reservations",
                column: "public_token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_reservations_space_date_confirmed",
                table: "reservations",
                columns: new[] { "space_id", "reservation_date" },
                unique: true,
                filter: "status = 'confirmed'");

            migrationBuilder.CreateIndex(
                name: "ix_spaces_establishment_id_deleted_at",
                table: "spaces",
                columns: new[] { "establishment_id", "deleted_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reservations");

            migrationBuilder.DropTable(
                name: "spaces");
        }
    }
}
