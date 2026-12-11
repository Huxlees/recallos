using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RecallOS.Api.Data.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class OperationalAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SourceCaseId",
                table: "Replies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourcePatientExternalId",
                table: "Replies",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "RecoveryFailures",
                table: "FollowUps",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Alerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    TargetKey = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    RaisedAt = table.Column<long>(type: "bigint", nullable: false),
                    AcknowledgedAt = table.Column<long>(type: "bigint", nullable: true),
                    AcknowledgedBy = table.Column<string>(type: "text", nullable: true),
                    ClinicId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alerts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_ClinicId_AcknowledgedAt_RaisedAt",
                table: "Alerts",
                columns: new[] { "ClinicId", "AcknowledgedAt", "RaisedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_ClinicId_Kind_TargetKey",
                table: "Alerts",
                columns: new[] { "ClinicId", "Kind", "TargetKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Alerts");

            migrationBuilder.DropColumn(
                name: "SourceCaseId",
                table: "Replies");

            migrationBuilder.DropColumn(
                name: "SourcePatientExternalId",
                table: "Replies");

            migrationBuilder.DropColumn(
                name: "RecoveryFailures",
                table: "FollowUps");
        }
    }
}
