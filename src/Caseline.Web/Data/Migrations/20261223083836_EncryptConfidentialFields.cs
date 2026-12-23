using System;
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

        /// <summary>
        /// Refused. The older columns are too short for encrypted values, and the
        /// older version of the app could not read them (D-033).
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException(
                "The encryption migration cannot be undone: the older version cannot read encrypted data. "
                + "Restore the backup taken before the upgrade instead.");
    }
}
