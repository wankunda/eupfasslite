using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdFacture = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NumFacture = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IdStructure = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Periode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IdQuestionnaire = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NbEligibles = table.Column<int>(type: "int", nullable: false),
                    NbTires = table.Column<int>(type: "int", nullable: false),
                    Graine = table.Column<long>(type: "bigint", nullable: false),
                    Algorithme = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DateTirage = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IdTireur = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    IdEnqueteur = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DateCloture = table.Column<DateOnly>(type: "date", nullable: true),
                    Motif = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EstAnonymise = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Echantillons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FichesEnquete",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdEchantillon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdDossier = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rang = table.Column<int>(type: "int", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NumDossier = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NomPatient = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Sexe = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DateNaissance = table.Column<DateOnly>(type: "date", nullable: true),
                    AgeEstime = table.Column<int>(type: "int", nullable: true),
                    Adresse = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Repere = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Telephone = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TrancheAge = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReponsesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DateReponse = table.Column<DateOnly>(type: "date", nullable: true),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichesEnquete", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Questionnaires",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Intitule = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    QuestionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ResultatsPublics = table.Column<bool>(type: "bit", nullable: false),
                    DatePublicationResultats = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Questionnaires", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Echantillons_IdFacture",
                table: "Echantillons",
                column: "IdFacture");

            migrationBuilder.CreateIndex(
                name: "IX_Echantillons_Version",
                table: "Echantillons",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_FichesEnquete_IdEchantillon_Rang",
                table: "FichesEnquete",
                columns: new[] { "IdEchantillon", "Rang" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FichesEnquete_Version",
                table: "FichesEnquete",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_Questionnaires_Version",
                table: "Questionnaires",
                column: "Version");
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EstPubliee = table.Column<bool>(type: "bit", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false),
                    IdStructure = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Periode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Enquetes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Enquetes_Version",
                table: "Enquetes",
                column: "Version");
        }
    }
}
