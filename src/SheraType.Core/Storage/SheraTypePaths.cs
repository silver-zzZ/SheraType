namespace SheraType.Core.Storage;

public static class SheraTypePaths
{
    private const string RootPointerFileName = "storage-root.txt";

    public static string DefaultAppDataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SheraType");

    public static string AppDataRoot => GetConfiguredRoot();

    public static string SnippetsFile => Path.Combine(AppDataRoot, "snippets.json");
    public static string SettingsFile => Path.Combine(AppDataRoot, "settings.json");
    private static string RootPointerFile => Path.Combine(DefaultAppDataRoot, RootPointerFileName);

    public static void EnsureCreated() => Directory.CreateDirectory(AppDataRoot);

    public static void ChangeDataRoot(string newRoot)
    {
        if (string.IsNullOrWhiteSpace(newRoot))
        {
            return;
        }

        var oldRoot = AppDataRoot;
        var targetRoot = Path.GetFullPath(newRoot);
        Directory.CreateDirectory(targetRoot);

        MoveIfExists(Path.Combine(oldRoot, "snippets.json"), Path.Combine(targetRoot, "snippets.json"));
        MoveIfExists(Path.Combine(oldRoot, "settings.json"), Path.Combine(targetRoot, "settings.json"));
        TryDeleteIfExists(Path.Combine(oldRoot, "snippets.json.tmp"));
        TryDeleteIfExists(Path.Combine(oldRoot, "settings.json.tmp"));

        Directory.CreateDirectory(DefaultAppDataRoot);
        File.WriteAllText(RootPointerFile, targetRoot);
        TryDeleteEmptyCustomRoot(oldRoot);
    }

    public static void ResetDataRoot()
    {
        if (File.Exists(RootPointerFile))
        {
            File.Delete(RootPointerFile);
        }

        Directory.CreateDirectory(DefaultAppDataRoot);
    }

    private static string GetConfiguredRoot()
    {
        try
        {
            if (File.Exists(RootPointerFile))
            {
                var configured = File.ReadAllText(RootPointerFile).Trim();
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    return Path.GetFullPath(configured);
                }
            }
        }
        catch
        {
            return DefaultAppDataRoot;
        }

        return DefaultAppDataRoot;
    }

    private static void MoveIfExists(string source, string destination)
    {
        if (!File.Exists(source) || string.Equals(
                Path.GetFullPath(source),
                Path.GetFullPath(destination),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        File.Copy(source, destination, overwrite: true);
        File.Delete(source);
    }

    private static void TryDeleteIfExists(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Stale temp files are harmless; migration should not fail because cleanup is blocked.
        }
    }

    private static void TryDeleteEmptyCustomRoot(string root)
    {
        try
        {
            if (!Directory.Exists(root)
                || string.Equals(
                    Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    Path.GetFullPath(DefaultAppDataRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase)
                || Directory.EnumerateFileSystemEntries(root).Any())
            {
                return;
            }

            Directory.Delete(root);
        }
        catch
        {
            // Leaving an empty old directory is preferable to failing a completed migration.
        }
    }
}
