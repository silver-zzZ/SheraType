using SheraType.Core.Models;

namespace SheraType.Core.Text;

public sealed record TriggerMatch(Snippet Snippet, string Trigger);

public sealed class TriggerMatcher
{
    public TriggerMatch? TryMatch(string buffer, IReadOnlyList<Snippet> snippets)
    {
        if (string.IsNullOrWhiteSpace(buffer)) return null;
        var token = GetLastToken(buffer);
        if (string.IsNullOrEmpty(token)) return null;

        var hit = snippets
            .Where(s => s.IsEnabled && !string.IsNullOrWhiteSpace(s.Trigger))
            .FirstOrDefault(s => string.Equals(s.Trigger, token, StringComparison.OrdinalIgnoreCase));

        return hit is null ? null : new TriggerMatch(hit, token);
    }

    private static string GetLastToken(string buffer)
    {
        var end = buffer.Length - 1;
        while (end >= 0 && char.IsWhiteSpace(buffer[end])) end--;
        if (end < 0) return string.Empty;

        var start = end;
        while (start >= 0 && !char.IsWhiteSpace(buffer[start])) start--;
        return buffer[(start + 1)..(end + 1)];
    }
}
