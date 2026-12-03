using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubRecruitment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInterviewInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InterviewInvitations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoundResultId = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingDeadline = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewInvitations", x => x.Id);
                    table.CheckConstraint("CK_InterviewInvitations_DeadlineAfterCreated", "\"BookingDeadline\" > \"CreatedAt\"");
                    table.CheckConstraint("CK_InterviewInvitations_RevokeAudit", "(\"Status\" = 'ACTIVE' AND \"RevokedAt\" IS NULL AND \"RevokedBy\" IS NULL) OR (\"Status\" = 'REVOKED' AND \"RevokedAt\" IS NOT NULL AND \"RevokedBy\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_InterviewInvitations_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterviewInvitations_RoundResults_RoundResultId",
                        column: x => x.RoundResultId,
                        principalTable: "RoundResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewInvitations_ApplicationId",
                table: "InterviewInvitations",
                column: "ApplicationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InterviewInvitations_RoundResultId",
                table: "InterviewInvitations",
                column: "RoundResultId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InterviewInvitations");
        }
    }
}
