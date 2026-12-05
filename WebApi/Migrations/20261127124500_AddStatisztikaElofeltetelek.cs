using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApi.Migrations
{
    /// <inheritdoc />
    public partial class AddStatisztikaElofeltetelek : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FoglalasID",
                table: "KulcsMozgasok",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Hatarido",
                table: "KulcsMozgasok",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VisszavetelIdo",
                table: "KulcsMozgasok",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VisszavevoPortasID",
                table: "KulcsMozgasok",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_KulcsMozgasok_FoglalasID",
                table: "KulcsMozgasok",
                column: "FoglalasID");

            migrationBuilder.CreateIndex(
                name: "IX_KulcsMozgasok_VisszavevoPortasID",
                table: "KulcsMozgasok",
                column: "VisszavevoPortasID");

            migrationBuilder.AddForeignKey(
                name: "FK_KulcsMozgasok_Felhasznalok_VisszavevoPortasID",
                table: "KulcsMozgasok",
                column: "VisszavevoPortasID",
                principalTable: "Felhasznalok",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KulcsMozgasok_Foglalasok_FoglalasID",
                table: "KulcsMozgasok",
                column: "FoglalasID",
                principalTable: "Foglalasok",
                principalColumn: "FoglalasID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_KulcsMozgasok_Felhasznalok_VisszavevoPortasID",
                table: "KulcsMozgasok");

            migrationBuilder.DropForeignKey(
                name: "FK_KulcsMozgasok_Foglalasok_FoglalasID",
                table: "KulcsMozgasok");

            migrationBuilder.DropIndex(
                name: "IX_KulcsMozgasok_FoglalasID",
                table: "KulcsMozgasok");

            migrationBuilder.DropIndex(
                name: "IX_KulcsMozgasok_VisszavevoPortasID",
                table: "KulcsMozgasok");

            migrationBuilder.DropColumn(
                name: "FoglalasID",
                table: "KulcsMozgasok");

            migrationBuilder.DropColumn(
                name: "Hatarido",
                table: "KulcsMozgasok");

            migrationBuilder.DropColumn(
                name: "VisszavetelIdo",
                table: "KulcsMozgasok");

            migrationBuilder.DropColumn(
                name: "VisszavevoPortasID",
                table: "KulcsMozgasok");
        }
    }
}