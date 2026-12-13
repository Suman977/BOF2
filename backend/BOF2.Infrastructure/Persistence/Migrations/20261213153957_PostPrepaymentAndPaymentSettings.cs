using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BOF2.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PostPrepaymentAndPaymentSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "fee_amount",
                table: "posts",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "payment_amount",
                table: "posts",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "payment_reject_reason",
                table: "posts",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "payment_reviewed_at",
                table: "posts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payment_status",
                table: "posts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "payment_submitted_at",
                table: "posts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_transaction_id",
                table: "posts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "payment_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    qr_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    account_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    instructions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment_settings", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_posts_payment_status",
                table: "posts",
                column: "payment_status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "payment_settings");

            migrationBuilder.DropIndex(
                name: "ix_posts_payment_status",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "fee_amount",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "payment_amount",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "payment_reject_reason",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "payment_reviewed_at",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "payment_status",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "payment_submitted_at",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "payment_transaction_id",
                table: "posts");
        }
    }
}
