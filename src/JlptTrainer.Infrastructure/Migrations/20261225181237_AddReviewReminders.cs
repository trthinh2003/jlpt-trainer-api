using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JlptTrainer.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "review_reminder_hour",
                table: "users",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "review_reminder_sent_on",
                table: "users",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "review_reminder_token",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_review_reminder_hour",
                table: "users",
                column: "review_reminder_hour",
                filter: "review_reminder_hour IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_users_review_reminder_token",
                table: "users",
                column: "review_reminder_token",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_review_reminder_hour",
                table: "users",
                sql: "review_reminder_hour BETWEEN 0 AND 23");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_users_review_reminder_hour",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_users_review_reminder_token",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "ck_users_review_reminder_hour",
                table: "users");

            migrationBuilder.DropColumn(
                name: "review_reminder_hour",
                table: "users");

            migrationBuilder.DropColumn(
                name: "review_reminder_sent_on",
                table: "users");

            migrationBuilder.DropColumn(
                name: "review_reminder_token",
                table: "users");
        }
    }
}
