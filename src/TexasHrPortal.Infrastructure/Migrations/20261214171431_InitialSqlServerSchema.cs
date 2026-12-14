using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TexasHrPortal.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialSqlServerSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "hr_leave_requests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PortalType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PortalUserId = table.Column<long>(type: "bigint", nullable: false),
                    SalaryProfileId = table.Column<long>(type: "bigint", nullable: true),
                    StaffName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StaffEmail = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    EmployeeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LeaveType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DurationType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    HalfDaySession = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalDays = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DeductFromWallet = table.Column<bool>(type: "bit", nullable: false),
                    WalletAdjustmentType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    WalletImpactAmount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    WalletTransactionId = table.Column<long>(type: "bigint", nullable: true),
                    WalletPostedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ReviewedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReviewRemarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hr_leave_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "hr_refresh_tokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplacedByTokenId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hr_refresh_tokens", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "hr_staff_reminders",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TargetScope = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PortalType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    PortalUserId = table.Column<long>(type: "bigint", nullable: true),
                    StaffName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StaffEmail = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    EmployeeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DueDayOfMonth = table.Column<int>(type: "int", nullable: true),
                    NextDueDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RemindDaysBefore = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hr_staff_reminders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "hr_users",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hr_users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "hr_leave_proofs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LeaveRequestId = table.Column<long>(type: "bigint", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    StoredRelativePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hr_leave_proofs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_hr_leave_proofs_hr_leave_requests_LeaveRequestId",
                        column: x => x.LeaveRequestId,
                        principalTable: "hr_leave_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "hr_staff_reminder_completions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReminderId = table.Column<long>(type: "bigint", nullable: false),
                    PortalType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PortalUserId = table.Column<long>(type: "bigint", nullable: false),
                    StaffName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StaffEmail = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    PeriodYear = table.Column<int>(type: "int", nullable: false),
                    PeriodMonth = table.Column<int>(type: "int", nullable: false),
                    CompletedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    CompletedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hr_staff_reminder_completions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_hr_staff_reminder_completions_hr_staff_reminders_ReminderId",
                        column: x => x.ReminderId,
                        principalTable: "hr_staff_reminders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_hr_leave_proofs_LeaveRequestId",
                table: "hr_leave_proofs",
                column: "LeaveRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_hr_leave_requests_PortalType_PortalUserId",
                table: "hr_leave_requests",
                columns: new[] { "PortalType", "PortalUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_hr_leave_requests_Status",
                table: "hr_leave_requests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_hr_refresh_tokens_TokenHash",
                table: "hr_refresh_tokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hr_refresh_tokens_UserId",
                table: "hr_refresh_tokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_hr_staff_reminder_completions_ReminderId_PortalType_PortalUserId_PeriodYear_PeriodMonth",
                table: "hr_staff_reminder_completions",
                columns: new[] { "ReminderId", "PortalType", "PortalUserId", "PeriodYear", "PeriodMonth" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hr_staff_reminders_IsActive",
                table: "hr_staff_reminders",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_hr_staff_reminders_TargetScope_PortalType_PortalUserId",
                table: "hr_staff_reminders",
                columns: new[] { "TargetScope", "PortalType", "PortalUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_hr_users_Email",
                table: "hr_users",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "hr_leave_proofs");

            migrationBuilder.DropTable(
                name: "hr_refresh_tokens");

            migrationBuilder.DropTable(
                name: "hr_staff_reminder_completions");

            migrationBuilder.DropTable(
                name: "hr_users");

            migrationBuilder.DropTable(
                name: "hr_leave_requests");

            migrationBuilder.DropTable(
                name: "hr_staff_reminders");
        }
    }
}
