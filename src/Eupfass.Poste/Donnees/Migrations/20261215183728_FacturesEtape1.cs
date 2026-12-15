using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Poste.Donnees.Migrations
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
                newName: "Tp");

            migrationBuilder.RenameColumn(
                name: "MontantTp",
                table: "Dossiers",
                newName: "TmPaye");

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDeclaration",
                table: "Factures",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "DateValidation",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateVerification",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FondsEquiteFige",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mdh",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomVerificateur",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferencePaiement",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TauxFondsEquiteFige",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalValideFige",
                table: "Factures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDecision",
                table: "Dossiers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateEntree",
                table: "Dossiers",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "DateSortie",
                table: "Dossiers",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "IdDecideur",
                table: "Dossiers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Indigence",
                table: "Dossiers",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MedecinCertificateur",
                table: "Dossiers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumDossier",
                table: "Dossiers",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Observation",
                table: "Dossiers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provenance",
                table: "Dossiers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Reference",
                table: "Dossiers",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TmContractuel",
                table: "Dossiers",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "Urgence",
                table: "Dossiers",
                type: "INTEGER",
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
                name: "NumDossier",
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
                name: "Urgence",
                table: "Dossiers");

            migrationBuilder.RenameColumn(
                name: "Tp",
                table: "Dossiers",
                newName: "Numero");

            migrationBuilder.RenameColumn(
                name: "TmPaye",
                table: "Dossiers",
                newName: "MontantTp");
        }
    }
}
