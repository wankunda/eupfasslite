using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Poste.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Plaintes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Texte",
                table: "Plaintes",
                newName: "Numero");

            migrationBuilder.RenameColumn(
                name: "ReponsePublique",
                table: "Plaintes",
                newName: "ReponseAuPlaignant");

            migrationBuilder.RenameColumn(
                name: "Objet",
                table: "Plaintes",
                newName: "Description");

            migrationBuilder.RenameColumn(
                name: "NumeroSuivi",
                table: "Plaintes",
                newName: "DateReception");

            migrationBuilder.RenameColumn(
                name: "DeposeeLe",
                table: "Plaintes",
                newName: "DateLimiteReponse");

            migrationBuilder.AddColumn<bool>(
                name: "Anonyme",
                table: "Plaintes",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Canal",
                table: "Plaintes",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Categorie",
                table: "Plaintes",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CodeSuiviEmpreinte",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPlaignant",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DateReponse",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Decision",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntiteLibre",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Gravite",
                table: "Plaintes",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "IdCreePar",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotifStatut",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomPlaignant",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Observations",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PlaignantSatisfait",
                table: "Plaintes",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "Plaintes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TypePlaignant",
                table: "Plaintes",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
                name: "Numero",
                table: "Plaintes",
                newName: "Texte");

            migrationBuilder.RenameColumn(
                name: "Description",
                table: "Plaintes",
                newName: "Objet");

            migrationBuilder.RenameColumn(
                name: "DateReception",
                table: "Plaintes",
                newName: "NumeroSuivi");

            migrationBuilder.RenameColumn(
                name: "DateLimiteReponse",
                table: "Plaintes",
                newName: "DeposeeLe");
        }
    }
}
