using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class ContratsMissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompteRendu",
                table: "Missions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDecision",
                table: "Missions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IdDecideur",
                table: "Missions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotifDecision",
                table: "Missions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Avenants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdContrat = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    DateSignature = table.Column<DateOnly>(type: "date", nullable: false),
                    DateEffet = table.Column<DateOnly>(type: "date", nullable: false),
                    ValeurAvant = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NouvelleValeur = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    FinAvant = table.Column<DateOnly>(type: "date", nullable: false),
                    NouvelleFin = table.Column<DateOnly>(type: "date", nullable: true),
                    Motif = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TarifsModifies = table.Column<int>(type: "int", nullable: false),
                    IdEnregistrePar = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Avenants", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Avenants_Version",
                table: "Avenants",
                column: "Version");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Avenants");

            migrationBuilder.DropColumn(
                name: "CompteRendu",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "DateDecision",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "IdDecideur",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "MotifDecision",
                table: "Missions");
        }
    }
}
