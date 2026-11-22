using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenQMS.Migrations
{
    /// <inheritdoc />
    public partial class RefDataSubmittedBy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SubmittedBy",
                table: "Service",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedOn",
                table: "Service",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmittedBy",
                table: "Product",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedOn",
                table: "Product",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmittedBy",
                table: "Process",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedOn",
                table: "Process",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmittedBy",
                table: "Material",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedOn",
                table: "Material",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmittedBy",
                table: "Customer",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedOn",
                table: "Customer",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmittedBy",
                table: "Asset",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedOn",
                table: "Asset",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "Service");

            migrationBuilder.DropColumn(
                name: "SubmittedOn",
                table: "Service");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "Product");

            migrationBuilder.DropColumn(
                name: "SubmittedOn",
                table: "Product");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "Process");

            migrationBuilder.DropColumn(
                name: "SubmittedOn",
                table: "Process");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "Material");

            migrationBuilder.DropColumn(
                name: "SubmittedOn",
                table: "Material");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "Customer");

            migrationBuilder.DropColumn(
                name: "SubmittedOn",
                table: "Customer");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "Asset");

            migrationBuilder.DropColumn(
                name: "SubmittedOn",
                table: "Asset");
        }
    }
}
