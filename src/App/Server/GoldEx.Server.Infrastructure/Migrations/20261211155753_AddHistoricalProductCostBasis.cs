using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GoldEx.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHistoricalProductCostBasis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "WeightUnitAtTransaction",
                table: "InvoiceProductItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcquisitionBasePriceUnitId",
                table: "InventoryStocks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AcquisitionGramPrice",
                table: "InventoryStocks",
                type: "decimal(36,10)",
                precision: 36,
                scale: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AcquisitionWeightUnit",
                table: "InventoryStocks",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WeightUnitAtTransaction",
                table: "InvoiceProductItems");

            migrationBuilder.DropColumn(
                name: "AcquisitionBasePriceUnitId",
                table: "InventoryStocks");

            migrationBuilder.DropColumn(
                name: "AcquisitionGramPrice",
                table: "InventoryStocks");

            migrationBuilder.DropColumn(
                name: "AcquisitionWeightUnit",
                table: "InventoryStocks");
        }
    }
}
