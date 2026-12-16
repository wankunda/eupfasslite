using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Poste.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class HistoriqueSynchro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PassagesSynchro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Debut = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Declencheur = table.Column<string>(type: "TEXT", nullable: false),
                    Reussi = table.Column<bool>(type: "INTEGER", nullable: false),
                    Message = table.Column<string>(type: "TEXT", nullable: true),
                    NbEnvoyees = table.Column<int>(type: "INTEGER", nullable: false),
                    NbRefusees = table.Column<int>(type: "INTEGER", nullable: false),
                    NbRecues = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PassagesSynchro", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PassagesSynchro");
        }
    }
}
