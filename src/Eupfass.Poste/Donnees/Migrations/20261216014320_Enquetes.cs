using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Poste.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Enquetes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Enquetes");

            migrationBuilder.CreateTable(
                name: "Echantillons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdFacture = table.Column<Guid>(type: "TEXT", nullable: false),
                    NumFacture = table.Column<string>(type: "TEXT", nullable: false),
                    IdStructure = table.Column<Guid>(type: "TEXT", nullable: false),
                    Periode = table.Column<string>(type: "TEXT", nullable: false),
                    IdQuestionnaire = table.Column<Guid>(type: "TEXT", nullable: false),
                    NbEligibles = table.Column<int>(type: "INTEGER", nullable: false),
                    NbTires = table.Column<int>(type: "INTEGER", nullable: false),
                    Graine = table.Column<long>(type: "INTEGER", nullable: false),
                    Algorithme = table.Column<string>(type: "TEXT", nullable: false),
                    DateTirage = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IdTireur = table.Column<Guid>(type: "TEXT", nullable: false),
                    Statut = table.Column<int>(type: "INTEGER", nullable: false),
                    IdEnqueteur = table.Column<Guid>(type: "TEXT", nullable: true),
                    DateCloture = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Motif = table.Column<string>(type: "TEXT", nullable: true),
                    EstAnonymise = table.Column<bool>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Echantillons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FichesEnquete",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdEchantillon = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdDossier = table.Column<Guid>(type: "TEXT", nullable: false),
                    Rang = table.Column<int>(type: "INTEGER", nullable: false),
                    Numero = table.Column<string>(type: "TEXT", nullable: false),
                    NumDossier = table.Column<string>(type: "TEXT", nullable: false),
                    NomPatient = table.Column<string>(type: "TEXT", nullable: true),
                    Sexe = table.Column<string>(type: "TEXT", nullable: true),
                    DateNaissance = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    AgeEstime = table.Column<int>(type: "INTEGER", nullable: true),
                    Adresse = table.Column<string>(type: "TEXT", nullable: true),
                    Repere = table.Column<string>(type: "TEXT", nullable: true),
                    Telephone = table.Column<string>(type: "TEXT", nullable: true),
                    TrancheAge = table.Column<string>(type: "TEXT", nullable: true),
                    ReponsesJson = table.Column<string>(type: "TEXT", nullable: true),
                    DateReponse = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Statut = table.Column<int>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichesEnquete", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Questionnaires",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Intitule = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    Statut = table.Column<int>(type: "INTEGER", nullable: false),
                    QuestionsJson = table.Column<string>(type: "TEXT", nullable: false),
                    ResultatsPublics = table.Column<bool>(type: "INTEGER", nullable: false),
                    DatePublicationResultats = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Questionnaires", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Echantillons");

            migrationBuilder.DropTable(
                name: "FichesEnquete");

            migrationBuilder.DropTable(
                name: "Questionnaires");

            migrationBuilder.CreateTable(
                name: "Enquetes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EstPubliee = table.Column<bool>(type: "INTEGER", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false),
                    IdStructure = table.Column<Guid>(type: "TEXT", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Periode = table.Column<string>(type: "TEXT", nullable: false),
                    Score = table.Column<decimal>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Enquetes", x => x.Id);
                });
        }
    }
}
