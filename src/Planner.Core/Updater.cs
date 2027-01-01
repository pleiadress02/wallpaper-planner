using System.Security.Cryptography;
using System.Text.Json;

namespace Planner.Core;

/// <summary>새 버전을 확인하고 받아서 실행 파일을 바꿔 놓는다. http의 BaseAddress는 배포 파일이 있는 곳이다.</summary>
public sealed class Updater(HttpClient http, string folder)
{
    /// <summary>더 새 버전이 있으면 받아서 검사한 파일의 경로를, 없으면 null을 준다.</summary>
    public async Task<string?> DownloadNewerAsync(Version current, CancellationToken token)
    {
        var (version, hash) = Parse(await http.GetStringAsync("version.json", token).ConfigureAwait(false));
        if (version <= Normalize(current)) return null;

        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"WallpaperPlanner-{version}.exe");
        var part = path + ".part";
        try
        {
            using (var response = await http.GetAsync("WallpaperPlanner.exe", HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                await using var file = File.Create(part);
                await response.Content.CopyToAsync(file, token).ConfigureAwait(false);
            }

            await using (var file = File.OpenRead(part))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(file, token).ConfigureAwait(false));
                if (!actual.Equals(hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("받은 파일이 배포한 파일과 다르다");
            }
            File.Move(part, path, overwrite: true);
            return path;
        }
        finally { File.Delete(part); }
    }

    /// <summary>실행 중인 exe는 지울 수 없지만 이름은 바꿀 수 있어서, 옆으로 치우고 새 파일을 놓는다.</summary>
    public static void Swap(string exe, string fresh)
    {
        var old = exe + ".old";
        File.Move(exe, old, overwrite: true);
        try { File.Move(fresh, exe); }
        catch
        {
            File.Move(old, exe, overwrite: true);
            throw;
        }
    }

    /// <summary>지난번에 치워 둔 옛 파일을 지운다. 아직 꺼지는 중이면 다음에 지운다.</summary>
    public static void CleanUp(string exe)
    {
        try { File.Delete(exe + ".old"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static (Version Version, string Hash) Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("version", out var v) && Version.TryParse(v.GetString(), out var version)
                && root.TryGetProperty("sha256", out var h) && h.GetString() is { Length: 64 } hash)
                return (Normalize(version), hash);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { }
        throw new InvalidDataException("버전 정보를 읽을 수 없다");
    }

    // 0.2.0과 0.2.0.0을 같은 버전으로 본다.
    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
