namespace OverlayUtility.Core.Hotkeys;

public static class HotkeyGestureNormalizer
{
    public static string Normalize(string gesture)
    {
        if (string.IsNullOrWhiteSpace(gesture))
        {
            return string.Empty;
        }

        var tokens = gesture.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return string.Empty;
        }

        var keyToken = NormalizeKeyToken(tokens[^1]);
        var modifiers = tokens
            .Take(tokens.Length - 1)
            .Select(NormalizeModifierToken)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(GetModifierSortOrder)
            .ToArray();

        return string.Join('+', modifiers.Append(keyToken));
    }

    private static string NormalizeModifierToken(string token)
    {
        return token.Trim().ToUpperInvariant() switch
        {
            "CONTROL" => "CTRL",
            "WINDOWS" or "START" => "WIN",
            _ => token.Trim().ToUpperInvariant(),
        };
    }

    private static string NormalizeKeyToken(string token)
    {
        return token.Trim().ToUpperInvariant();
    }

    private static int GetModifierSortOrder(string token)
    {
        return token switch
        {
            "CTRL" => 0,
            "ALT" => 1,
            "SHIFT" => 2,
            "WIN" => 3,
            _ => int.MaxValue,
        };
    }
}
