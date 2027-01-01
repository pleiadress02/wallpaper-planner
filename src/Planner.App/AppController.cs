using System.Text.Json;
using Microsoft.Win32;
using Planner.Core;

namespace Planner.App;

/// <summary>전체 흐름. 문서 원본을 들고, 배경 창이 늘 제자리에 있게 한다.</summary>
internal sealed class AppController : ApplicationContext
{
    private sealed record Layout(Rectangle Monitor, Rectangle Panel);

    private readonly DocumentHub _hub = new(new PlannerStore(Log.Folder), TimeProvider.System);
    private readonly PlannerSettings _settings = PlannerSettings.Load(Log.Folder);
    private readonly IconWatcher _icons = new();
    private readonly EditForm _edit = new();
    private readonly System.Windows.Forms.Timer _reconcile = new() { Interval = 1000 };
    private readonly SynchronizationContext _ui;
    private readonly NotifyIcon _tray;
    private WallpaperForm? _wallpaper;
    private DesktopClickWatcher? _clicks;
    private HotKeyWindow? _hotKey;
    private Layout _layout;
    private int _failedAttaches;
    private bool _everAttached;
    private bool _warnedSave;
    private bool _checkingUpdate;
    private readonly Updater _updater = new(
        new HttpClient
        {
            // 환경 변수는 배포 전 시험에서 업데이트 과정을 끝까지 돌려 볼 때 쓴다.
            BaseAddress = new Uri(Environment.GetEnvironmentVariable("WALLPAPER_PLANNER_UPDATE_URL")
                ?? "https://github.com/pleiadress02/wallpaper-planner/releases/latest/download/"),
            Timeout = TimeSpan.FromMinutes(10),
        },
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WallpaperPlanner", "update"));
    private readonly WelcomeForm? _welcome;
    private readonly TaskCompletionSource _wallpaperReady = new();

    public static Version CurrentVersion => typeof(AppController).Assembly.GetName().Version!;

    public AppController(bool manual, bool updated)
    {
        if (manual)
        {
            _welcome = new WelcomeForm();
            _welcome.Show();
        }
        _ui = SynchronizationContext.Current!;
        _layout = Measure();
        _tray = CreateTray();
        _hub.SaveFailed += e => _ui.Post(_ => WarnSave(e), null);
        SystemEvents.SessionEnding += OnSessionEnding;
        _reconcile.Tick += (_, _) => Reconcile();
        _ = StartAsync(updated);
    }

    private async Task StartAsync(bool updated)
    {
        // 실패했을 때 ExitThread가 먹히려면 메시지 루프가 먼저 돌고 있어야 한다.
        await Task.Yield();
        try
        {
            ApplyTheme();
            AutoStart.Apply(_settings.AutoStart);
            // 아이콘 자리를 알고 나서 그려야 켤 때 달력이 옆으로 움직이지 않는다.
            await Task.WhenAny(_icons.FirstRead, Task.Delay(2000));
            _layout = Measure();

            _edit.Web.MessageReceived += OnEditMessage;
            _edit.EditEnded += () => _hub.Flush();
            Reconcile();
            await _edit.PrepareAsync(_layout.Monitor, _layout.Panel);

            _clicks = new DesktopClickWatcher();
            _clicks.EmptyDesktopDoubleClicked += p => { if (_layout.Panel.Contains(p)) BeginEdit(p); };
            _hotKey = new HotKeyWindow(() => BeginEdit(null));
            _reconcile.Start();
            if (await Task.WhenAny(_wallpaperReady.Task, Task.Delay(20_000)) != _wallpaperReady.Task)
                throw new TimeoutException("달력 화면이 20초 안에 뜨지 않았다");
            _welcome?.Ready();
            if (!_hotKey.Registered) Notify("Ctrl+Alt+P를 다른 프로그램이 쓰고 있어요. 빈 곳 더블클릭으로 편집해 주세요.");
            else if (updated) Notify($"새 버전 {CurrentVersion.ToString(3)}로 바뀌었어요.");
            Updater.CleanUp(Environment.ProcessPath!);
            _ = UpdateLoopAsync();
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Fail("시작하지 못했어요.");
        }
    }

    // ---------- 창 자리 맞추기 ----------

    private Layout Measure()
    {
        var screen = Screen.PrimaryScreen!;
        var work = screen.WorkingArea;
        var reserved = _icons.Latest is { } icons
            ? PanelLayout.ReservedWidth(icons.Icons, icons.SpacingX, work)
            : 3 * 76 * _edit.DeviceDpi / 96;
        return new Layout(screen.Bounds, PanelLayout.PanelBounds(work, reserved));
    }

    /// <summary>탐색기 재시작, 해상도, 배율, 작업 표시줄, 아이콘 줄 수가 바뀌면 다시 맞춘다.</summary>
    private void Reconcile()
    {
        var layout = Measure();
        if (layout != _layout)
        {
            _layout = layout;
            Log.Write($"달력 영역 {layout.Panel}");
            if (_wallpaper is { IsAttached: true }) _wallpaper.Place(layout.Monitor);
            _edit.Place(layout.Monitor, layout.Panel);
            var message = new { type = "layout", panel = PanelMessage() };
            _wallpaper?.Web.Post(message);
            _edit.Web.Post(message);
        }

        if (_wallpaper is { IsAttached: true }) _wallpaper.KeepOrder();
        else RebuildWallpaper();
    }

    private void RebuildWallpaper()
    {
        // Dispose가 실패해도 다음 차례에 새로 만들 수 있게 먼저 비운다.
        if (_wallpaper is { } lost)
        {
            Log.Write("배경 창이 떨어져서 다시 붙인다");
            _wallpaper = null;
            lost.Dispose();
        }

        var wallpaper = new WallpaperForm(_layout.Monitor);
        wallpaper.BackColor = wallpaper.Web.DefaultBackgroundColor = ThemeColor;
        if (!wallpaper.AttachToDesktop(_layout.Monitor))
        {
            wallpaper.Dispose();
            // 윈도우를 막 켰거나 탐색기가 재시작되는 중이면 잠시 뒤에 된다. 한 번 붙은 적이 있으면 계속 기다린다.
            if (!_everAttached && ++_failedAttaches == 15) Fail("바탕화면 뒤에 붙이지 못했어요.");
            return;
        }
        _everAttached = true;
        _wallpaper = wallpaper;
        wallpaper.Web.MessageReceived += m =>
        {
            if (TypeOf(m) != "ready") return;
            SendInit(wallpaper.Web, "wallpaper");
            _wallpaperReady.TrySetResult();
        };
        _ = LoadWallpaperAsync(wallpaper);
    }

    private async Task LoadWallpaperAsync(WallpaperForm wallpaper)
    {
        try { await wallpaper.Web.LoadAsync(); }
        catch (Exception e) when (wallpaper != _wallpaper || !wallpaper.IsAttached)
        {
            Log.Write($"불러오는 중에 배경 창이 사라짐: {e.Message}");
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Fail("달력 화면을 띄우지 못했어요.");
        }
    }

    // ---------- 화면과 주고받기 ----------

    private static string? TypeOf(JsonElement message) => message.GetProperty("type").GetString();

    private void OnEditMessage(JsonElement message)
    {
        switch (TypeOf(message))
        {
            case "ready":
                SendInit(_edit.Web, "edit");
                break;
            case "save":
                var doc = message.GetProperty("doc");
                _hub.Update(doc.GetRawText());
                _wallpaper?.Web.Post(new { type = "state", doc });
                break;
        }
    }

    private void SendInit(PlannerWebView web, string mode)
    {
        JsonElement? doc = _hub.Current is { } json ? JsonSerializer.Deserialize<JsonElement>(json) : null;
        web.Post(new { type = "init", mode, doc, theme = _settings.Theme, panel = PanelMessage() });
        Log.Write($"화면 준비됨: {mode}");
    }

    /// <summary>모니터 왼쪽 위를 기준으로 한 실제 픽셀.</summary>
    private object PanelMessage()
    {
        var (monitor, panel) = _layout;
        return new { x = panel.X - monitor.X, y = panel.Y - monitor.Y, width = panel.Width, height = panel.Height };
    }

    private void BeginEdit(Point? at) => _edit.BeginEdit(_layout.Monitor, _layout.Panel, at);

    // ---------- 업데이트 ----------

    private async Task UpdateLoopAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(15));
        while (true)
        {
            await CheckUpdateAsync(manual: false);
            await Task.Delay(TimeSpan.FromHours(3));
        }
    }

    private async Task CheckUpdateAsync(bool manual)
    {
        if (_checkingUpdate) return;
        _checkingUpdate = true;
        try
        {
            if (manual) Notify("새 버전을 확인하고 있어요.");
            var fresh = await _updater.DownloadNewerAsync(CurrentVersion, CancellationToken.None);
            if (fresh is null)
            {
                if (manual) Notify("이미 최신 버전이에요.");
                return;
            }
            Log.Write($"새 버전 받음: {Path.GetFileName(fresh)}");
            // 적는 도중에 화면이 바뀌지 않게 편집이 끝나고, 저장까지 된 뒤에 바꾼다.
            while (_edit.Visible || _welcome is { Visible: true } || !_hub.Flush()) await Task.Delay(3000);

            var exe = Environment.ProcessPath!;
            Updater.Swap(exe, fresh);
            System.Diagnostics.Process.Start(exe, Program.UpdatedArgument);
            ExitThread();
        }
        catch (Exception e)
        {
            // 인터넷이 끊겼거나 폴더에 쓸 수 없어도 플래너는 계속 쓸 수 있어야 한다.
            Log.Write($"업데이트 실패: {e.GetType().Name} {e.Message}");
            if (manual) Notify("업데이트하지 못했어요. 인터넷 연결을 확인해 주세요.");
        }
        finally { _checkingUpdate = false; }
    }

    // ---------- 트레이와 설정 ----------

    private NotifyIcon CreateTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("편집 (Ctrl+Alt+P)", null, (_, _) => BeginEdit(null));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Toggle("밝은 테마", _settings.Theme == "light", on =>
        {
            _settings.Theme = on ? "light" : "dark";
            ApplyTheme();
        }));
        menu.Items.Add(Toggle("윈도우 시작할 때 실행", _settings.AutoStart, on =>
        {
            _settings.AutoStart = on;
            AutoStart.Apply(on);
        }));
        menu.Items.Add($"업데이트 확인 (지금 {CurrentVersion.ToString(3)})", null, (_, _) => _ = CheckUpdateAsync(manual: true));
        menu.Items.Add("기록 파일 위치 열기", null, (_, _) =>
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{Log.FilePath}\""));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("종료", null, (_, _) => ExitThread());

        using var icon = typeof(AppController).Assembly.GetManifestResourceStream("app.ico")!;
        return new NotifyIcon
        {
            Icon = new Icon(icon, SystemInformation.SmallIconSize), Text = "배경화면 플래너",
            ContextMenuStrip = menu, Visible = true,
        };
    }

    private ToolStripMenuItem Toggle(string text, bool on, Action<bool> changed)
    {
        var item = new ToolStripMenuItem(text) { Checked = on, CheckOnClick = true };
        item.CheckedChanged += (_, _) =>
        {
            changed(item.Checked);
            try { _settings.Save(Log.Folder); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write($"설정 저장 실패: {e.Message}"); }
        };
        return item;
    }

    private Color ThemeColor => _settings.Theme == "light" ? Color.White : Color.FromArgb(0x19, 0x19, 0x19);

    private void ApplyTheme()
    {
        foreach (var (form, web) in new (Form?, PlannerWebView?)[] { (_edit, _edit.Web), (_wallpaper, _wallpaper?.Web) })
        {
            if (form is null || web is null) continue;
            form.BackColor = web.DefaultBackgroundColor = ThemeColor;
            web.Post(new { type = "theme", theme = _settings.Theme });
        }
    }

    private void Notify(string text) => _tray.ShowBalloonTip(5000, "배경화면 플래너", text, ToolTipIcon.Info);

    private void WarnSave(Exception e)
    {
        Log.Write($"저장 실패: {e.Message}");
        if (_warnedSave) return;
        _warnedSave = true;
        Notify("저장하지 못했어요. 디스크 공간을 확인해 주세요. 내용은 들고 있다가 계속 다시 저장해 볼게요.");
    }

    private void Fail(string what)
    {
        _reconcile.Stop();
        MessageBox.Show($"{what}\n\n이 파일을 보내 주시면 원인을 찾을 수 있어요.\n{Log.FilePath}", "배경화면 플래너");
        ExitThread();
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e) => _hub.Flush();

    protected override void ExitThreadCore()
    {
        SystemEvents.SessionEnding -= OnSessionEnding;
        _reconcile.Stop();
        _hub.Flush();
        _clicks?.Dispose();
        _hotKey?.Dispose();
        _icons.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _welcome?.Close();
        _edit.Close();
        _wallpaper?.Close();
        Log.Write("종료");
        base.ExitThreadCore();
    }
}
