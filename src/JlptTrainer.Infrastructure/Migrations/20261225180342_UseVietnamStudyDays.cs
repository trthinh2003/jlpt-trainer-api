using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JlptTrainer.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UseVietnamStudyDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => ReplaceFunctions(migrationBuilder, "Asia/Ho_Chi_Minh");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => ReplaceFunctions(migrationBuilder, "UTC");

        private static void ReplaceFunctions(MigrationBuilder migrationBuilder, string timeZone) => migrationBuilder.Sql($"""
            CREATE OR REPLACE FUNCTION get_study_heatmap(p_user_id uuid, p_from_date timestamptz)
            RETURNS TABLE(study_date date, review_count bigint)
            LANGUAGE sql STABLE
            AS $$
                SELECT (e.reviewed_at AT TIME ZONE '{timeZone}')::date, COUNT(*)
                FROM review_events e
                WHERE e.user_id = p_user_id AND e.reviewed_at >= p_from_date
                GROUP BY (e.reviewed_at AT TIME ZONE '{timeZone}')::date
                ORDER BY 1;
            $$;

            CREATE OR REPLACE FUNCTION get_mock_test_trend(p_user_id uuid)
            RETURNS TABLE(taken_date date, level int, average_score numeric, test_count bigint)
            LANGUAGE plpgsql
            AS $$
            BEGIN
                RETURN QUERY
                SELECT
                    (mt.taken_at AT TIME ZONE '{timeZone}')::date AS taken_date,
                    mt.level,
                    AVG(
                        CASE WHEN mt.total_questions = 0 THEN 0
                             ELSE (mt.correct_answers::decimal / mt.total_questions) * 100
                        END
                    ) AS average_score,
                    COUNT(*)::bigint AS test_count
                FROM mock_tests mt
                WHERE mt.user_id = p_user_id
                GROUP BY (mt.taken_at AT TIME ZONE '{timeZone}')::date, mt.level
                ORDER BY taken_date;
            END;
            $$;
            """);
    }
}
