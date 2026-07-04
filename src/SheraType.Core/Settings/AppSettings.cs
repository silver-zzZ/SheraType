namespace SheraType.Core.Settings;

public sealed class AppSettings
{
    public string SearchHotkey { get; set; } = "Win+/";
    public string[] TriggerPrefixes { get; set; } = new[] { ";" };
    public bool StartWithWindows { get; set; }
    public bool IsExpansionEnabled { get; set; } = true;
    public bool DefaultExpandOnSpace { get; set; } = true;
    public bool DefaultExpandOnEnter { get; set; }
    public bool DefaultExpandOnTab { get; set; }
    public int ClipboardRestoreDelayMs { get; set; } = 260;
    public int ShortTextSendInputLimit { get; set; } = 80;
    public string[] IgnoredProcesses { get; set; } = new[]
    {
        "1password", "bitwarden", "keepass", "keepassxc", "lastpass", "dashlane",
        "mstsc", "vmware", "virtualbox", "parsecd", "steam", "explorer"
    };
}
