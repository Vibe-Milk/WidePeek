using System.Text.Json;
using WidePeek.Models;

namespace WidePeek.Services;

public static class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string ConfigPath => Path.Combine(AppContext.BaseDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
                return EnsurePinnedPresets(new AppConfig());

            string json = File.ReadAllText(ConfigPath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            if (config is null)
                return EnsurePinnedPresets(new AppConfig());

            config.CustomPresets ??= [];
            return EnsurePinnedPresets(config);
        }
        catch
        {
            return EnsurePinnedPresets(new AppConfig());
        }
    }

    public static List<CustomPresetItem> CreateDefaultPinnedPresets((int Width, int Height)? nativeResolution = null)
    {
        var list = new List<CustomPresetItem>();

        if (nativeResolution is { Width: > 0, Height: > 0 } native)
        {
            list.Add(new CustomPresetItem { Width = native.Width, Height = native.Height });
        }

        foreach (var preset in DisplayService.DefaultPresets)
        {
            if (!list.Any(p => p.Width == preset.Width && p.Height == preset.Height))
            {
                list.Add(new CustomPresetItem { Width = preset.Width, Height = preset.Height });
            }
        }

        return list;
    }

    private static AppConfig EnsurePinnedPresets(AppConfig config)
    {
        if (config.PinnedPresets is null)
        {
            var merged = CreateDefaultPinnedPresets();
            foreach (var custom in config.CustomPresets)
            {
                if (custom.Width > 0 &&
                    custom.Height > 0 &&
                    !merged.Any(p => p.Width == custom.Width && p.Height == custom.Height))
                {
                    merged.Add(new CustomPresetItem { Width = custom.Width, Height = custom.Height });
                }
            }

            config.PinnedPresets = merged;
            config.CustomPresets = [];
            config.NeedsNativePresetSeed = true;
        }
        else
        {
            config.PinnedPresets = config.PinnedPresets
                .Where(p => p.Width > 0 && p.Height > 0)
                .GroupBy(p => (p.Width, p.Height))
                .Select(g => g.First())
                .ToList();
        }

        return config;
    }

    public static void Save(AppConfig config)
    {
        try
        {
            string json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(ConfigPath, json);
        }
        catch
        {
            // Keep app running even if config folder is read-only.
        }
    }
}
