using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubRecruitment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEvaluationViewPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "evaluation_view_permissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    ViewerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SlotId = table.Column<Guid>(type: "uuid", nullable: true),
                    EvaluationId = table.Column<Guid>(type: "uuid", nullable: true),
                    GrantedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evaluation_view_permissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_evaluation_view_permissions_AspNetUsers_GrantedByUserId",
                        column: x => x.GrantedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evaluation_view_permissions_AspNetUsers_ViewerUserId",
                        column: x => x.ViewerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evaluation_view_permissions_interview_evaluations_Evaluatio~",
                        column: x => x.EvaluationId,
                        principalTable: "interview_evaluations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_evaluation_view_permissions_interview_slots_SlotId",
                        column: x => x.SlotId,
                        principalTable: "interview_slots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evaluation_view_permissions_recruitment_campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "recruitment_campaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_evaluation_view_permissions_CampaignId_ViewerUserId_IsActive",
                table: "evaluation_view_permissions",
                columns: new[] { "CampaignId", "ViewerUserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_evaluation_view_permissions_EvaluationId",
                table: "evaluation_view_permissions",
                column: "EvaluationId");

            migrationBuilder.CreateIndex(
                name: "IX_evaluation_view_permissions_GrantedByUserId",
                table: "evaluation_view_permissions",
                column: "GrantedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_evaluation_view_permissions_SlotId",
                table: "evaluation_view_permissions",
                column: "SlotId");

            migrationBuilder.CreateIndex(
                name: "IX_evaluation_view_permissions_ViewerUserId",
                table: "evaluation_view_permissions",
                column: "ViewerUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "evaluation_view_permissions");
        }
    }
}
