using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JlptTrainer.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RetireCatalogItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_vocabs_word_reading",
                table: "vocabs");

            migrationBuilder.DropIndex(
                name: "ix_kanjis_character",
                table: "kanjis");

            migrationBuilder.DropIndex(
                name: "ix_grammar_points_pattern_meaning_level",
                table: "grammar_points");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "retired_at",
                table: "vocabs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "retired_at",
                table: "kanjis",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "retired_at",
                table: "grammar_points",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_vocabs_word_reading",
                table: "vocabs",
                columns: new[] { "word", "reading" },
                unique: true,
                filter: "retired_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_kanjis_character",
                table: "kanjis",
                column: "character",
                unique: true,
                filter: "retired_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_grammar_points_pattern_meaning_level",
                table: "grammar_points",
                columns: new[] { "pattern", "meaning", "level" },
                unique: true,
                filter: "retired_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_vocabs_word_reading",
                table: "vocabs");

            migrationBuilder.DropIndex(
                name: "ix_kanjis_character",
                table: "kanjis");

            migrationBuilder.DropIndex(
                name: "ix_grammar_points_pattern_meaning_level",
                table: "grammar_points");

            migrationBuilder.DropColumn(
                name: "retired_at",
                table: "vocabs");

            migrationBuilder.DropColumn(
                name: "retired_at",
                table: "kanjis");

            migrationBuilder.DropColumn(
                name: "retired_at",
                table: "grammar_points");

            migrationBuilder.CreateIndex(
                name: "ix_vocabs_word_reading",
                table: "vocabs",
                columns: new[] { "word", "reading" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_kanjis_character",
                table: "kanjis",
                column: "character",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_grammar_points_pattern_meaning_level",
                table: "grammar_points",
                columns: new[] { "pattern", "meaning", "level" },
                unique: true);
        }
    }
}
