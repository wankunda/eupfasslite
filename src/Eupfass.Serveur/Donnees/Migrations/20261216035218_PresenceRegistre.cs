using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class PresenceRegistre : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Absences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdAgent = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    DateDebut = table.Column<DateOnly>(type: "date", nullable: false),
                    DateFin = table.Column<DateOnly>(type: "date", nullable: false),
                    Motif = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    IdDemandeur = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NomDemandeur = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DemandeeLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IdDecideur = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NomDecideur = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DecideeLe = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CommentaireDecision = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Absences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sorties",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdAgent = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Depart = table.Column<TimeOnly>(type: "time", nullable: false),
                    Retour = table.Column<TimeOnly>(type: "time", nullable: true),
                    Destination = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    MoyenTransport = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Engin = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Accompagnateur = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    IdGroupe = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Observation = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    SaisiPar = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sorties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Visites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdAgent = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Arrivee = table.Column<TimeOnly>(type: "time", nullable: false),
                    Depart = table.Column<TimeOnly>(type: "time", nullable: true),
                    Visiteur = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Telephone = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Raison = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Observation = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    SaisiPar = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Visites", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Absences_IdAgent",
                table: "Absences",
                column: "IdAgent");

            migrationBuilder.CreateIndex(
                name: "IX_Absences_Version",
                table: "Absences",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_Sorties_IdAgent_Jour",
                table: "Sorties",
                columns: new[] { "IdAgent", "Jour" });

            migrationBuilder.CreateIndex(
                name: "IX_Sorties_Version",
                table: "Sorties",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_Visites_Jour",
                table: "Visites",
                column: "Jour");

            migrationBuilder.CreateIndex(
                name: "IX_Visites_Version",
                table: "Visites",
                column: "Version");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Absences");

            migrationBuilder.DropTable(
                name: "Sorties");

            migrationBuilder.DropTable(
                name: "Visites");
        }
    }
}
