using System.Net;
using System.Security.Cryptography;
using System.Text;
using Planner.Core;

namespace Planner.Core.Tests;

public sealed class UpdaterTests : IDisposable
{
    private static readonly byte[] NewExe = Encoding.UTF8.GetBytes("새 실행 파일");
    private static readonly string NewHash = Convert.ToHexString(SHA256.HashData(NewExe));
    private readonly string _folder = Directory.CreateTempSubdirectory("planner").FullName;
    private readonly List<string> _requested = [];

    public void Dispose() => Directory.Delete(_folder, true);

    private sealed class FakeSite(Dictionary<string, byte[]> files, List<string> requested) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var name = request.RequestUri!.Segments[^1];
            requested.Add(name);
            return Task.FromResult(files.TryGetValue(name, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private Updater Site(string manifest, byte[]? exe = null) => new(
        new HttpClient(new FakeSite(new()
        {
            ["version.json"] = Encoding.UTF8.GetBytes(manifest),
            ["WallpaperPlanner.exe"] = exe ?? NewExe,
        }, _requested)) { BaseAddress = new Uri("https://example.test/download/") }, _folder);

    private static string Manifest(string version, string? hash = null) =>
        $$"""{"version":"{{version}}","sha256":"{{hash ?? NewHash}}"}""";

    private Task<string?> Download(Updater updater, string current = "0.2.0.0") =>
        updater.DownloadNewerAsync(Version.Parse(current), CancellationToken.None);

    [Theory]
    [InlineData("0.2.1")]
    [InlineData("0.10.0")]
    [InlineData("1.0.0")]
    public async Task 새_버전이면_받아서_경로를_준다(string version)
    {
        var path = await Download(Site(Manifest(version)));
        Assert.Equal(NewExe, File.ReadAllBytes(path!));
    }

    [Theory]
    [InlineData("0.2.0")]
    [InlineData("0.1.9")]
    public async Task 같거나_옛_버전이면_받지_않는다(string version)
    {
        Assert.Null(await Download(Site(Manifest(version))));
        Assert.Equal(["version.json"], _requested);
    }

    [Fact]
    public async Task 내용이_목록의_해시와_다르면_버린다()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(Site(Manifest("0.3.0"), [1, 2, 3])));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("{}")]
    [InlineData("""{"version":"x","sha256":"y"}""")]
    [InlineData("null")]
    public async Task 목록이_이상하면_받지_않는다(string manifest) =>
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(Site(manifest)));

    [Fact]
    public async Task 아직_올라온_버전이_없으면_HttpRequestException이다()
    {
        var updater = new Updater(new HttpClient(new FakeSite([], _requested)) { BaseAddress = new Uri("https://example.test/") }, _folder);
        await Assert.ThrowsAsync<HttpRequestException>(() => Download(updater));
    }

    [Fact]
    public void 실행_파일을_바꿔치기하고_옛_파일은_다음에_지운다()
    {
        var (exe, fresh) = (Path.Combine(_folder, "app.exe"), Path.Combine(_folder, "fresh.exe"));
        File.WriteAllText(exe, "옛"); File.WriteAllText(fresh, "새"); File.WriteAllText(exe + ".old", "더 옛");
        Updater.Swap(exe, fresh);
        Assert.Equal("새", File.ReadAllText(exe));
        Assert.Equal("옛", File.ReadAllText(exe + ".old"));
        Updater.CleanUp(exe);
        Assert.Equal([exe], Directory.GetFiles(_folder));
    }

    [Fact]
    public void 바꿔치기에_실패하면_옛_파일로_되돌린다()
    {
        var exe = Path.Combine(_folder, "app.exe");
        File.WriteAllText(exe, "옛");
        Assert.ThrowsAny<IOException>(() => Updater.Swap(exe, Path.Combine(_folder, "없는 파일.exe")));
        Assert.Equal("옛", File.ReadAllText(exe));
    }
}
