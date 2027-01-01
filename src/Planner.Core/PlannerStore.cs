using System.Text;
using System.Text.Json;

namespace Planner.Core;

/// <summary>플래너 문서를 파일 하나에 저장한다. 직전 내용은 .bak으로 남긴다.</summary>
public sealed class PlannerStore(string folder)
{
    private readonly string _main = Path.Combine(folder, "planner.json");
    private string Backup => _main + ".bak";

    /// <summary>저장된 JSON. 없거나 백업까지 못 읽으면 null. 깨진 파일은 이름을 바꿔 남긴다.</summary>
    public string? Load() => Read(_main) ?? Read(Backup);

    public void Save(string json)
    {
        if (!IsDocument(json)) throw new ArgumentException("JSON 객체가 아니다", nameof(json));
        AtomicFile.Write(_main, json, Backup);
    }

    private string? Read(string path)
    {
        if (!File.Exists(path)) return null;
        var json = File.ReadAllText(path);
        if (IsDocument(json)) return json;
        File.Move(path, Path.Combine(folder, $"planner.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json"));
        return null;
    }

    private static bool IsDocument(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException) { return false; }
    }
}

internal static class AtomicFile
{
    /// <summary>임시 파일에 끝까지 쓴 뒤 바꿔치기해서, 도중에 꺼져도 반쯤 쓴 파일이 남지 않는다.</summary>
    public static void Write(string path, string text, string? backup = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
        {
            stream.Write(Encoding.UTF8.GetBytes(text));
            stream.Flush(flushToDisk: true);
        }
        if (File.Exists(path)) File.Replace(temp, path, backup);
        else File.Move(temp, path);
    }
}
