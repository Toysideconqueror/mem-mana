using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ClubPass.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecruitmentCampaigns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecruitmentCampaigns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    OpenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CloseAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecruitmentCampaigns", x => x.Id);
                    table.CheckConstraint("CK_RecruitmentCampaigns_OpenBeforeClose", "\"OpenAt\" < \"CloseAt\"");
                    table.ForeignKey(
                        name: "FK_RecruitmentCampaigns_Clubs_ClubId",
                        column: x => x.ClubId,
                        principalTable: "Clubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignRounds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoundType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignRounds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignRounds_RecruitmentCampaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "RecruitmentCampaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "RecruitmentCampaigns",
                columns: new[] { "Id", "CloseAt", "ClubId", "CreatedAt", "CreatedBy", "Description", "OpenAt", "Status", "Title", "UpdatedAt" },
                values: new object[] { new Guid("22222222-2222-2222-2222-222222222201"), new DateTime(2027, 3, 31, 16, 59, 59, 0, DateTimeKind.Utc), new Guid("11111111-1111-1111-1111-111111111101"), new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Vòng 1 xét hồ sơ, vòng 2 phỏng vấn.", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), "PUBLISHED", "Tuyển thành viên CLB Truyền thông 2026", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.InsertData(
                table: "CampaignRounds",
                columns: new[] { "Id", "CampaignId", "Name", "Order", "RoundType" },
                values: new object[,]
                {
                    { new Guid("22222222-2222-2222-2222-222222222211"), new Guid("22222222-2222-2222-2222-222222222201"), "Vòng 1: Xét hồ sơ", 1, "SCREENING" },
                    { new Guid("22222222-2222-2222-2222-222222222212"), new Guid("22222222-2222-2222-2222-222222222201"), "Vòng 2: Phỏng vấn", 2, "INTERVIEW" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignRounds_CampaignId_RoundType",
                table: "CampaignRounds",
                columns: new[] { "CampaignId", "RoundType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentCampaigns_ClubId_Status",
                table: "RecruitmentCampaigns",
                columns: new[] { "ClubId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignRounds");

            migrationBuilder.DropTable(
                name: "RecruitmentCampaigns");
        }
    }
}
