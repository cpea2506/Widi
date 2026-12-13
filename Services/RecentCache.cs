namespace Widi.Services;

/// <summary>
/// A small in-memory cache that drops the least recently used entry when it is full.
/// </summary>
/// <typeparam name="TValue">The type of the cached values.</typeparam>
/// <remarks>
/// Initializes a new instance of the <see cref="RecentCache{TValue}"/> class.
/// </remarks>
/// <param name="capacity">The number of entries to keep.</param>
public sealed class RecentCache<TValue>(int capacity)
{
    private readonly Dictionary<string, LinkedListNode<(string Key, TValue Value)>> nodes = [];
    private readonly LinkedList<(string Key, TValue Value)> order = new();

    /// <summary>
    /// Finds a value and marks it as recently used.
    /// </summary>
    /// <param name="key">The key to look for.</param>
    /// <param name="value">The cached value when the key is found.</param>
    /// <returns>True when the key is cached.</returns>
    public bool TryGet(string key, out TValue? value)
    {
        lock (order)
        {
            if (!nodes.TryGetValue(key, out var node))
            {
                value = default;

                return false;
            }

            order.Remove(node);
            order.AddFirst(node);
            value = node.Value.Value;

            return true;
        }
    }

    /// <summary>
    /// Stores a value, replacing an older one with the same key.
    /// </summary>
    /// <param name="key">The key of the value.</param>
    /// <param name="value">The value to store.</param>
    public void Set(string key, TValue value)
    {
        lock (order)
        {
            if (nodes.Remove(key, out var existing))
            {
                order.Remove(existing);
            }

            nodes[key] = order.AddFirst((key, value));

            if (nodes.Count > capacity)
            {
                nodes.Remove(order.Last!.Value.Key);
                order.RemoveLast();
            }
        }
    }
}
