using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class PresenceGardeArbitrage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HorsPlanning",
                table: "Pointages",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ArbitragesJournees",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdAgent = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: false),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    Valeur = table.Column<decimal>(type: "decimal(3,1)", precision: 3, scale: 1, nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false),
                    Motif = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IdArbitre = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NomArbitre = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DecideLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArbitragesJournees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GardesPlanifiees",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdAgent = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    PlanifiePar = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ModifieLe = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstSupprime = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GardesPlanifiees", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArbitragesJournees_Jour",
                table: "ArbitragesJournees",
                column: "Jour");

            migrationBuilder.CreateIndex(
                name: "IX_ArbitragesJournees_Version",
                table: "ArbitragesJournees",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_GardesPlanifiees_Jour",
                table: "GardesPlanifiees",
                column: "Jour");

            migrationBuilder.CreateIndex(
                name: "IX_GardesPlanifiees_Version",
                table: "GardesPlanifiees",
                column: "Version");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArbitragesJournees");

            migrationBuilder.DropTable(
                name: "GardesPlanifiees");

            migrationBuilder.DropColumn(
                name: "HorsPlanning",
                table: "Pointages");
        }
    }
}
