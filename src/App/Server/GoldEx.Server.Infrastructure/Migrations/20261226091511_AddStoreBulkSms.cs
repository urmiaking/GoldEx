using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GoldEx.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreBulkSms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BulkSmsEnabled",
                table: "Stores",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BulkSmsMobile",
                table: "Customers",
                type: "varchar(11)",
                unicode: false,
                maxLength: 11,
                nullable: true,
                computedColumnSql: "CONVERT(varchar(11), CASE WHEN ((LEN(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''))=11 AND LEFT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''),2)='09') OR (LEN(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''))=13 AND LEFT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''),4)='+989') OR (LEN(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''))=14 AND LEFT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''),5)='00989') OR (LEN(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''))=12 AND LEFT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''),3)='989') OR (LEN(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''))=10 AND LEFT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''),1)='9')) AND RIGHT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''),10) COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%' THEN '0'+RIGHT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789'),N' ',N''),N'-',N''),N'(',N''),N')',N''),N' ',N''),N'‌',N''),10) END)",
                stored: true);

            migrationBuilder.CreateTable(
                name: "BulkSmsCampaigns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(670)", maxLength: 670, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulkSmsCampaigns", x => x.Id);
                    table.UniqueConstraint("AK_BulkSmsCampaigns_StoreId_Id", x => new { x.StoreId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "BulkSmsRecipients",
                columns: table => new
                {
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mobile = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    StoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Outcome = table.Column<int>(type: "int", nullable: false),
                    ProviderId = table.Column<int>(type: "int", nullable: true),
                    PackId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulkSmsRecipients", x => new { x.CampaignId, x.Mobile });
                    table.ForeignKey(
                        name: "FK_BulkSmsRecipients_BulkSmsCampaigns_StoreId_CampaignId",
                        columns: x => new { x.StoreId, x.CampaignId },
                        principalTable: "BulkSmsCampaigns",
                        principalColumns: new[] { "StoreId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_StoreId_BulkSmsMobile",
                table: "Customers",
                columns: new[] { "StoreId", "BulkSmsMobile" });

            migrationBuilder.CreateIndex(
                name: "IX_BulkSmsCampaigns_StoreId_CreatedBy_RequestId",
                table: "BulkSmsCampaigns",
                columns: new[] { "StoreId", "CreatedBy", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BulkSmsCampaigns_StoreId_CreatedUtc",
                table: "BulkSmsCampaigns",
                columns: new[] { "StoreId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BulkSmsRecipients_StoreId_CampaignId_Outcome",
                table: "BulkSmsRecipients",
                columns: new[] { "StoreId", "CampaignId", "Outcome" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BulkSmsRecipients");

            migrationBuilder.DropTable(
                name: "BulkSmsCampaigns");

            migrationBuilder.DropIndex(
                name: "IX_Customers_StoreId_BulkSmsMobile",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "BulkSmsMobile",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "BulkSmsEnabled",
                table: "Stores");
        }
    }
}
