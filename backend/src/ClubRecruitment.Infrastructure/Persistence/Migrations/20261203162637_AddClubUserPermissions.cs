using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubRecruitment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClubUserPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClubUserPermissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    Role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    GrantedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    GrantedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClubUserPermissions", x => x.Id);
                    table.CheckConstraint("CK_ClubUserPermissions_Email", "\"Email\" ~ '^[!-?A-~]+@[!-?A-~]+$' AND \"Email\" = lower(\"Email\")");
                    table.CheckConstraint("CK_ClubUserPermissions_RevokeAudit", "(\"Status\" = 'ACTIVE' AND \"RevokedAt\" IS NULL AND \"RevokedBy\" IS NULL) OR (\"Status\" = 'REVOKED' AND \"RevokedAt\" IS NOT NULL AND \"RevokedBy\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ClubUserPermissions_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClubUserPermissions_ClubId_Status",
                table: "ClubUserPermissions",
                columns: new[] { "ClubId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ClubUserPermissions_Email_Status",
                table: "ClubUserPermissions",
                columns: new[] { "Email", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_ClubUserPermissions_ActiveGrant",
                table: "ClubUserPermissions",
                columns: new[] { "ClubId", "Email", "Role" },
                unique: true,
                filter: "\"Status\" = 'ACTIVE'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClubUserPermissions");
        }
    }
}
