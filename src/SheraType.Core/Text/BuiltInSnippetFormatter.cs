using System.Globalization;
using SheraType.Core.Models;

namespace SheraType.Core.Text;

public sealed record BuiltInFormatOption(string Format, string Label, string Example);

public static class BuiltInSnippetFormatter
{
    private static readonly DateTimeOffset SampleDate = new(2030, 4, 5, 9, 8, 7, TimeSpan.Zero);

    public static IReadOnlyList<BuiltInFormatOption> GetFormatOptions(SnippetBuiltInKind kind)
    {
        return kind switch
        {
            SnippetBuiltInKind.Date => new[]
            {
                CreateOption("yyyy-MM-dd"),
                CreateOption("yyyy-M-d"),
                CreateOption("yyyy/M/d"),
                CreateOption("yyyy/MM/dd"),
                CreateOption("yyyy年M月d日")
            },
            SnippetBuiltInKind.Time => new[]
            {
                CreateOption("HH:mm"),
                CreateOption("HH:mm:ss")
            },
            SnippetBuiltInKind.DateTime => new[]
            {
                CreateOption("yyyy-MM-dd HH:mm"),
                CreateOption("yyyy-M-d HH:mm"),
                CreateOption("yyyy/M/d HH:mm"),
                CreateOption("yyyy/MM/dd HH:mm"),
                CreateOption("yyyy-MM-dd HH:mm:ss")
            },
            _ => Array.Empty<BuiltInFormatOption>()
        };
    }

    public static string GetDefaultFormat(SnippetBuiltInKind kind)
    {
        return kind switch
        {
            SnippetBuiltInKind.Date => "yyyy-MM-dd",
            SnippetBuiltInKind.Time => "HH:mm",
            SnippetBuiltInKind.DateTime => "yyyy-MM-dd HH:mm",
            _ => string.Empty
        };
    }

    public static string Expand(Snippet snippet, DateTimeOffset? now = null)
    {
        if (!snippet.IsBuiltIn || snippet.BuiltInKind is SnippetBuiltInKind.None)
        {
            return snippet.Body;
        }

        var current = now ?? DateTimeOffset.Now;
        var format = NormalizeFormat(snippet.BuiltInKind, snippet.Format);
        return current.ToString(format, CultureInfo.InvariantCulture);
    }

    public static string NormalizeFormat(SnippetBuiltInKind kind, string? format)
    {
        var options = GetFormatOptions(kind);
        if (!string.IsNullOrWhiteSpace(format) && options.Any(option => option.Format == format))
        {
            return format;
        }

        return GetDefaultFormat(kind);
    }

    private static BuiltInFormatOption CreateOption(string format)
    {
        var example = SampleDate.ToString(format, CultureInfo.InvariantCulture);
        return new BuiltInFormatOption(format, example, example);
    }
}
