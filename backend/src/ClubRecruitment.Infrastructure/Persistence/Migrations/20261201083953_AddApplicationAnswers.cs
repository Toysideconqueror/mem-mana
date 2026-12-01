using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubRecruitment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddApplicationAnswers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "application_answers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionPromptSnapshot = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    QuestionTypeSnapshot = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsRequiredSnapshot = table.Column<bool>(type: "boolean", nullable: false),
                    DisplayOrderSnapshot = table.Column<int>(type: "integer", nullable: false),
                    AvailableOptionsSnapshotJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    AnswerText = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    SelectedOptionsSnapshotJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_application_answers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_application_answers_applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_application_answers_campaign_questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "campaign_questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_application_answers_ApplicationId_QuestionId",
                table: "application_answers",
                columns: new[] { "ApplicationId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_application_answers_QuestionId",
                table: "application_answers",
                column: "QuestionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "application_answers");
        }
    }
}
