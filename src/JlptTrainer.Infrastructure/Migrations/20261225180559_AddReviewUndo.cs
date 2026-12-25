using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JlptTrainer.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewUndo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "card_version",
                table: "review_events",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "previous_ease_factor",
                table: "review_events",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "previous_interval_days",
                table: "review_events",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "previous_next_review_date",
                table: "review_events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "previous_repetitions",
                table: "review_events",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "previous_reviewed_at",
                table: "review_events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "undone_at",
                table: "review_events",
                type: "timestamp with time zone",
                nullable: true);

            ReplaceHeatmap(migrationBuilder, "AND e.undone_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Bản cũ không biết lượt nào đã hoàn tác, giữ lại thì heatmap sẽ đếm nhầm.
            migrationBuilder.Sql("DELETE FROM review_events WHERE undone_at IS NOT NULL;");
            ReplaceHeatmap(migrationBuilder, string.Empty);

            migrationBuilder.DropColumn(
                name: "card_version",
                table: "review_events");

            migrationBuilder.DropColumn(
                name: "previous_ease_factor",
                table: "review_events");

            migrationBuilder.DropColumn(
                name: "previous_interval_days",
                table: "review_events");

            migrationBuilder.DropColumn(
                name: "previous_next_review_date",
                table: "review_events");

            migrationBuilder.DropColumn(
                name: "previous_repetitions",
                table: "review_events");

            migrationBuilder.DropColumn(
                name: "previous_reviewed_at",
                table: "review_events");

            migrationBuilder.DropColumn(
                name: "undone_at",
                table: "review_events");
        }

        private static void ReplaceHeatmap(MigrationBuilder migrationBuilder, string filter) => migrationBuilder.Sql($"""
            CREATE OR REPLACE FUNCTION get_study_heatmap(p_user_id uuid, p_from_date timestamptz)
            RETURNS TABLE(study_date date, review_count bigint)
            LANGUAGE sql STABLE
            AS $$
                SELECT (e.reviewed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date, COUNT(*)
                FROM review_events e
                WHERE e.user_id = p_user_id AND e.reviewed_at >= p_from_date {filter}
                GROUP BY (e.reviewed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date
                ORDER BY 1;
            $$;
            """);
    }
}
