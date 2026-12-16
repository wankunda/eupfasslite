using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class PresencePointages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Arrivee",
                table: "Pointages");

            migrationBuilder.DropColumn(
                name: "Depart",
                table: "Pointages");

            migrationBuilder.AddColumn<DateTime>(
                name: "HeurePoste",
                table: "Pointages",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "IdSaisiPar",
                table: "Pointages",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "NomSaisiPar",
                table: "Pointages",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Observation",
                table: "Pointages",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecuLe",
                table: "Pointages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Pointages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Pointages_IdAgent_Jour",
                table: "Pointages",
                columns: new[] { "IdAgent", "Jour" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Pointages_IdAgent_Jour",
                table: "Pointages");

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
                name: "Observation",
                table: "Pointages");

            migrationBuilder.DropColumn(
                name: "RecuLe",
                table: "Pointages");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Pointages");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "Arrivee",
                table: "Pointages",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "Depart",
                table: "Pointages",
                type: "time",
                nullable: true);
        }
    }
}
