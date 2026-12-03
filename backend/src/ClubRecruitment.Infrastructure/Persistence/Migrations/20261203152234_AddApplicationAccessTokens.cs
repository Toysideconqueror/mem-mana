using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubRecruitment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddApplicationAccessTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationAccessTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationAccessTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationAccessTokens_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAccessTokens_ApplicationId",
                table: "ApplicationAccessTokens",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAccessTokens_TokenHash",
                table: "ApplicationAccessTokens",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationAccessTokens");
        }
    }
}
