using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApi.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueIndexesAndCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Termek_Teremszam",
                table: "Termek",
                column: "Teremszam",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Felhasznalok_Email",
                table: "Felhasznalok",
                column: "Email",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Termek_Ferohely_Pozitiv",
                table: "Termek",
                sql: "\"Ferohely\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_KarbantartasiIdosavok_Idoszak_Ervenyes",
                table: "KarbantartasiIdosavok",
                sql: "\"ZaroIdo\" > \"KezdoIdo\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Foglalasok_Idoszak_Ervenyes",
                table: "Foglalasok",
                sql: "\"ZaroIdo\" > \"KezdoIdo\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Foglalasok_Idoszak_Ervenyes",
                table: "Foglalasok");

            migrationBuilder.DropCheckConstraint(
                name: "CK_KarbantartasiIdosavok_Idoszak_Ervenyes",
                table: "KarbantartasiIdosavok");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Termek_Ferohely_Pozitiv",
                table: "Termek");

            migrationBuilder.DropIndex(
                name: "IX_Termek_Teremszam",
                table: "Termek");

            migrationBuilder.DropIndex(
                name: "IX_Felhasznalok_Email",
                table: "Felhasznalok");
        }
    }
}