using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Poste.Donnees.Migrations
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
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDecision",
                table: "Missions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IdDecideur",
                table: "Missions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotifDecision",
                table: "Missions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Avenants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdContrat = table.Column<Guid>(type: "TEXT", nullable: false),
                    Numero = table.Column<int>(type: "INTEGER", nullable: false),
                    DateSignature = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    DateEffet = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    ValeurAvant = table.Column<decimal>(type: "TEXT", nullable: false),
                    NouvelleValeur = table.Column<decimal>(type: "TEXT", nullable: true),
                    FinAvant = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    NouvelleFin = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Motif = table.Column<string>(type: "TEXT", nullable: false),
                    Reference = table.Column<string>(type: "TEXT", nullable: true),
                    TarifsModifies = table.Column<int>(type: "INTEGER", nullable: false),
                    IdEnregistrePar = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EstSupprime = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Avenants", x => x.Id);
                });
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
