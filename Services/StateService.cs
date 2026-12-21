using System.Text.Json;
using WidePeek.Models;

namespace WidePeek.Services;

public static class StateService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string StatePath => Path.Combine(AppContext.BaseDirectory, "state.json");

    public static StretchState Load()
    {
        try
        {
            if (!File.Exists(StatePath))
                return new StretchState();

            string json = File.ReadAllText(StatePath);
            return JsonSerializer.Deserialize<StretchState>(json, JsonOptions) ?? new StretchState();
        }
        catch
        {
            return new StretchState();
        }
    }

    public static void Save(StretchState state)
    {
        try
        {
            string json = JsonSerializer.Serialize(state, JsonOptions);
            File.WriteAllText(StatePath, json);
        }
        catch
        {
            // Keep app running even if state directory is read-only.
        }
    }

    public static void Clear()
    {
        try
        {
            if (File.Exists(StatePath))
                File.Delete(StatePath);
        }
        catch
        {
            Save(new StretchState { IsStretched = false });
        }
    }
}
