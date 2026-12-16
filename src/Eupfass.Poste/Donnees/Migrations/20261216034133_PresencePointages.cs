using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Poste.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class PresencePointages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Depart",
                table: "Pointages",
                newName: "RecuLe");

            migrationBuilder.RenameColumn(
                name: "Arrivee",
                table: "Pointages",
                newName: "Observation");

            migrationBuilder.AddColumn<DateTime>(
                name: "HeurePoste",
                table: "Pointages",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "IdSaisiPar",
                table: "Pointages",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "NomSaisiPar",
                table: "Pointages",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Pointages",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HeurePoste",
                table: "Pointages");

            migrationBuilder.DropColumn(
                name: "IdSaisiPar",
                table: "Pointages");

            migrationBuilder.DropColumn(
                name: "NomSaisiPar",
                table: "Pointages");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Pointages");

            migrationBuilder.RenameColumn(
                name: "RecuLe",
                table: "Pointages",
                newName: "Depart");

            migrationBuilder.RenameColumn(
                name: "Observation",
                table: "Pointages",
                newName: "Arrivee");
        }
    }
}
