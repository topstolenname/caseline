using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caseline.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class CaseRevision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Revision",
                table: "Cases",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Existing cases: one revision per history entry.
            migrationBuilder.Sql("UPDATE c SET Revision = (SELECT COUNT(*) FROM dbo.CaseEvents e WHERE e.CaseId = c.Id) FROM dbo.Cases c;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Revision",
                table: "Cases");
        }
    }
}
