using System.Globalization;

namespace Widi.Models;

/// <summary>
/// A global keyboard shortcut: modifier flags (Alt 1, Ctrl 2, Shift 4, Win 8) and a virtual key code.
/// It is saved as "modifiers|key", for example "3|68" for Ctrl+Alt+D.
/// </summary>
/// <param name="Modifiers">The modifier flags in the format of RegisterHotKey.</param>
/// <param name="Key">The virtual key code.</param>
public sealed record Hotkey(uint Modifiers, uint Key)
{
    /// <summary>
    /// The Alt modifier flag.
    /// </summary>
    public const uint Alt = 1;

    /// <summary>
    /// The Ctrl modifier flag.
    /// </summary>
    public const uint Control = 2;

    /// <summary>
    /// The Shift modifier flag.
    /// </summary>
    public const uint Shift = 4;

    /// <summary>
    /// The Windows key modifier flag.
    /// </summary>
    public const uint Windows = 8;

    /// <summary>
    /// Gets a value indicating whether the shortcut has Ctrl, Alt or Win, so that it does not take over a typing key.
    /// </summary>
    public bool HasCommandModifier => (Modifiers & (Alt | Control | Windows)) != 0;

    /// <summary>
    /// Reads a saved shortcut.
    /// </summary>
    /// <param name="text">The saved text.</param>
    /// <param name="fallback">The shortcut to use when the text is not valid.</param>
    /// <returns>The parsed shortcut, or the fallback.</returns>
    public static Hotkey Parse(string text, Hotkey fallback)
    {
        var parts = text.Split('|');

        if (parts.Length == 2
            && uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var modifiers)
            && uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var key)
            && key != 0
            && new Hotkey(modifiers, key) is { HasCommandModifier: true } hotkey)
        {
            return hotkey;
        }

        return fallback;
    }

    /// <summary>
    /// Gets the text that is saved in the settings.
    /// </summary>
    /// <returns>The saved form.</returns>
    public string Serialize()
    {
        return $"{Modifiers.ToString(CultureInfo.InvariantCulture)}|{Key.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Gets the readable form, for example "Ctrl + Alt + D".
    /// </summary>
    /// <returns>The display text.</returns>
    public override string ToString()
    {
        var parts = new List<string>();

        if ((Modifiers & Control) != 0)
        {
            parts.Add("Ctrl");
        }

        if ((Modifiers & Alt) != 0)
        {
            parts.Add("Alt");
        }

        if ((Modifiers & Shift) != 0)
        {
            parts.Add("Shift");
        }

        if ((Modifiers & Windows) != 0)
        {
            parts.Add("Win");
        }

        parts.Add(KeyName());

        return string.Join(" + ", parts);
    }

    private string KeyName()
    {
        return Key switch
        {
            >= 0x30 and <= 0x39 => ((char)Key).ToString(),
            >= 0x41 and <= 0x5A => ((char)Key).ToString(),
            >= 0x70 and <= 0x87 => $"F{Key - 0x70 + 1}",
            0x20 => "Space",
            0xBC => ",",
            0xBE => ".",
            _ => ((Windows.System.VirtualKey)Key).ToString(),
        };
    }
}
