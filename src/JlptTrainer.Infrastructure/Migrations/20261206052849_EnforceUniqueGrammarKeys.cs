using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JlptTrainer.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnforceUniqueGrammarKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE grammar_points IN SHARE ROW EXCLUSIVE MODE;

                DO $checks$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM grammar_points
                        GROUP BY pattern, meaning, level HAVING count(*) > 1
                    ) THEN
                        RAISE EXCEPTION 'Duplicate grammar keys found. Review rows grouped by pattern, meaning and level before applying this migration.';
                    END IF;
                END;
                $checks$;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_grammar_points_pattern_meaning_level",
                table: "grammar_points",
                columns: new[] { "pattern", "meaning", "level" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_grammar_points_pattern_meaning_level",
                table: "grammar_points");
        }
    }
}
