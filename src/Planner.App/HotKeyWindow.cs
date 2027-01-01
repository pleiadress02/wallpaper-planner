using System.Runtime.InteropServices;
using static Planner.App.NativeMethods;

namespace Planner.App;

/// <summary>Ctrl+Alt+P를 받는 보이지 않는 창.</summary>
internal sealed class HotKeyWindow : NativeWindow, IDisposable
{
    private readonly Action _pressed;

    public bool Registered { get; }

    public HotKeyWindow(Action pressed)
    {
        _pressed = pressed;
        CreateHandle(new CreateParams());
        Registered = RegisterHotKey(Handle, 1, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.P);
        if (!Registered) Log.Write($"단축키 등록 실패 {Marshal.GetLastWin32Error()}");
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) _pressed();
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        UnregisterHotKey(Handle, 1);
        DestroyHandle();
    }
}
