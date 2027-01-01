using Planner.Core;

namespace Planner.Core.Tests;

public sealed class PlannerStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("planner").FullName;
    private string Main => Path.Combine(_folder, "planner.json");
    private PlannerStore Store => new(_folder);
    private string[] Corrupt => Directory.GetFiles(_folder, "planner.corrupt-*.json");

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void 처음에는_문서가_없고_저장하면_그대로_읽힌다()
    {
        Assert.Null(Store.Load());
        Store.Save("""{"v":1}""");
        Store.Save("""{"v":2}""");
        Assert.Equal("""{"v":2}""", Store.Load());
    }

    [Theory]
    [InlineData("""{"v":""")]
    [InlineData("")]
    [InlineData("\0\0\0\0")]
    [InlineData("null")]
    public void 파일이_깨졌으면_백업으로_열고_깨진_파일을_남긴다(string broken)
    {
        Store.Save("""{"v":1}""");
        Store.Save("""{"v":2}""");
        File.WriteAllText(Main, broken);
        Assert.Equal("""{"v":1}""", Store.Load());
        Assert.Equal(broken, File.ReadAllText(Assert.Single(Corrupt)));

        // 복구 뒤 첫 저장이 백업을 깨진 내용으로 덮지 않는다.
        Store.Save("""{"v":3}""");
        Assert.Equal("""{"v":3}""", Store.Load());
    }

    [Fact]
    public void 둘_다_깨졌으면_빈_문서로_시작하되_둘_다_남긴다()
    {
        File.WriteAllText(Main, "x");
        File.WriteAllText(Main + ".bak", "y");
        Assert.Null(Store.Load());
        Assert.Equal(2, Corrupt.Length);
    }

    [Fact]
    public void 잘못된_문서는_저장하지_않는다()
    {
        Store.Save("""{"v":1}""");
        Assert.Throws<ArgumentException>(() => Store.Save("not json"));
        Assert.Equal("""{"v":1}""", Store.Load());
    }

    [Fact]
    public void 설정은_저장되고_깨졌으면_기본값이다()
    {
        var defaults = PlannerSettings.Load(_folder);
        Assert.Equal(("dark", true), (defaults.Theme, defaults.AutoStart));
        new PlannerSettings { Theme = "light", AutoStart = false }.Save(_folder);
        var saved = PlannerSettings.Load(_folder);
        Assert.Equal(("light", false), (saved.Theme, saved.AutoStart));
        File.WriteAllText(Path.Combine(_folder, "settings.json"), "{");
        Assert.Equal("dark", PlannerSettings.Load(_folder).Theme);
    }
}
