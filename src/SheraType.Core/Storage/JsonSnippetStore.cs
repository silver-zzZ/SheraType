using System.Text.Json;
using SheraType.Core.Models;
using SheraType.Core.Text;

namespace SheraType.Core.Storage;

public sealed class JsonSnippetStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private static readonly SemaphoreSlim SaveLock = new(1, 1);
    private readonly string? _path;
    private string Path => _path ?? SheraTypePaths.SnippetsFile;

    public JsonSnippetStore(string? path = null)
    {
        _path = path;
    }

    public async Task<IReadOnlyList<Snippet>> LoadAsync(CancellationToken cancellationToken = default)
    {
        SheraTypePaths.EnsureCreated();
        var path = Path;
        if (!File.Exists(path))
        {
            var defaults = CreateDefaultSnippets();
            await SaveAsync(defaults, cancellationToken).ConfigureAwait(false);
            return defaults;
        }

        List<Snippet>? snippets;
        await using (var stream = File.OpenRead(path))
        {
            snippets = await JsonSerializer.DeserializeAsync<List<Snippet>>(stream, Options, cancellationToken).ConfigureAwait(false);
        }

        snippets ??= CreateDefaultSnippets();
        var changed = EnsureBuiltInSnippets(snippets);
        var ordered = OrderSnippets(snippets);
        if (changed)
        {
            await SaveAsync(ordered, cancellationToken).ConfigureAwait(false);
        }

        return ordered;
    }

    public async Task SaveAsync(IEnumerable<Snippet> snippets, CancellationToken cancellationToken = default)
    {
        SheraTypePaths.EnsureCreated();
        await SaveLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ordered = OrderSnippets(snippets);
            var path = Path;
            var temp = path + ".tmp";
            await using (var stream = File.Create(temp))
            {
                await JsonSerializer.SerializeAsync(stream, ordered, Options, cancellationToken).ConfigureAwait(false);
            }

            File.Copy(temp, path, overwrite: true);
            File.Delete(temp);
        }
        finally
        {
            SaveLock.Release();
        }
    }

    private static List<Snippet> CreateDefaultSnippets()
    {
        var snippets = new List<Snippet>
        {
            CreateBuiltInSnippet(
                Guid.Parse("0193d8c4-0d5c-7a8f-a8b7-7df0d2601001"),
                SnippetBuiltInKind.Date,
                "今天日期",
                ";date"),
            CreateBuiltInSnippet(
                Guid.Parse("0193d8c4-0d5c-7a8f-a8b7-7df0d2601002"),
                SnippetBuiltInKind.Time,
                "当前时间",
                ";time"),
            CreateBuiltInSnippet(
                Guid.Parse("0193d8c4-0d5c-7a8f-a8b7-7df0d2601003"),
                SnippetBuiltInKind.DateTime,
                "日期时间",
                ";now")
        };

        snippets.AddRange(CreateStarterSnippets());
        return snippets;
    }

    private static List<Snippet> CreateStarterSnippets() => new()
    {
        new Snippet
        {
            Title = "邮件签名示例",
            Trigger = ";sig",
            Body = "祝好，\n{{cursor}}"
        },
        new Snippet
        {
            Title = "稍等回复",
            Trigger = ";brb",
            Body = "稍等一下，我马上回来。"
        },
        new Snippet
        {
            Title = "代码块 Markdown",
            Trigger = ";code",
            Body = "```{{cursor}}\n\n```"
        }
    };

    private static Snippet CreateBuiltInSnippet(Guid id, SnippetBuiltInKind kind, string title, string trigger)
    {
        return new Snippet
        {
            Id = id,
            Title = title,
            Trigger = trigger,
            Body = $"{{{{{kind.ToString().ToLowerInvariant()}}}}}",
            IsBuiltIn = true,
            BuiltInKind = kind,
            Format = BuiltInSnippetFormatter.GetDefaultFormat(kind),
            IsFavorite = true
        };
    }

    private static bool EnsureBuiltInSnippets(List<Snippet> snippets)
    {
        var changed = false;
        foreach (var definition in CreateDefaultSnippets().Where(s => s.IsBuiltIn))
        {
            var existing = snippets.FirstOrDefault(s => s.BuiltInKind == definition.BuiltInKind)
                ?? snippets.FirstOrDefault(s => string.Equals(s.Trigger, definition.Trigger, StringComparison.OrdinalIgnoreCase));

            if (existing is null)
            {
                snippets.Insert(0, definition);
                changed = true;
                continue;
            }

            changed |= ApplyBuiltInDefinition(existing, definition);
        }

        return changed;
    }

    private static bool ApplyBuiltInDefinition(Snippet target, Snippet definition)
    {
        var changed = false;
        changed |= SetIfDifferent(target.Id, definition.Id, value => target.Id = value);
        changed |= SetIfDifferent(target.Title, definition.Title, value => target.Title = value);
        changed |= SetIfDifferent(target.Trigger, definition.Trigger, value => target.Trigger = value);
        changed |= SetIfDifferent(target.Body, definition.Body, value => target.Body = value);
        changed |= SetIfDifferent(target.IsBuiltIn, true, value => target.IsBuiltIn = value);
        changed |= SetIfDifferent(target.BuiltInKind, definition.BuiltInKind, value => target.BuiltInKind = value);

        var normalizedFormat = BuiltInSnippetFormatter.NormalizeFormat(definition.BuiltInKind, target.Format);
        changed |= SetIfDifferent(target.Format, normalizedFormat, value => target.Format = value);
        return changed;
    }

    private static bool SetIfDifferent<T>(T value, T desired, Action<T> setValue)
    {
        if (EqualityComparer<T>.Default.Equals(value, desired))
        {
            return false;
        }

        setValue(desired);
        return true;
    }

    private static List<Snippet> OrderSnippets(IEnumerable<Snippet> snippets)
    {
        return snippets
            .OrderByDescending(s => s.IsBuiltIn)
            .ThenBy(s => s.BuiltInKind is SnippetBuiltInKind.None ? int.MaxValue : (int)s.BuiltInKind)
            .ThenByDescending(s => s.IsFavorite)
            .ThenBy(s => s.Title)
            .ToList();
    }
}
