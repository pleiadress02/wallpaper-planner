using System.Runtime.InteropServices;
using static Planner.App.NativeMethods;

namespace Planner.App;

/// <summary>바탕화면 아이콘의 화면 좌표와 가로 간격.</summary>
internal sealed record IconSnapshot(Point[] Icons, int SpacingX)
{
    public bool SameAs(IconSnapshot? other) =>
        other is not null && SpacingX == other.SpacingX && Icons.AsSpan().SequenceEqual(other.Icons);
}

/// <summary>탐색기의 공개 COM 인터페이스로 아이콘 위치를 읽는다.</summary>
internal static class DesktopIcons
{
    public static IconSnapshot Read()
    {
        var windows = (IShellWindows)Activator.CreateInstance(
            Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), true)!)!;
        object location = 0, root = null!;
        const int desktop = 8, needDispatch = 1;
        var browserObject = windows.FindWindowSW(ref location, ref root, desktop, out _, needDispatch);

        var service = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        var browserId = typeof(IShellBrowser).GUID;
        var browser = (IShellBrowser)((IServiceProviderCom)browserObject).QueryService(ref service, ref browserId);
        var viewObject = browser.QueryActiveShellView();
        var view = (IFolderView)viewObject;

        ((IShellView)viewObject).GetWindow(out var iconView);
        var list = FindWindowEx(iconView, IntPtr.Zero, "SysListView32", null);
        view.GetSpacing(out var spacing);
        if (list != IntPtr.Zero && !IsWindowVisible(list)) return new([], Math.Max(1, spacing.X));

        const uint allItems = 2;
        view.ItemCount(allItems, out var count);
        if (count > 0 && spacing.X < 20) throw new InvalidOperationException($"아이콘 간격이 이상하다: {spacing.X}");
        var icons = new Point[count];
        for (var i = 0; i < count; i++)
        {
            view.Item(i, out var id);
            try { view.GetItemPosition(id, out var p); icons[i] = ToScreen(list != IntPtr.Zero ? list : iconView, p); }
            finally { Marshal.FreeCoTaskMem(id); }
        }
        return new(icons, Math.Max(1, spacing.X));
    }

    private static unsafe Point ToScreen(IntPtr window, POINT p)
    {
        MapWindowPoints(window, IntPtr.Zero, &p, 1);
        return new Point(p.X, p.Y);
    }

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        int Count { get; }
        [return: MarshalAs(UnmanagedType.IDispatch)] object Item(object index);
        [return: MarshalAs(UnmanagedType.IUnknown)] object NewEnum();
        void Register([MarshalAs(UnmanagedType.IDispatch)] object dispatch, int hwnd, int windowClass, out int cookie);
        void RegisterPending(int threadId, ref object location, ref object root, int windowClass, out int cookie);
        void Revoke(int cookie);
        void OnNavigate(int cookie, ref object location);
        void OnActivated(int cookie, [MarshalAs(UnmanagedType.VariantBool)] bool active);
        [return: MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW(ref object location, ref object root, int windowClass, out int hwnd, int options);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProviderCom
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object QueryService(ref Guid service, ref Guid id);
    }

    // IOleWindow로 물으면 거절하는 구현이 있어서, 그것을 물려받은 IShellView로 부른다.
    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellView
    {
        void GetWindow(out IntPtr hwnd);
    }

    // 쓰지 않는 함수는 자리만 맞춘다.
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void GetWindow();
        void ContextSensitiveHelp();
        void InsertMenusSB();
        void SetMenuSB();
        void RemoveMenusSB();
        void SetStatusTextSB();
        void EnableModelessSB();
        void TranslateAcceleratorSB();
        void BrowseObject();
        void GetViewStateStream();
        void GetControlWindow();
        void SendControlMsg();
        [return: MarshalAs(UnmanagedType.IUnknown)] object QueryActiveShellView();
    }

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFolderView
    {
        void GetCurrentViewMode();
        void SetCurrentViewMode();
        void GetFolder();
        void Item(int index, out IntPtr id);
        void ItemCount(uint flags, out int count);
        void Items();
        void GetSelectionMarkedItem();
        void GetFocusedItem();
        void GetItemPosition(IntPtr id, out POINT point);
        void GetSpacing(out POINT spacing);
    }
}

/// <summary>아이콘 배치를 몇 초마다 확인한다. 탐색기가 멈춰 있어도 화면이 같이 멈추지 않게 따로 돈다.</summary>
internal sealed class IconWatcher : IDisposable
{
    private readonly ManualResetEventSlim _stop = new();
    private volatile IconSnapshot? _latest;
    private string? _lastError;

    /// <summary>마지막으로 읽은 배치. 아직 못 읽었으면 null.</summary>
    public IconSnapshot? Latest => _latest;

    /// <summary>첫 시도가 끝나면 완료된다.</summary>
    public Task FirstRead => _first.Task;
    private readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IconWatcher()
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "icons" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void Run()
    {
        do
        {
            try
            {
                var now = DesktopIcons.Read();
                if (!now.SameAs(_latest))
                    Log.Write($"아이콘 {now.Icons.Length}개, 간격 {now.SpacingX}, x={string.Join(',', now.Icons.Select(p => p.X).Distinct().Order())}");
                _latest = now;
                _lastError = null;
            }
            catch (Exception e)
            {
                // 탐색기가 재시작되는 동안에는 잠깐 실패한다. 마지막 배치를 계속 쓴다.
                if (e.Message != _lastError) Log.Write($"아이콘 위치를 못 읽음: {e.GetType().Name} {e.Message}");
                _lastError = e.Message;
            }
            _first.TrySetResult();
        } while (!_stop.Wait(2000));
    }

    public void Dispose() => _stop.Set();
}
