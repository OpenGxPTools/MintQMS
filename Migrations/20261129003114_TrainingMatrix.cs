using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenQMS.Migrations
{
    /// <inheritdoc />
    public partial class TrainingMatrix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssignedViaRole",
                table: "UserTraining",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TrainingProposal",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AppDocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    TraineeId = table.Column<int>(type: "INTEGER", nullable: false),
                    RoleName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Reason = table.Column<int>(type: "INTEGER", nullable: false),
                    TrainingType = table.Column<int>(type: "INTEGER", nullable: false),
                    TrainerId = table.Column<string>(type: "TEXT", nullable: true),
                    DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Note = table.Column<string>(type: "TEXT", nullable: true),
                    LinkedRecord = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RaisedById = table.Column<int>(type: "INTEGER", nullable: true),
                    PreparedById = table.Column<int>(type: "INTEGER", nullable: true),
                    PreparedOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DecidedById = table.Column<int>(type: "INTEGER", nullable: true),
                    DecidedOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DecisionNote = table.Column<string>(type: "TEXT", nullable: true),
                    TrainingId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingProposal", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrainingProposal_AppDocument_AppDocumentId",
                        column: x => x.AppDocumentId,
                        principalTable: "AppDocument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrainingProposal_AspNetUsers_DecidedById",
                        column: x => x.DecidedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrainingProposal_AspNetUsers_TraineeId",
                        column: x => x.TraineeId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrainingProposal_Training_TrainingId",
                        column: x => x.TrainingId,
                        principalTable: "Training",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrainingRequirementChange",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AppDocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProposedJson = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    PreparedById = table.Column<int>(type: "INTEGER", nullable: false),
                    PreparedOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DecidedById = table.Column<int>(type: "INTEGER", nullable: true),
                    DecidedOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DecisionNote = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingRequirementChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrainingRequirementChange_AppDocument_AppDocumentId",
                        column: x => x.AppDocumentId,
                        principalTable: "AppDocument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrainingRequirementChange_AspNetUsers_DecidedById",
                        column: x => x.DecidedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrainingRequirementChange_AspNetUsers_PreparedById",
                        column: x => x.PreparedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrainingRoleRequirement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AppDocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    RoleName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    TrainingType = table.Column<int>(type: "INTEGER", nullable: false),
                    InForceFrom = table.Column<DateTime>(type: "TEXT", nullable: true),
                    InForceTo = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ChangeId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingRoleRequirement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrainingRoleRequirement_AppDocument_AppDocumentId",
                        column: x => x.AppDocumentId,
                        principalTable: "AppDocument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingProposal_AppDocumentId_TraineeId_Status",
                table: "TrainingProposal",
                columns: new[] { "AppDocumentId", "TraineeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingProposal_DecidedById",
                table: "TrainingProposal",
                column: "DecidedById");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingProposal_TraineeId",
                table: "TrainingProposal",
                column: "TraineeId");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingProposal_TrainingId",
                table: "TrainingProposal",
                column: "TrainingId");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingRequirementChange_AppDocumentId",
                table: "TrainingRequirementChange",
                column: "AppDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingRequirementChange_DecidedById",
                table: "TrainingRequirementChange",
                column: "DecidedById");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingRequirementChange_PreparedById",
                table: "TrainingRequirementChange",
                column: "PreparedById");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingRoleRequirement_AppDocumentId_RoleName",
                table: "TrainingRoleRequirement",
                columns: new[] { "AppDocumentId", "RoleName" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrainingProposal");

            migrationBuilder.DropTable(
                name: "TrainingRequirementChange");

            migrationBuilder.DropTable(
                name: "TrainingRoleRequirement");

            migrationBuilder.DropColumn(
                name: "AssignedViaRole",
                table: "UserTraining");
        }
    }
}
