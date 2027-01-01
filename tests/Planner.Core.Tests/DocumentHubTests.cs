using Microsoft.Extensions.Time.Testing;
using Planner.Core;

namespace Planner.Core.Tests;

public sealed class DocumentHubTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("planner").FullName;
    private readonly FakeTimeProvider _time = new();
    private readonly PlannerStore _store;
    private readonly DocumentHub _hub;

    public DocumentHubTests()
    {
        _store = new PlannerStore(_folder);
        _hub = new DocumentHub(_store, _time);
    }

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void 입력이_300ms_멈추면_마지막_내용만_저장한다()
    {
        _hub.Update("""{"v":1}""");
        _time.Advance(TimeSpan.FromMilliseconds(200));
        _hub.Update("""{"v":2}""");
        _time.Advance(TimeSpan.FromMilliseconds(299));
        Assert.Equal("""{"v":2}""", _hub.Current);
        Assert.Null(_store.Load());
        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal("""{"v":2}""", _store.Load());
        Assert.False(File.Exists(Path.Combine(_folder, "planner.json.bak")));
    }

    [Fact]
    public void Flush는_바로_저장하고_다시_저장하지_않는다()
    {
        _hub.Update("""{"v":1}""");
        Assert.True(_hub.Flush());
        Assert.Equal("""{"v":1}""", _store.Load());
        _hub.Flush();
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.False(File.Exists(Path.Combine(_folder, "planner.json.bak")));
    }

    [Fact]
    public void 저장에_실패하면_알리고_내용을_들고_있다가_다시_저장한다()
    {
        var failures = 0;
        _hub.SaveFailed += _ => failures++;
        var blocker = Path.Combine(_folder, "planner.json.tmp");
        Directory.CreateDirectory(blocker);
        _hub.Update("""{"v":1}""");
        Assert.False(_hub.Flush());
        Assert.Equal(1, failures);
        Assert.Equal("""{"v":1}""", _hub.Current);

        Directory.Delete(blocker);
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("""{"v":1}""", _store.Load());
    }
}
