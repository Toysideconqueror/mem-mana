using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubRecruitment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInterviewAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InterviewAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SlotId = table.Column<Guid>(type: "uuid", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    InterviewerEmail = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AssignedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewAssignments", x => x.Id);
                    table.CheckConstraint("CK_InterviewAssignments_CancelAudit", "(\"Status\" = 'ACTIVE' AND \"CancelledAt\" IS NULL AND \"CancelledBy\" IS NULL) OR (\"Status\" = 'CANCELLED' AND \"CancelledAt\" IS NOT NULL AND \"CancelledBy\" IS NOT NULL)");
                    table.CheckConstraint("CK_InterviewAssignments_Email", "\"InterviewerEmail\" ~ '^[!-?A-~]+@[!-?A-~]+$' AND \"InterviewerEmail\" = lower(\"InterviewerEmail\")");
                    table.ForeignKey(
                        name: "FK_InterviewAssignments_ClubUserPermissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "ClubUserPermissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterviewAssignments_InterviewSlots_SlotId",
                        column: x => x.SlotId,
                        principalTable: "InterviewSlots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewAssignments_InterviewerEmail_Status",
                table: "InterviewAssignments",
                columns: new[] { "InterviewerEmail", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewAssignments_PermissionId",
                table: "InterviewAssignments",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "UX_InterviewAssignments_ActiveSlotInterviewer",
                table: "InterviewAssignments",
                columns: new[] { "SlotId", "InterviewerEmail" },
                unique: true,
                filter: "\"Status\" = 'ACTIVE'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InterviewAssignments");
        }
    }
}
