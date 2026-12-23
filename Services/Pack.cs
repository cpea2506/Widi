using Microsoft.Data.Sqlite;

using Widi.Models;

namespace Widi.Services;

/// <summary>
/// One installed language pack, a read-only SQLite file with words, definitions, thesaurus groups and translations.
/// </summary>
/// <param name="Code">The base language code of the pack, for example en or zh.</param>
/// <param name="Path">The path of the pack file.</param>
public sealed class Pack(string Code, string Path)
{
    /// <summary>
    /// The layout of the tables that this version of the app reads.
    /// </summary>
    public const string SchemaVersion = "1";

    private readonly string connectionString = $"Data Source={Path};Mode=ReadOnly;Pooling=True";

    /// <summary>
    /// Gets the base language code of the pack.
    /// </summary>
    public string Code { get; } = Code;

    /// <summary>
    /// Gets the path of the pack file.
    /// </summary>
    public string Path { get; } = Path;

    /// <summary>
    /// Checks that the file opens and has the layout this app reads.
    /// </summary>
    /// <returns>True when the pack can be used.</returns>
    public bool IsUsable()
    {
        return Query(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM meta WHERE key = 'schema_version'";

            return command.ExecuteScalar() as string == SchemaVersion;
        });
    }

    /// <summary>
    /// Gets the definitions of a word, grouped by part of speech in the order the pack lists them.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="maxGroups">The most groups to return.</param>
    /// <param name="maxGlosses">The most definitions in a group.</param>
    /// <returns>The groups, or an empty list when the pack has no entry.</returns>
    public List<WiktionaryGroup> GetDefinitions(string word, int maxGroups, int maxGlosses)
    {
        return Query(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT pos, gloss FROM definitions WHERE word = $word ORDER BY rowid";
            command.Parameters.AddWithValue("$word", Normalize(word));

            var groups = new List<WiktionaryGroup>();
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                var pos = reader.GetString(0);
                var group = groups.Find(item => item.PartOfSpeech == pos);

                if (group is null && groups.Count < maxGroups)
                {
                    group = new WiktionaryGroup(pos, []);
                    groups.Add(group);
                }

                if (group is not null && group.Glosses.Count < maxGlosses)
                {
                    group.Glosses.Add(reader.GetString(1));
                }
            }

            return groups;
        }) ?? [];
    }

    /// <summary>
    /// Gets the synonyms and antonyms of a word, grouped by part of speech.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The groups, or an empty list when the pack has none.</returns>
    public List<ThesaurusGroup> GetThesaurus(string word)
    {
        return Query(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT pos, synonyms, antonyms FROM thesaurus WHERE word = $word ORDER BY rowid";
            command.Parameters.AddWithValue("$word", Normalize(word));

            var groups = new List<ThesaurusGroup>();
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                groups.Add(new ThesaurusGroup(reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }

            return groups;
        }) ?? [];
    }

    /// <summary>
    /// Gets the words that start with the typed text, the most common first.
    /// </summary>
    /// <param name="prefix">The text typed so far.</param>
    /// <param name="max">The most words to return.</param>
    /// <returns>The words, or an empty list when none match.</returns>
    public List<string> Suggest(string prefix, int max)
    {
        return Query(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT word FROM words WHERE word >= $low AND word < $high ORDER BY rank, length(word) LIMIT $max";
            command.Parameters.AddWithValue("$low", Normalize(prefix));
            command.Parameters.AddWithValue("$high", $"{Normalize(prefix)}\uffff");
            command.Parameters.AddWithValue("$max", max);

            var words = new List<string>();
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                words.Add(reader.GetString(0));
            }

            return words;
        }) ?? [];
    }

    /// <summary>
    /// Gets a word-for-word translation into another language.
    /// </summary>
    /// <param name="word">The word in the language of the pack.</param>
    /// <param name="targetCode">The base code of the target language.</param>
    /// <returns>The translation, or null when the pack has none.</returns>
    public string? GetTranslation(string word, string targetCode)
    {
        return Query(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT target FROM translations WHERE word = $word AND code = $code ORDER BY rowid LIMIT 1";
            command.Parameters.AddWithValue("$word", Normalize(word));
            command.Parameters.AddWithValue("$code", targetCode);

            return command.ExecuteScalar() as string;
        });
    }

    /// <summary>
    /// Writes the word the way the pack builder stores it: trimmed, lower case and composed.
    /// </summary>
    /// <param name="word">The word as typed.</param>
    /// <returns>The key of the word in the pack.</returns>
    public static string Normalize(string word)
    {
        return word.Trim().ToLowerInvariant().Normalize();
    }

    private T? Query<T>(Func<SqliteConnection, T> read)
    {
        try
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            return read(connection);
        }
        catch (Exception exception) when (exception is SqliteException or IOException)
        {
            // A missing or damaged pack counts as a miss, and the online source answers instead.
            return default;
        }
    }
}
