using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpsPilot.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddGovernance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GovernanceReviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProjectItemId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ScheduledDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GovernanceReviews_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceReviews_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceReviews_Projects_ProjectItemId",
                        column: x => x.ProjectItemId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GovernanceActions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GovernanceReviewId = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CompletionDetails = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    WorkTaskId = table.Column<int>(type: "int", nullable: true),
                    IssueItemId = table.Column<int>(type: "int", nullable: true),
                    RiskItemId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GovernanceActions_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceActions_GovernanceReviews_GovernanceReviewId",
                        column: x => x.GovernanceReviewId,
                        principalTable: "GovernanceReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GovernanceActions_Issues_IssueItemId",
                        column: x => x.IssueItemId,
                        principalTable: "Issues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceActions_Risks_RiskItemId",
                        column: x => x.RiskItemId,
                        principalTable: "Risks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceActions_Tasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GovernanceDecisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GovernanceReviewId = table.Column<int>(type: "int", nullable: false),
                    DecisionText = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Rationale = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    DecisionMakerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    WorkTaskId = table.Column<int>(type: "int", nullable: true),
                    IssueItemId = table.Column<int>(type: "int", nullable: true),
                    RiskItemId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GovernanceDecisions_AspNetUsers_DecisionMakerId",
                        column: x => x.DecisionMakerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceDecisions_GovernanceReviews_GovernanceReviewId",
                        column: x => x.GovernanceReviewId,
                        principalTable: "GovernanceReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GovernanceDecisions_Issues_IssueItemId",
                        column: x => x.IssueItemId,
                        principalTable: "Issues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceDecisions_Risks_RiskItemId",
                        column: x => x.RiskItemId,
                        principalTable: "Risks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceDecisions_Tasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GovernanceHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GovernanceReviewId = table.Column<int>(type: "int", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ActorEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RecordType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RecordId = table.Column<int>(type: "int", nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GovernanceHistory_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceHistory_GovernanceReviews_GovernanceReviewId",
                        column: x => x.GovernanceReviewId,
                        principalTable: "GovernanceReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GovernanceParticipant",
                columns: table => new
                {
                    GovernanceReviewId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceParticipant", x => new { x.GovernanceReviewId, x.UserId });
                    table.ForeignKey(
                        name: "FK_GovernanceParticipant_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GovernanceParticipant_GovernanceReviews_GovernanceReviewId",
                        column: x => x.GovernanceReviewId,
                        principalTable: "GovernanceReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceActions_GovernanceReviewId_Status_DueDate",
                table: "GovernanceActions",
                columns: new[] { "GovernanceReviewId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceActions_IssueItemId",
                table: "GovernanceActions",
                column: "IssueItemId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceActions_OwnerId",
                table: "GovernanceActions",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceActions_RiskItemId",
                table: "GovernanceActions",
                column: "RiskItemId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceActions_WorkTaskId",
                table: "GovernanceActions",
                column: "WorkTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_DecisionMakerId",
                table: "GovernanceDecisions",
                column: "DecisionMakerId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_GovernanceReviewId",
                table: "GovernanceDecisions",
                column: "GovernanceReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_IssueItemId",
                table: "GovernanceDecisions",
                column: "IssueItemId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_RiskItemId",
                table: "GovernanceDecisions",
                column: "RiskItemId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_WorkTaskId",
                table: "GovernanceDecisions",
                column: "WorkTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceHistory_ActorId",
                table: "GovernanceHistory",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceHistory_GovernanceReviewId_OccurredAtUtc",
                table: "GovernanceHistory",
                columns: new[] { "GovernanceReviewId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceParticipant_UserId",
                table: "GovernanceParticipant",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceReviews_CreatedByUserId",
                table: "GovernanceReviews",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceReviews_OwnerId",
                table: "GovernanceReviews",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceReviews_ProjectItemId_Status_ScheduledDate",
                table: "GovernanceReviews",
                columns: new[] { "ProjectItemId", "Status", "ScheduledDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GovernanceActions");

            migrationBuilder.DropTable(
                name: "GovernanceDecisions");

            migrationBuilder.DropTable(
                name: "GovernanceHistory");

            migrationBuilder.DropTable(
                name: "GovernanceParticipant");

            migrationBuilder.DropTable(
                name: "GovernanceReviews");
        }
    }
}
