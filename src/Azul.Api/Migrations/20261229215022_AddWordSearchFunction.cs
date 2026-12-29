using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Azul.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddWordSearchFunction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // f_unaccent turns ñ into n. This one keeps it: ñ is hidden behind \x01 while unaccent runs.
            migrationBuilder.Sql("""
                                 CREATE OR REPLACE FUNCTION f_unaccent_keep_enie(text) RETURNS text
                                 LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                                 AS $$ SELECT translate(f_unaccent(translate($1, 'ñÑ', E'\x01\x02')), E'\x01\x02', 'ññ') $$;
                                 """);

            // What SearchText.MatchesWord uses: true when some word of the value starts with the given word.
            // A word with ñ is compared keeping ñ ("uña" does not find "Luna"); a word without ñ is compared
            // without it on both sides ("unas" finds "uñas"). The word only has letters and digits (SearchWords),
            // so it never carries regex syntax.
            migrationBuilder.Sql("""
                                 CREATE OR REPLACE FUNCTION f_matches_word(value text, word text) RETURNS boolean
                                 LANGUAGE sql IMMUTABLE PARALLEL SAFE
                                 AS $$
                                 SELECT CASE
                                     WHEN strpos(word, 'ñ') > 0
                                         THEN lower(f_unaccent_keep_enie(value)) ~ ('(^|[^[:alnum:]ñ])' || word)
                                     ELSE lower(f_unaccent(value)) ~ ('(^|[^[:alnum:]])' || word)
                                 END
                                 $$;
                                 """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION f_matches_word(text, text);");
            migrationBuilder.Sql("DROP FUNCTION f_unaccent_keep_enie(text);");
        }
    }
}
