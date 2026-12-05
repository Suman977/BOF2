using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BOF2.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChatEventsPayoutAndOrderDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "delivered_at",
                table: "applications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "order_total",
                table: "applications",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_account_name",
                table: "applications",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_account_number",
                table: "applications",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_method",
                table: "applications",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attachment_name",
                table: "application_messages",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attachment_url",
                table: "application_messages",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "delivered_at",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "order_total",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "payout_account_name",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "payout_account_number",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "payout_method",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "attachment_name",
                table: "application_messages");

            migrationBuilder.DropColumn(
                name: "attachment_url",
                table: "application_messages");
        }
    }
}
