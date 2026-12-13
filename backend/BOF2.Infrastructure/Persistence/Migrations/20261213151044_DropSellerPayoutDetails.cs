using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BOF2.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropSellerPayoutDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "payout_account_name",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "payout_account_number",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "payout_method",
                table: "purchases");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "payout_account_name",
                table: "purchases",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_account_number",
                table: "purchases",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_method",
                table: "purchases",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);
        }
    }
}
