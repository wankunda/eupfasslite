using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class FicheAgentSuite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Adresse",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateEngagement",
                table: "Agents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateNaissance",
                table: "Agents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EtatCivil",
                table: "Agents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpirationPieceIdentite",
                table: "Agents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Grade",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LieuNaissance",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Matricule",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Nationalite",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Nom",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomConjoint",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroPieceIdentite",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Postnom",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Prenom",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Sexe",
                table: "Agents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Telephone",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TypePieceIdentite",
                table: "Agents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "UrgenceLien",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UrgenceNom",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UrgenceTelephone",
                table: "Agents",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Adresse",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "DateEngagement",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "DateNaissance",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "EtatCivil",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "ExpirationPieceIdentite",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Grade",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "LieuNaissance",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Matricule",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Nationalite",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Nom",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "NomConjoint",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "NumeroPieceIdentite",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Postnom",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Prenom",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Sexe",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "Telephone",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "TypePieceIdentite",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "UrgenceLien",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "UrgenceNom",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "UrgenceTelephone",
                table: "Agents");
        }
    }
}
