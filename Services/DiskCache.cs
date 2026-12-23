using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.Data.Sqlite;

using Widi.Models;

namespace Widi.Services;

/// <summary>
/// Source-generated JSON metadata of the types that <see cref="DiskCache"/> stores, so trimming keeps them.
/// </summary>
[JsonSerializable(typeof(List<WiktionaryGroup>))]
[JsonSerializable(typeof(List<ThesaurusGroup>))]
internal sealed partial class DiskCacheContext : JsonSerializerContext;

/// <summary>
/// A small SQLite cache in the LocalAppData folder that keeps web answers between runs, so a word that was looked up
/// before needs no request. Every failure is swallowed, because the cache is only a speed-up.
/// </summary>
public static class DiskCache
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Widi", "cache.db");

    private static readonly object Gate = new();
    private static SqliteConnection? connection;
    private static bool unavailable;

    /// <summary>
    /// Finds a stored answer that is not older than 30 days.
    /// </summary>
    /// <typeparam name="T">The type of the answer.</typeparam>
    /// <param name="key">The key, for example "wiktionary:en:word".</param>
    /// <param name="typeInfo">The generated JSON metadata of <typeparamref name="T"/>.</param>
    /// <param name="value">The stored answer when found.</param>
    /// <returns>True when a fresh answer was stored.</returns>
    internal static bool TryGet<T>(string key, JsonTypeInfo<T> typeInfo, out T? value)
    {
        value = default;

        try
        {
            lock (Gate)
            {
                var open = Open();

                if (open is null)
                {
                    return false;
                }

                using var command = open.CreateCommand();
                command.CommandText = "SELECT value FROM entries WHERE key = $key AND stored >= $oldest";
                command.Parameters.AddWithValue("$key", key);
                command.Parameters.AddWithValue("$oldest", DateTimeOffset.UtcNow.Subtract(MaxAge).ToUnixTimeSeconds());

                if (command.ExecuteScalar() is not string json)
                {
                    return false;
                }

                value = JsonSerializer.Deserialize(json, typeInfo);

                return value is not null;
            }
        }
        catch (Exception exception) when (exception is SqliteException or JsonException or IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Stores an answer, replacing an older one with the same key.
    /// </summary>
    /// <typeparam name="T">The type of the answer.</typeparam>
    /// <param name="key">The key, for example "wiktionary:en:word".</param>
    /// <param name="value">The answer to store.</param>
    /// <param name="typeInfo">The generated JSON metadata of <typeparamref name="T"/>.</param>
    internal static void Set<T>(string key, T value, JsonTypeInfo<T> typeInfo)
    {
        try
        {
            lock (Gate)
            {
                var open = Open();

                if (open is null)
                {
                    return;
                }

                using var command = open.CreateCommand();
                command.CommandText = "INSERT OR REPLACE INTO entries (key, value, stored) VALUES ($key, $value, $stored)";
                command.Parameters.AddWithValue("$key", key);
                command.Parameters.AddWithValue("$value", JsonSerializer.Serialize(value, typeInfo));
                command.Parameters.AddWithValue("$stored", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                command.ExecuteNonQuery();
            }
        }
        catch (Exception exception) when (exception is SqliteException or JsonException or IOException)
        {
            // The answer is just not remembered.
        }
    }

    private static SqliteConnection? Open()
    {
        if (connection is not null || unavailable)
        {
            return connection;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var opened = new SqliteConnection($"Data Source={FilePath}");
            opened.Open();

            using var command = opened.CreateCommand();
            command.CommandText =
                "PRAGMA journal_mode = WAL; " +
                "CREATE TABLE IF NOT EXISTS entries (key TEXT PRIMARY KEY, value TEXT NOT NULL, stored INTEGER NOT NULL); " +
                "DELETE FROM entries WHERE stored < " +
                $"{DateTimeOffset.UtcNow.Subtract(MaxAge).ToUnixTimeSeconds()};";
            command.ExecuteNonQuery();
            connection = opened;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            unavailable = true;
            Logger.Write($"Disk cache is off: {exception.Message}");
        }

        return connection;
    }
}
