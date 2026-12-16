using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class HistoriqueSite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StatContrats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Projet = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Structure = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Valeur = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Monnaie = table.Column<int>(type: "int", nullable: false),
                    DateDebut = table.Column<DateOnly>(type: "date", nullable: false),
                    DateFin = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatContrats", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StatImports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IdCompte = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NomCompte = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NomFichier = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    NombreLignes = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatImports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StatMissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Projet = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Structure = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    TypeStructure = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ZoneSante = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DateDebut = table.Column<DateOnly>(type: "date", nullable: false),
                    DateFin = table.Column<DateOnly>(type: "date", nullable: false),
                    DossiersDeclares = table.Column<int>(type: "int", nullable: false),
                    DossiersValides = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatMissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StatPaiements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Projet = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Structure = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Mois = table.Column<DateOnly>(type: "date", nullable: false),
                    Monnaie = table.Column<int>(type: "int", nullable: false),
                    MontantDeclare = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MontantValide = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatPaiements", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StatProjets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Designation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Sigle = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Bailleur = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DateDebut = table.Column<DateOnly>(type: "date", nullable: true),
                    DateFin = table.Column<DateOnly>(type: "date", nullable: true),
                    Budget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Execution = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Ineligibles = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    BudgetTexte = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ExecutionTexte = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IneligiblesTexte = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Monnaie = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatProjets", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StatContrats");

            migrationBuilder.DropTable(
                name: "StatImports");

            migrationBuilder.DropTable(
                name: "StatMissions");

            migrationBuilder.DropTable(
                name: "StatPaiements");

            migrationBuilder.DropTable(
                name: "StatProjets");
        }
    }
}
