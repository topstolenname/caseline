using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caseline.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class EncryptConfidentialFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Narrative",
                table: "Complaints",
                type: "nvarchar(max)",
                maxLength: 16043,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "ContactPhone",
                table: "Complaints",
                type: "nvarchar(123)",
                maxLength: 123,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ContactEmail",
                table: "Complaints",
                type: "nvarchar(1059)",
                maxLength: 1059,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(254)",
                oldMaxLength: 254,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ComplainantName",
                table: "Complaints",
                type: "nvarchar(443)",
                maxLength: 443,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Text",
                table: "CaseNotes",
                type: "nvarchar(max)",
                maxLength: 16043,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "Details",
                schema: "audit",
                table: "AuditRecords",
                type: "nvarchar(2043)",
                maxLength: 2043,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Narrative",
                table: "Complaints",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldMaxLength: 16043);

            migrationBuilder.AlterColumn<string>(
                name: "ContactPhone",
                table: "Complaints",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(123)",
                oldMaxLength: 123,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ContactEmail",
                table: "Complaints",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1059)",
                oldMaxLength: 1059,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ComplainantName",
                table: "Complaints",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(443)",
                oldMaxLength: 443);

            migrationBuilder.AlterColumn<string>(
                name: "Text",
                table: "CaseNotes",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldMaxLength: 16043);

            migrationBuilder.AlterColumn<string>(
                name: "Details",
                schema: "audit",
                table: "AuditRecords",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2043)",
                oldMaxLength: 2043,
                oldNullable: true);
        }
    }
}
