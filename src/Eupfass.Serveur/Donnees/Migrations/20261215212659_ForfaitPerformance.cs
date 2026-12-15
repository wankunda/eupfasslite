using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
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
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TypeContrat",
                table: "Contrats",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "MoisApplication",
                table: "Avenants",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EvaluationsPerformance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdContrat = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodeDebut = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PeriodeFin = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PourcentagePaye = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MontantEcheances = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MontantDu = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Incomplete = table.Column<bool>(type: "bit", nullable: false),
                    Observation = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IdConfirmePar = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConfirmeLe = table.Column<DateOnly>(type: "date", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationsPerformance", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Indicateurs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdProjet = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Libelle = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ModeSaisie = table.Column<int>(type: "int", nullable: false),
                    Cible = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ComptePerformance = table.Column<bool>(type: "bit", nullable: false),
                    EstActif = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Indicateurs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaiementsMensualites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdContrat = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Periode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Montant = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DatePaiement = table.Column<DateOnly>(type: "date", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IdSaisiPar = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaiementsMensualites", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaliersPerformance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdProjet = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepuisPourcent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PourcentagePaye = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaliersPerformance", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ValeursIndicateurs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdStructure = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdIndicateur = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Periode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Nature = table.Column<int>(type: "int", nullable: false),
                    Valeur = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    IdSaisiPar = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ValeursIndicateurs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationsPerformance_Version",
                table: "EvaluationsPerformance",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_Indicateurs_Version",
                table: "Indicateurs",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_PaiementsMensualites_Version",
                table: "PaiementsMensualites",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_PaliersPerformance_Version",
                table: "PaliersPerformance",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_ValeursIndicateurs_Version",
                table: "ValeursIndicateurs",
                column: "Version");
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
