using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApi.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLogIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_AuditLogok_Idobelyeg",
                table: "AuditLogok",
                column: "Idobelyeg");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogok_Muvelet_Idobelyeg",
                table: "AuditLogok",
                columns: new[] { "Muvelet", "Idobelyeg" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditLogok_Idobelyeg",
                table: "AuditLogok");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogok_Muvelet_Idobelyeg",
                table: "AuditLogok");
        }
    }
}