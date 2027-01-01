namespace Planner.Core;

/// <summary>문서의 원본. 입력이 잠깐 멈추면 저장하고, 실패하면 내용을 들고 있다가 다시 시도한다.</summary>
public sealed class DocumentHub
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(2);

    private readonly Lock _lock = new();
    private readonly PlannerStore _store;
    private readonly ITimer _timer;
    private bool _dirty;

    public string? Current { get; private set; }

    /// <summary>타이머 스레드에서 불릴 수 있다.</summary>
    public event Action<Exception>? SaveFailed;

    public DocumentHub(PlannerStore store, TimeProvider time)
    {
        _store = store;
        Current = store.Load();
        _timer = time.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Update(string json)
    {
        lock (_lock)
        {
            Current = json;
            _dirty = true;
            _timer.Change(Delay, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>저장할 것이 남아 있지 않으면 true.</summary>
    public bool Flush()
    {
        Exception? failure = null;
        lock (_lock)
        {
            if (!_dirty) return true;
            try
            {
                _store.Save(Current!);
                _dirty = false;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                failure = e;
                _timer.Change(Retry, Timeout.InfiniteTimeSpan);
            }
        }
        if (failure is null) return true;
        SaveFailed?.Invoke(failure);
        return false;
    }
}
