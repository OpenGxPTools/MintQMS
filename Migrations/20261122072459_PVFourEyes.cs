using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenQMS.Migrations
{
    /// <inheritdoc />
    public partial class PVFourEyes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EnforceFourEyesPV",
                table: "SystemSettings",
                type: "INTEGER",
                nullable: false,
                // On for existing installations too, like the general four-eyes switch; an Administrator may turn it off.
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "AssessedBy",
                table: "PVSignalReview",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AssessedOn",
                table: "PVSignalReview",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreparedBy",
                table: "PVPeriodicReport",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PreparedOn",
                table: "PVPeriodicReport",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovedBy",
                table: "AdverseEvent",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedOn",
                table: "AdverseEvent",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EvaluatedBy",
                table: "AdverseEvent",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EvaluatedOn",
                table: "AdverseEvent",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EnforceFourEyesPV",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "AssessedBy",
                table: "PVSignalReview");

            migrationBuilder.DropColumn(
                name: "AssessedOn",
                table: "PVSignalReview");

            migrationBuilder.DropColumn(
                name: "PreparedBy",
                table: "PVPeriodicReport");

            migrationBuilder.DropColumn(
                name: "PreparedOn",
                table: "PVPeriodicReport");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                table: "AdverseEvent");

            migrationBuilder.DropColumn(
                name: "ApprovedOn",
                table: "AdverseEvent");

            migrationBuilder.DropColumn(
                name: "EvaluatedBy",
                table: "AdverseEvent");

            migrationBuilder.DropColumn(
                name: "EvaluatedOn",
                table: "AdverseEvent");
        }
    }
}
