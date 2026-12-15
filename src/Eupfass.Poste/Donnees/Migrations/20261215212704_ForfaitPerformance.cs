using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Poste.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class ForfaitPerformance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PeriodeEvaluation",
                table: "Contrats",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TypeContrat",
                table: "Contrats",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "MoisApplication",
                table: "Avenants",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EvaluationsPerformance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdContrat = table.Column<Guid>(type: "TEXT", nullable: false),
                    PeriodeDebut = table.Column<string>(type: "TEXT", nullable: false),
                    PeriodeFin = table.Column<string>(type: "TEXT", nullable: false),
                    Score = table.Column<decimal>(type: "TEXT", nullable: false),
                    PourcentagePaye = table.Column<decimal>(type: "TEXT", nullable: false),
                    MontantEcheances = table.Column<decimal>(type: "TEXT", nullable: false),
                    MontantDu = table.Column<decimal>(type: "TEXT", nullable: false),
                    Incomplete = table.Column<bool>(type: "INTEGER", nullable: false),
                    Observation = table.Column<string>(type: "TEXT", nullable: true),
                    IdConfirmePar = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConfirmeLe = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationsPerformance", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Indicateurs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdProjet = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Libelle = table.Column<string>(type: "TEXT", nullable: false),
                    ModeSaisie = table.Column<int>(type: "INTEGER", nullable: false),
                    Cible = table.Column<decimal>(type: "TEXT", nullable: true),
                    ComptePerformance = table.Column<bool>(type: "INTEGER", nullable: false),
                    EstActif = table.Column<bool>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Indicateurs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaiementsMensualites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdContrat = table.Column<Guid>(type: "TEXT", nullable: false),
                    Periode = table.Column<string>(type: "TEXT", nullable: false),
                    Montant = table.Column<decimal>(type: "TEXT", nullable: false),
                    DatePaiement = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Reference = table.Column<string>(type: "TEXT", nullable: true),
                    IdSaisiPar = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaiementsMensualites", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaliersPerformance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdProjet = table.Column<Guid>(type: "TEXT", nullable: false),
                    DepuisPourcent = table.Column<decimal>(type: "TEXT", nullable: false),
                    PourcentagePaye = table.Column<decimal>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaliersPerformance", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ValeursIndicateurs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdStructure = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdIndicateur = table.Column<Guid>(type: "TEXT", nullable: false),
                    Periode = table.Column<string>(type: "TEXT", nullable: false),
                    Nature = table.Column<int>(type: "INTEGER", nullable: false),
                    Valeur = table.Column<decimal>(type: "TEXT", nullable: true),
                    IdSaisiPar = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ValeursIndicateurs", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EvaluationsPerformance");

            migrationBuilder.DropTable(
                name: "Indicateurs");

            migrationBuilder.DropTable(
                name: "PaiementsMensualites");

            migrationBuilder.DropTable(
                name: "PaliersPerformance");

            migrationBuilder.DropTable(
                name: "ValeursIndicateurs");

            migrationBuilder.DropColumn(
                name: "PeriodeEvaluation",
                table: "Contrats");

            migrationBuilder.DropColumn(
                name: "TypeContrat",
                table: "Contrats");

            migrationBuilder.DropColumn(
                name: "MoisApplication",
                table: "Avenants");
        }
    }
}
