using System.Runtime.InteropServices;
using static Planner.App.NativeMethods;

namespace Planner.App;

/// <summary>
/// 창을 바탕화면 아이콘 뒤에 붙인다. 윈도우의 공식 기능이 아니다.
/// 옛 구조: 아이콘 창(SHELLDLL_DefView) 뒤에 있는 최상위 WorkerW의 자식이 된다.
/// 새 구조(최근 윈도우 11): Progman의 자식이 되고, 순서를 아이콘 창 바로 아래로 맞춘다.
/// </summary>
internal sealed unsafe class DesktopLayer
{
    private IntPtr _host;
    private bool _raised;

    public bool Attach(IntPtr hwnd, Rectangle screenBounds)
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            Log.Write("attach: Progman 없음");
            return false;
        }

        var raised = _raised = HasExStyle(progman, WS_EX_NOREDIRECTIONBITMAP);
        SendMessageTimeout(progman, 0x052C, 0xD, 0x1, 0, 1000, out _);

        var (iconView, worker) = (IntPtr.Zero, IntPtr.Zero);
        for (var attempt = 0; attempt < 10 && worker == IntPtr.Zero; attempt++)
        {
            if (attempt > 0) Thread.Sleep(100);
            (iconView, worker) = raised ? FindInProgman(progman) : FindTopLevel();
        }
        Log.Write($"attach: 구조={(raised ? "새" : "옛")} progman={progman:x} 아이콘={iconView:x} worker={worker:x}");

        _host = raised ? progman : worker;
        if (_host == IntPtr.Zero || (raised && iconView == IntPtr.Zero)) return false;

        var style = (long)GetWindowLongPtr(hwnd, GWL_STYLE);
        SetWindowLongPtr(hwnd, GWL_STYLE, (IntPtr)((style & ~WS_POPUP) | WS_CHILD));
        if (raised)
        {
            var ex = (long)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, (IntPtr)(ex | WS_EX_LAYERED));
            if (!SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA))
                Log.Write($"attach: 레이어 설정 실패 {Marshal.GetLastWin32Error()}");
        }

        SetParent(hwnd, _host);
        var error = Marshal.GetLastWin32Error();
        if (GetParent(hwnd) != _host)
        {
            Log.Write($"attach: SetParent 실패 {error}");
            return false;
        }

        var placed = Place(hwnd, screenBounds);
        KeepOrder(hwnd);
        return placed;
    }

    public bool Place(IntPtr hwnd, Rectangle screenBounds)
    {
        // 보조 모니터가 왼쪽이나 위에 있으면 부모 창의 원점이 화면 원점과 다르다.
        var origin = new POINT { X = screenBounds.X, Y = screenBounds.Y };
        MapWindowPoints(IntPtr.Zero, _host, &origin, 1);
        var placed = SetWindowPos(hwnd, IntPtr.Zero, origin.X, origin.Y,
            screenBounds.Width, screenBounds.Height, SWP_NOACTIVATE | SWP_NOZORDER | SWP_FRAMECHANGED);
        Log.Write($"배치={placed} 화면={screenBounds} 부모 기준=({origin.X},{origin.Y})");
        return placed;
    }

    /// <summary>탐색기가 재시작되면 부모 창과 함께 우리 창도 사라진다.</summary>
    public bool IsAttached(IntPtr hwnd) => IsWindow(_host) && IsWindow(hwnd) && GetParent(hwnd) == _host;

    /// <summary>새 구조에서 아이콘 창, 우리 창, 원래 배경 순서를 지킨다. 이미 맞으면 아무것도 안 한다.</summary>
    public void KeepOrder(IntPtr hwnd)
    {
        if (!_raised) return;
        var (iconView, worker) = FindInProgman(_host);
        if (iconView != IntPtr.Zero && !IsAbove(iconView, hwnd))
            SetWindowPos(hwnd, iconView, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        if (worker != IntPtr.Zero && IsAbove(worker, hwnd))
            SetWindowPos(worker, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private static bool IsAbove(IntPtr upper, IntPtr lower)
    {
        for (var w = GetWindow(lower, GW_HWNDPREV); w != IntPtr.Zero; w = GetWindow(w, GW_HWNDPREV))
            if (w == upper) return true;
        return false;
    }

    /// <summary>우리 창이 사라진 자리에 원래 배경화면을 다시 그리게 한다.</summary>
    public void Redraw()
    {
        if (_host != IntPtr.Zero)
            RedrawWindow(_host, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN);
    }

    private static (IntPtr IconView, IntPtr Worker) FindInProgman(IntPtr progman) =>
        (FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null),
         FindWindowEx(progman, IntPtr.Zero, "WorkerW", null));

    private static (IntPtr IconView, IntPtr Worker) FindTopLevel()
    {
        var (iconView, worker) = (IntPtr.Zero, IntPtr.Zero);
        EnumWindows((top, _) =>
        {
            var view = FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view == IntPtr.Zero) return true;
            iconView = view;
            worker = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return false;
        }, IntPtr.Zero);
        return (iconView, worker);
    }
}
