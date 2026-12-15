using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class FacturesEtape1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Numero",
                table: "Dossiers",
                newName: "NumDossier");

            migrationBuilder.RenameColumn(
                name: "MontantTp",
                table: "Dossiers",
                newName: "Tp");

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDeclaration",
                table: "Factures",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "DateValidation",
                table: "Factures",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateVerification",
                table: "Factures",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FondsEquiteFige",
                table: "Factures",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mdh",
                table: "Factures",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomVerificateur",
                table: "Factures",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferencePaiement",
                table: "Factures",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TauxFondsEquiteFige",
                table: "Factures",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalValideFige",
                table: "Factures",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDecision",
                table: "Dossiers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateEntree",
                table: "Dossiers",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "DateSortie",
                table: "Dossiers",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "IdDecideur",
                table: "Dossiers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Indigence",
                table: "Dossiers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MedecinCertificateur",
                table: "Dossiers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Observation",
                table: "Dossiers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provenance",
                table: "Dossiers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Reference",
                table: "Dossiers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TmContractuel",
                table: "Dossiers",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TmPaye",
                table: "Dossiers",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "Urgence",
                table: "Dossiers",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DateDeclaration",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "DateValidation",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "DateVerification",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "FondsEquiteFige",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "Mdh",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "NomVerificateur",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "ReferencePaiement",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "TauxFondsEquiteFige",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "TotalValideFige",
                table: "Factures");

            migrationBuilder.DropColumn(
                name: "DateDecision",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "DateEntree",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "DateSortie",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "IdDecideur",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "Indigence",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "MedecinCertificateur",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "Observation",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "Provenance",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "Reference",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "TmContractuel",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "TmPaye",
                table: "Dossiers");

            migrationBuilder.DropColumn(
                name: "Urgence",
                table: "Dossiers");

            migrationBuilder.RenameColumn(
                name: "Tp",
                table: "Dossiers",
                newName: "MontantTp");

            migrationBuilder.RenameColumn(
                name: "NumDossier",
                table: "Dossiers",
                newName: "Numero");
        }
    }
}
