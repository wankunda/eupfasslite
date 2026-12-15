using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Plaintes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeposeeLe",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "NumeroSuivi",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Objet",
                table: "Plaintes");

            migrationBuilder.RenameColumn(
                name: "Texte",
                table: "Plaintes",
                newName: "Description");

            migrationBuilder.RenameColumn(
                name: "ReponsePublique",
                table: "Plaintes",
                newName: "ReponseAuPlaignant");

            migrationBuilder.AddColumn<bool>(
                name: "Anonyme",
                table: "Plaintes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Canal",
                table: "Plaintes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Categorie",
                table: "Plaintes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CodeSuiviEmpreinte",
                table: "Plaintes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPlaignant",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DateLimiteReponse",
                table: "Plaintes",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "DateReception",
                table: "Plaintes",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "DateReponse",
                table: "Plaintes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Decision",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntiteLibre",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Gravite",
                table: "Plaintes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "IdCreePar",
                table: "Plaintes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotifStatut",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomPlaignant",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Numero",
                table: "Plaintes",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Observations",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PlaignantSatisfait",
                table: "Plaintes",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TypePlaignant",
                table: "Plaintes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Plaintes_Numero",
                table: "Plaintes",
                column: "Numero",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Plaintes_Numero",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Anonyme",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Canal",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Categorie",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "CodeSuiviEmpreinte",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "ContactPlaignant",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "DateLimiteReponse",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "DateReception",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "DateReponse",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Decision",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "EntiteLibre",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Gravite",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "IdCreePar",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "MotifStatut",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "NomPlaignant",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Numero",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Observations",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "PlaignantSatisfait",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "Province",
                table: "Plaintes");

            migrationBuilder.DropColumn(
                name: "TypePlaignant",
                table: "Plaintes");

            migrationBuilder.RenameColumn(
                name: "ReponseAuPlaignant",
                table: "Plaintes",
                newName: "ReponsePublique");

            migrationBuilder.RenameColumn(
                name: "Description",
                table: "Plaintes",
                newName: "Texte");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeposeeLe",
                table: "Plaintes",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "NumeroSuivi",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Objet",
                table: "Plaintes",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }
    }
}
