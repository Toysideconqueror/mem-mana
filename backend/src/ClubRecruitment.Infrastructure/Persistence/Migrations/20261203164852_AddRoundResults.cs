using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubRecruitment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRoundResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoundResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoundType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DecidedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoundResults", x => x.Id);
                    table.CheckConstraint("CK_RoundResults_Decided", "(\"DecidedAt\" IS NULL) = (\"DecidedBy\" IS NULL)");
                    table.CheckConstraint("CK_RoundResults_Publication", "(NOT \"IsPublished\" AND \"PublishedAt\" IS NULL AND \"PublishedBy\" IS NULL) OR (\"IsPublished\" AND \"PublishedAt\" IS NOT NULL AND \"PublishedBy\" IS NOT NULL AND \"Decision\" <> 'PENDING')");
                    table.ForeignKey(
                        name: "FK_RoundResults_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoundResultHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoundResultId = table.Column<Guid>(type: "uuid", nullable: false),
                    OldDecision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NewDecision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ChangedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoundResultHistories", x => x.Id);
                    table.CheckConstraint("CK_RoundResultHistories_Changed", "\"OldDecision\" <> \"NewDecision\"");
                    table.CheckConstraint("CK_RoundResultHistories_Reason", "btrim(\"Reason\") <> ''");
                    table.ForeignKey(
                        name: "FK_RoundResultHistories_RoundResults_RoundResultId",
                        column: x => x.RoundResultId,
                        principalTable: "RoundResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoundResultHistories_RoundResultId_ChangedAt",
                table: "RoundResultHistories",
                columns: new[] { "RoundResultId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RoundResults_ApplicationId_RoundType",
                table: "RoundResults",
                columns: new[] { "ApplicationId", "RoundType" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoundResultHistories");

            migrationBuilder.DropTable(
                name: "RoundResults");
        }
    }
}
