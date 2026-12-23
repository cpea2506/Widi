using Microsoft.Data.Sqlite;

namespace PackBuilder;

/// <summary>
/// Writes one language pack: a SQLite file with words, definitions, thesaurus groups and translations.
/// </summary>
internal sealed class PackWriter : IDisposable
{
    public const int CommonRank = 1_000_000;

    private readonly SqliteConnection connection;
    private SqliteTransaction transaction;

    public PackWriter(string path)
    {
        File.Delete(path);
        connection = new SqliteConnection($"Data Source={path}");
        connection.Open();

        Run("PRAGMA journal_mode = OFF; PRAGMA synchronous = OFF;");
        Run("""
            CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE words (word TEXT PRIMARY KEY, rank INTEGER NOT NULL) WITHOUT ROWID;
            CREATE TABLE definitions (word TEXT NOT NULL, pos TEXT NOT NULL, gloss TEXT NOT NULL);
            CREATE TABLE thesaurus (word TEXT NOT NULL, pos TEXT NOT NULL, synonyms TEXT NOT NULL, antonyms TEXT NOT NULL);
            CREATE TABLE translations (word TEXT NOT NULL, code TEXT NOT NULL, target TEXT NOT NULL);
            """);
        transaction = connection.BeginTransaction();
    }

    public void AddMeta(string key, string value)
    {
        Execute("INSERT OR REPLACE INTO meta VALUES ($a, $b)", key, value);
    }

    public void AddWord(string word, int rank)
    {
        Execute("INSERT OR IGNORE INTO words VALUES ($a, $b)", word, rank);
    }

    public void SetRank(string word, int rank)
    {
        Execute("INSERT OR REPLACE INTO words VALUES ($a, $b)", word, rank);
    }

    public void AddDefinition(string word, string pos, string gloss)
    {
        Execute("INSERT INTO definitions VALUES ($a, $b, $c)", word, pos, gloss);
    }

    public void AddThesaurus(string word, string pos, string synonyms, string antonyms)
    {
        Execute("INSERT INTO thesaurus VALUES ($a, $b, $c, $d)", word, pos, synonyms, antonyms);
    }

    public void AddTranslation(string word, string code, string target)
    {
        Execute("INSERT INTO translations VALUES ($a, $b, $c)", word, code, target);
    }

    public void Finish()
    {
        transaction.Commit();
        Run("""
            CREATE INDEX definitions_word ON definitions (word);
            CREATE INDEX thesaurus_word ON thesaurus (word);
            CREATE INDEX translations_word ON translations (word, code);
            ANALYZE;
            """);
        Run("VACUUM;");
    }

    public void Dispose()
    {
        transaction.Dispose();
        connection.Dispose();
        SqliteConnection.ClearAllPools();
    }

    private void Run(string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void Execute(string sql, params object[] values)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        for (var i = 0; i < values.Length; i++)
        {
            command.Parameters.AddWithValue($"${(char)('a' + i)}", values[i]);
        }

        command.ExecuteNonQuery();
    }
}