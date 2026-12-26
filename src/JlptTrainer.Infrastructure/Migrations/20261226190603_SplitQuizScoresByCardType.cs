using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JlptTrainer.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SplitQuizScoresByCardType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            ReplaceFunction(migrationBuilder, "card_type int, ", "mt.card_type, ");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            ReplaceFunction(migrationBuilder, "", "");

        // PostgreSQL chỉ đổi được cột trả về khi xóa hàm rồi tạo lại.
        private static void ReplaceFunction(MigrationBuilder migrationBuilder, string column, string source) => migrationBuilder.Sql($"""
            DROP FUNCTION IF EXISTS get_mock_test_trend(uuid);

            CREATE FUNCTION get_mock_test_trend(p_user_id uuid)
            RETURNS TABLE(taken_date date, {column}level int, average_score numeric, test_count bigint)
            LANGUAGE sql STABLE
            AS $$
                SELECT
                    (mt.taken_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date,
                    {source}mt.level,
                    AVG(CASE WHEN mt.total_questions = 0 THEN 0
                             ELSE (mt.correct_answers::decimal / mt.total_questions) * 100 END),
                    COUNT(*)
                FROM mock_tests mt
                WHERE mt.user_id = p_user_id
                GROUP BY 1, {source}mt.level
                ORDER BY 1;
            $$;
            """);
    }
}
