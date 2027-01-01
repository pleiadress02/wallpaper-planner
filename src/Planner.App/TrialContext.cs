using System.Runtime.InteropServices;
using Planner.Core;
using static Planner.App.NativeMethods;

namespace Planner.App;

/// <summary>시험판의 전체 흐름. 적은 글은 저장하지 않는다.</summary>
internal sealed class TrialContext : ApplicationContext
{
    private const int IconColumns = 1;

    private readonly WallpaperForm _wallpaper;
    private readonly EditForm _edit = new();
    private readonly NotifyIcon _tray;
    private DesktopClickWatcher? _clicks;
    private HotKeyWindow? _hotKey;

    public TrialContext()
    {
        _wallpaper = new WallpaperForm(Monitor);
        var menu = new ContextMenuStrip();
        menu.Items.Add("편집 (Ctrl+Alt+P)", null, (_, _) => BeginEdit(null));
        menu.Items.Add("기록 파일 위치 열기", null, (_, _) =>
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{Log.FilePath}\""));
        menu.Items.Add("종료", null, (_, _) => ExitThread());
        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application, Text = "배경화면 플래너 시험판", ContextMenuStrip = menu, Visible = true,
        };
        _ = StartAsync();
    }

    private static Rectangle Monitor => Screen.PrimaryScreen!.Bounds;

    private Rectangle Panel =>
        PanelLayout.PanelBounds(Screen.PrimaryScreen!.WorkingArea, IconColumns, _edit.DeviceDpi / 96.0);

    private async Task StartAsync()
    {
        // 실패했을 때 ExitThread가 먹히려면 메시지 루프가 먼저 돌고 있어야 한다.
        await Task.Yield();
        try
        {
            using var reader = new StreamReader(
                typeof(TrialContext).Assembly.GetManifestResourceStream("trial.html")!);
            var html = await reader.ReadToEndAsync();

            _wallpaper.Web.MessageReceived += m =>
            {
                if (m.GetProperty("type").GetString() == "ready") SendInit(_wallpaper.Web, "wallpaper");
            };
            _edit.Web.MessageReceived += m =>
            {
                switch (m.GetProperty("type").GetString())
                {
                    case "ready": SendInit(_edit.Web, "edit"); break;
                    case "save": _wallpaper.Web.Post(new { type = "state", doc = m.GetProperty("doc") }); break;
                }
            };

            var attached = _wallpaper.AttachToDesktop(Monitor);
            await _wallpaper.Web.LoadAsync(html);
            await _edit.PrepareAsync(Monitor, Panel, html);

            _clicks = new DesktopClickWatcher();
            _clicks.EmptyDesktopDoubleClicked += p => { if (Panel.Contains(p)) BeginEdit(p); };
            _hotKey = new HotKeyWindow(() => BeginEdit(null));

            if (!attached) Fail("바탕화면 뒤에 붙이지 못했어요.");
            else _tray.ShowBalloonTip(5000, "배경화면 플래너 시험판", "바탕화면 빈 곳을 더블클릭해 보세요.", ToolTipIcon.Info);
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Fail("시작하지 못했어요.");
        }
    }

    private void SendInit(PlannerWebView web, string mode)
    {
        var (monitor, panel, scale) = (Monitor, Panel, _edit.DeviceDpi / 96.0);
        web.Post(new
        {
            type = "init", mode,
            panel = new
            {
                x = (panel.X - monitor.X) / scale, y = (panel.Y - monitor.Y) / scale,
                width = panel.Width / scale, height = panel.Height / scale,
            },
        });
        Log.Write($"화면 준비됨: {mode}");
    }

    private void BeginEdit(Point? at) => _edit.BeginEdit(Monitor, Panel, at);

    private void Fail(string what)
    {
        MessageBox.Show($"{what}\n\n이 파일을 보내 주시면 원인을 찾을 수 있어요.\n{Log.FilePath}", "배경화면 플래너 시험판");
        ExitThread();
    }

    protected override void ExitThreadCore()
    {
        _clicks?.Dispose();
        _hotKey?.DestroyHandle();
        _tray.Visible = false;
        _tray.Dispose();
        _edit.Close();
        _wallpaper.Close();
        Log.Write("종료");
        base.ExitThreadCore();
    }

    private sealed class HotKeyWindow : NativeWindow
    {
        private readonly Action _pressed;

        public HotKeyWindow(Action pressed)
        {
            _pressed = pressed;
            CreateHandle(new CreateParams());
            if (!RegisterHotKey(Handle, 1, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.P))
                Log.Write($"단축키 등록 실패 {Marshal.GetLastWin32Error()}");
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY) _pressed();
            base.WndProc(ref m);
        }

        public override void DestroyHandle()
        {
            UnregisterHotKey(Handle, 1);
            base.DestroyHandle();
        }
    }
}
