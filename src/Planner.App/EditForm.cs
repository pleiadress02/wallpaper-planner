using static Planner.App.NativeMethods;

namespace Planner.App;

/// <summary>플래너 영역에만 겹쳐 뜨는 편집 창. 배경 창과 픽셀 단위로 같은 그림을 보여 준다.</summary>
internal sealed class EditForm : Form
{
    public PlannerWebView Web { get; } = new();

    public event Action? EditEnded;

    public EditForm()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Web.DefaultBackgroundColor;
        Controls.Add(Web);
        Web.MessageReceived += m =>
        {
            if (m.GetProperty("type").GetString() == "endEdit") EndEdit();
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= WS_EX_TOOLWINDOW;
            return p;
        }
    }

    /// <summary>숨은 상태로 창과 화면을 미리 준비해 첫 편집이 바로 뜨게 한다.</summary>
    public Task PrepareAsync(Rectangle monitor, Rectangle panel, string html)
    {
        Place(monitor, panel);
        _ = Handle;
        return Web.LoadAsync(html);
    }

    public void BeginEdit(Rectangle monitor, Rectangle panel, Point? at)
    {
        if (Visible) return;
        Place(monitor, panel);
        Show();
        Place(monitor, panel);
        TakeForeground();
        Web.Focus();

        var scale = DeviceDpi / 96.0;
        Web.Post(at is { } p
            ? new { type = "beginEdit", x = (double?)((p.X - monitor.X) / scale), y = (double?)((p.Y - monitor.Y) / scale) }
            : new { type = "beginEdit", x = (double?)null, y = (double?)null });
        Log.Write($"편집 시작: 앞에 옴={GetForegroundWindow() == Handle} 창={Bounds} 배율={scale}");
    }

    public void EndEdit()
    {
        if (!Visible) return;
        Hide();
        Log.Write("편집 끝");
        EditEnded?.Invoke();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        EndEdit();
    }

    private void Place(Rectangle monitor, Rectangle panel)
    {
        Bounds = panel;
        // 안쪽 화면은 모니터 전체 크기라서 창이 잘라 보여 주는 부분이 배경과 그대로 겹친다.
        Web.Bounds = new Rectangle(monitor.X - panel.X, monitor.Y - panel.Y, monitor.Width, monitor.Height);
    }

    private void TakeForeground()
    {
        if (SetForegroundWindow(Handle) && GetForegroundWindow() == Handle) return;
        // 다른 프로그램이 앞에 있으면 윈도우가 거절할 수 있어서, 그 입력 흐름에 잠깐 붙어서 가져온다.
        var mine = GetCurrentThreadId();
        var theirs = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
        if (theirs == 0 || theirs == mine || !AttachThreadInput(mine, theirs, true)) return;
        try { SetForegroundWindow(Handle); }
        finally { AttachThreadInput(mine, theirs, false); }
    }
}
