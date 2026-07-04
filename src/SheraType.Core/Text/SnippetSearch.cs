using SheraType.Core.Models;

namespace SheraType.Core.Text;

public static class SnippetSearch
{
    public static IReadOnlyList<Snippet> Search(IEnumerable<Snippet> snippets, string query, int limit = 50)
    {
        var q = (query ?? string.Empty).Trim();
        var enabled = snippets.Where(s => s.IsEnabled);
        if (q.Length == 0)
        {
            return enabled.OrderByDescending(s => s.IsFavorite)
                .ThenByDescending(s => s.UseCount)
                .ThenBy(s => s.Title)
                .Take(limit)
                .ToList();
        }

        return enabled
            .Select(s => new { Snippet = s, Score = Score(s, q) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Snippet.IsFavorite)
            .ThenByDescending(x => x.Snippet.UseCount)
            .Select(x => x.Snippet)
            .Take(limit)
            .ToList();
    }

    private static int Score(Snippet snippet, string query)
    {
        var score = 0;
        if (snippet.Trigger.Contains(query, StringComparison.OrdinalIgnoreCase)) score += 100;
        if (snippet.Title.Contains(query, StringComparison.OrdinalIgnoreCase)) score += 80;
        if (snippet.Body.Contains(query, StringComparison.OrdinalIgnoreCase)) score += 20;
        if (IsSubsequence(query, snippet.Title) || IsSubsequence(query, snippet.Trigger)) score += 10;
        return score;
    }

    private static bool IsSubsequence(string needle, string haystack)
    {
        if (needle.Length == 0) return true;
        var j = 0;
        foreach (var c in haystack)
        {
            if (char.ToUpperInvariant(c) == char.ToUpperInvariant(needle[j]) && ++j == needle.Length)
            {
                return true;
            }
        }
        return false;
    }
}
