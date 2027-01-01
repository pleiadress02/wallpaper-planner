using System.Text.Json;

namespace Planner.Core;

public sealed class PlannerSettings
{
    public string Theme { get; set; } = "dark";
    public bool AutoStart { get; set; } = true;

    private static string PathIn(string folder) => Path.Combine(folder, "settings.json");

    public static PlannerSettings Load(string folder)
    {
        try { return JsonSerializer.Deserialize<PlannerSettings>(File.ReadAllText(PathIn(folder))) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save(string folder) => AtomicFile.Write(PathIn(folder), JsonSerializer.Serialize(this));
}
