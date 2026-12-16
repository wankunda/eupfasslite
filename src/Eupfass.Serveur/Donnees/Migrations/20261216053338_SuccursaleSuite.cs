using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eupfass.Serveur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class SuccursaleSuite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Adresse",
                table: "Succursales",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Succursales",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EstActive",
                table: "Succursales",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IdAgentResponsable",
                table: "Succursales",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Telephone",
                table: "Succursales",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Succursales",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "Ville",
                table: "Succursales",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Adresse",
                table: "Succursales");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Succursales");

            migrationBuilder.DropColumn(
                name: "EstActive",
                table: "Succursales");

            migrationBuilder.DropColumn(
                name: "IdAgentResponsable",
                table: "Succursales");

            migrationBuilder.DropColumn(
                name: "Telephone",
                table: "Succursales");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Succursales");

            migrationBuilder.DropColumn(
                name: "Ville",
                table: "Succursales");
        }
    }
}
