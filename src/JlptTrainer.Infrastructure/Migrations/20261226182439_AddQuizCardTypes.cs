using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JlptTrainer.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddQuizCardTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "source_vocab_id",
                table: "mock_test_attempt_questions",
                newName: "source_id");

            migrationBuilder.AddColumn<int>(
                name: "card_type",
                table: "mock_tests",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "card_type",
                table: "mock_test_attempts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "word",
                table: "mock_test_attempt_questions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "reading",
                table: "mock_test_attempt_questions",
                type: "character varying(420)",
                maxLength: 420,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "card_type",
                table: "mock_tests");

            migrationBuilder.DropColumn(
                name: "card_type",
                table: "mock_test_attempts");

            migrationBuilder.RenameColumn(
                name: "source_id",
                table: "mock_test_attempt_questions",
                newName: "source_vocab_id");

            migrationBuilder.AlterColumn<string>(
                name: "word",
                table: "mock_test_attempt_questions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "reading",
                table: "mock_test_attempt_questions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(420)",
                oldMaxLength: 420);
        }
    }
}
