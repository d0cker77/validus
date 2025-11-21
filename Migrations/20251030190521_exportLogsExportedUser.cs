using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ValidusWeb.Migrations
{
    /// <inheritdoc />
    public partial class exportLogsExportedUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExportedUser",
                schema: "dbo",
                table: "ExportLogs",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExportedUser",
                schema: "dbo",
                table: "ExportLogs");
        }
    }
}
