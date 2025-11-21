using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ValidusWeb.Migrations
{
    /// <inheritdoc />
    public partial class AddExportStatusAndIsDeletedToExportLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExportStatus",
                schema: "dbo",
                table: "ExportLogs",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "Completed");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                schema: "dbo",
                table: "ExportLogs",
                type: "bit",
                nullable: false,
                defaultValue: false);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExportStatus",
                schema: "dbo",
                table: "ExportLogs");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                schema: "dbo",
                table: "ExportLogs");
        }
    }
}
