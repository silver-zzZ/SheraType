using System.Text.Json;
using SheraType.Core.Settings;

namespace SheraType.Core.Storage;

public sealed class JsonSettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string? _path;
    private string Path => _path ?? SheraTypePaths.SettingsFile;

    public JsonSettingsStore(string? path = null)
    {
        _path = path;
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        SheraTypePaths.EnsureCreated();
        var path = Path;
        if (!File.Exists(path))
        {
            var settings = new AppSettings();
            await SaveAsync(settings, cancellationToken).ConfigureAwait(false);
            return settings;
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<AppSettings>(stream, Options, cancellationToken).ConfigureAwait(false)
            ?? new AppSettings();
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        SheraTypePaths.EnsureCreated();
        var path = Path;
        var temp = path + ".tmp";
        await using (var stream = File.Create(temp))
        {
            await JsonSerializer.SerializeAsync(stream, settings, Options, cancellationToken).ConfigureAwait(false);
        }
        File.Copy(temp, path, overwrite: true);
        File.Delete(temp);
    }
}
