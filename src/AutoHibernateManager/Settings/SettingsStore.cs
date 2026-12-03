using System.Text.Json;
using AutoHibernateManager.Models;

namespace AutoHibernateManager.Settings;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AutoHibernateManager", "settings.json");

    public async Task<MonitoringOptions> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
            return new MonitoringOptions();

        await using var stream = File.OpenRead(_filePath);
        var options = await JsonSerializer.DeserializeAsync<MonitoringOptions>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false) ?? throw new InvalidDataException("Settings file is empty.");
        options.Validate();
        return options;
    }

    public async Task SaveAsync(MonitoringOptions options, CancellationToken cancellationToken = default)
    {
        options.Validate();
        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = _filePath + ".tmp";
        await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None,
                         4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(stream, options, JsonOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        File.Move(temporaryPath, _filePath, true);
    }
}
