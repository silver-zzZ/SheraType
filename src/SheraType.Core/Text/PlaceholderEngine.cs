namespace SheraType.Core.Text;

public sealed record ExpansionResult(string Text, int CursorBackSteps);

public sealed class PlaceholderEngine
{
    public ExpansionResult Expand(string template, string? clipboardText = null, DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.Now;
        var text = template
            .Replace("{{date}}", current.ToString("yyyy-MM-dd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{{time}}", current.ToString("HH:mm"), StringComparison.OrdinalIgnoreCase)
            .Replace("{{datetime}}", current.ToString("yyyy-MM-dd HH:mm"), StringComparison.OrdinalIgnoreCase)
            .Replace("{{clipboard}}", clipboardText ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        const string cursor = "{{cursor}}";
        var cursorIndex = text.IndexOf(cursor, StringComparison.OrdinalIgnoreCase);
        if (cursorIndex < 0)
        {
            return new ExpansionResult(text, 0);
        }

        text = text.Remove(cursorIndex, cursor.Length);
        var backSteps = CountTextElements(text[cursorIndex..]);
        return new ExpansionResult(text, backSteps);
    }

    private static int CountTextElements(string value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        var count = 0;
        for (var i = 0; i < value.Length; i++)
        {
            if (char.IsLowSurrogate(value[i])) continue;
            count++;
        }
        return count;
    }
}
