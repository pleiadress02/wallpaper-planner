using System.Runtime.InteropServices;
using Planner.Core;
using static Planner.App.NativeMethods;

namespace Planner.App;

/// <summary>바탕화면 빈 곳의 더블클릭을 알린다. UI 스레드에서 만들어야 한다.</summary>
internal sealed unsafe class DesktopClickWatcher : IDisposable
{
    private readonly DoubleClickDetector _detector = new(SystemInformation.DoubleClickTime,
        SystemInformation.DoubleClickSize.Width / 2, SystemInformation.DoubleClickSize.Height / 2);
    private readonly HookProc _callback;
    private readonly IntPtr _hook;
    // 두 번째 클릭이 탐색기까지 전달된 뒤에 편집 창을 띄워야 탐색기가 포커스를 도로 가져가지 않는다.
    private readonly System.Windows.Forms.Timer _settle = new() { Interval = 60 };
    private POINT? _pending;

    public event Action<Point>? EmptyDesktopDoubleClicked;

    public DesktopClickWatcher()
    {
        _settle.Tick += (_, _) => Check();
        _callback = OnMouse;
        _hook = SetWindowsHookEx(WH_MOUSE_LL, _callback, GetModuleHandle(null), 0);
        Log.Write(_hook != IntPtr.Zero ? "마우스 감지 시작" : $"마우스 감지 실패 {Marshal.GetLastWin32Error()}");
    }

    private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            if (wParam == WM_LBUTTONDOWN)
            {
                var p = ((MSLLHOOKSTRUCT*)lParam)->Point;
                _pending = _detector.OnDown(p.X, p.Y, Environment.TickCount64) ? p : null;
            }
            else if (wParam == WM_LBUTTONUP && _pending is not null)
            {
                _settle.Start();
            }
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    private void Check()
    {
        _settle.Stop();
        if (_pending is not { } p) return;
        _pending = null;

        var root = GetAncestor(WindowFromPoint(p), GA_ROOT);
        if (ClassName(root) is not ("Progman" or "WorkerW")) return;

        var iconView = FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
        var list = FindWindowEx(iconView, IntPtr.Zero, "SysListView32", null);
        var selected = IntPtr.Zero;
        if (list != IntPtr.Zero && IsWindowVisible(list))
            SendMessageTimeout(list, LVM_GETSELECTEDCOUNT, 0, 0, 0, 200, out selected);
        Log.Write($"바탕화면 더블클릭 ({p.X},{p.Y}) 선택된 아이콘={selected}");
        if (selected == IntPtr.Zero) EmptyDesktopDoubleClicked?.Invoke(new Point(p.X, p.Y));
    }

    public void Dispose()
    {
        UnhookWindowsHookEx(_hook);
        _settle.Dispose();
    }
}
