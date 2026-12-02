using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCardLimitObservationProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AvailableCreditLimitConfirmedAtUtc",
                table: "CardAccount",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AvailableCreditLimitCurrencyCode",
                table: "CardAccount",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AvailableCreditLimitObservationId",
                table: "CardAccount",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TotalCreditLimitConfirmedAtUtc",
                table: "CardAccount",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TotalCreditLimitCurrencyCode",
                table: "CardAccount",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TotalCreditLimitObservationId",
                table: "CardAccount",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvailableCreditLimitConfirmedAtUtc",
                table: "CardAccount");

            migrationBuilder.DropColumn(
                name: "AvailableCreditLimitCurrencyCode",
                table: "CardAccount");

            migrationBuilder.DropColumn(
                name: "AvailableCreditLimitObservationId",
                table: "CardAccount");

            migrationBuilder.DropColumn(
                name: "TotalCreditLimitConfirmedAtUtc",
                table: "CardAccount");

            migrationBuilder.DropColumn(
                name: "TotalCreditLimitCurrencyCode",
                table: "CardAccount");

            migrationBuilder.DropColumn(
                name: "TotalCreditLimitObservationId",
                table: "CardAccount");
        }
    }
}
