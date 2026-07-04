using SheraType.Core.Text;

namespace SheraType.Core.Models;

public enum SnippetBuiltInKind
{
    None,
    Date,
    Time,
    DateTime
}

public sealed class Snippet
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Trigger { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsBuiltIn { get; set; }
    public SnippetBuiltInKind BuiltInKind { get; set; } = SnippetBuiltInKind.None;
    public string Format { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public bool IsFavorite { get; set; }
    public bool ExpandOnSpace { get; set; } = true;
    public bool ExpandOnEnter { get; set; }
    public bool ExpandOnTab { get; set; }
    public int UseCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset? LastUsedAt { get; set; }

    public string Preview
    {
        get
        {
            if (IsBuiltIn && BuiltInKind is not SnippetBuiltInKind.None)
            {
                return BuiltInSnippetFormatter.Expand(this);
            }

            var text = Body.Replace("\r", " ").Replace("\n", " ").Trim();
            return text.Length <= 120 ? text : text[..120] + "…";
        }
    }

    public bool CanDelete => !IsBuiltIn;
}
