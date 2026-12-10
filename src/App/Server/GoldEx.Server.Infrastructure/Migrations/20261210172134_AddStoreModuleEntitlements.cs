using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GoldEx.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreModuleEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AiEnabled",
                table: "Stores",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SmartTrayEnabled",
                table: "Stores",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "VitrineEnabled",
                table: "Stores",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Grandfather ordinary existing stores. New stores and private trials start without modules.
            migrationBuilder.Sql("""
                UPDATE [Stores]
                SET [AiEnabled] = 1, [SmartTrayEnabled] = 1, [VitrineEnabled] = 1
                WHERE LOWER([Slug]) <> N'demo' AND LOWER([Slug]) NOT LIKE N'trial-%';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiEnabled",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "SmartTrayEnabled",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "VitrineEnabled",
                table: "Stores");
        }
    }
}
