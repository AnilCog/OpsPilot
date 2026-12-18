using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpsPilot.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddReleasesAndApprovals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Releases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProjectItemId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Version = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PlannedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReleaseNotes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    TestingEvidence = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    EvidenceLinks = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ApprovalRound = table.Column<int>(type: "int", nullable: false),
                    RequestedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReadinessFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ReleasedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeploymentReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DeploymentNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Releases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Releases_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Releases_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Releases_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Releases_Projects_ProjectItemId",
                        column: x => x.ProjectItemId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReleaseApprovals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReleaseRecordId = table.Column<int>(type: "int", nullable: false),
                    Round = table.Column<int>(type: "int", nullable: false),
                    Slot = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ApproverId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RequestedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DecidedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReleaseApprovals_AspNetUsers_ApproverId",
                        column: x => x.ApproverId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReleaseApprovals_AspNetUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReleaseApprovals_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReleaseApprovals_Releases_ReleaseRecordId",
                        column: x => x.ReleaseRecordId,
                        principalTable: "Releases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReleaseHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReleaseRecordId = table.Column<int>(type: "int", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ActorEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RecordType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RecordId = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReleaseHistory_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReleaseHistory_Releases_ReleaseRecordId",
                        column: x => x.ReleaseRecordId,
                        principalTable: "Releases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReleaseIssue",
                columns: table => new
                {
                    ReleaseRecordId = table.Column<int>(type: "int", nullable: false),
                    IssueItemId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseIssue", x => new { x.ReleaseRecordId, x.IssueItemId });
                    table.ForeignKey(
                        name: "FK_ReleaseIssue_Issues_IssueItemId",
                        column: x => x.IssueItemId,
                        principalTable: "Issues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReleaseIssue_Releases_ReleaseRecordId",
                        column: x => x.ReleaseRecordId,
                        principalTable: "Releases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReleaseRisk",
                columns: table => new
                {
                    ReleaseRecordId = table.Column<int>(type: "int", nullable: false),
                    RiskItemId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseRisk", x => new { x.ReleaseRecordId, x.RiskItemId });
                    table.ForeignKey(
                        name: "FK_ReleaseRisk_Releases_ReleaseRecordId",
                        column: x => x.ReleaseRecordId,
                        principalTable: "Releases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReleaseRisk_Risks_RiskItemId",
                        column: x => x.RiskItemId,
                        principalTable: "Risks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReleaseTask",
                columns: table => new
                {
                    ReleaseRecordId = table.Column<int>(type: "int", nullable: false),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseTask", x => new { x.ReleaseRecordId, x.WorkTaskId });
                    table.ForeignKey(
                        name: "FK_ReleaseTask_Releases_ReleaseRecordId",
                        column: x => x.ReleaseRecordId,
                        principalTable: "Releases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReleaseTask_Tasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseApprovals_ApproverId",
                table: "ReleaseApprovals",
                column: "ApproverId");

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseApprovals_DecidedByUserId",
                table: "ReleaseApprovals",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseApprovals_ReleaseRecordId_Round_ApproverId",
                table: "ReleaseApprovals",
                columns: new[] { "ReleaseRecordId", "Round", "ApproverId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseApprovals_ReleaseRecordId_Round_Slot",
                table: "ReleaseApprovals",
                columns: new[] { "ReleaseRecordId", "Round", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseApprovals_RequestedByUserId",
                table: "ReleaseApprovals",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseHistory_ActorId",
                table: "ReleaseHistory",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseHistory_ReleaseRecordId_OccurredAtUtc",
                table: "ReleaseHistory",
                columns: new[] { "ReleaseRecordId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseIssue_IssueItemId",
                table: "ReleaseIssue",
                column: "IssueItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseRisk_RiskItemId",
                table: "ReleaseRisk",
                column: "RiskItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Releases_CreatedByUserId",
                table: "Releases",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Releases_OwnerId",
                table: "Releases",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Releases_ProjectItemId_Status_PlannedDate",
                table: "Releases",
                columns: new[] { "ProjectItemId", "Status", "PlannedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Releases_ProjectItemId_Version",
                table: "Releases",
                columns: new[] { "ProjectItemId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Releases_RequestedByUserId",
                table: "Releases",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseTask_WorkTaskId",
                table: "ReleaseTask",
                column: "WorkTaskId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReleaseApprovals");

            migrationBuilder.DropTable(
                name: "ReleaseHistory");

            migrationBuilder.DropTable(
                name: "ReleaseIssue");

            migrationBuilder.DropTable(
                name: "ReleaseRisk");

            migrationBuilder.DropTable(
                name: "ReleaseTask");

            migrationBuilder.DropTable(
                name: "Releases");
        }
    }
}
