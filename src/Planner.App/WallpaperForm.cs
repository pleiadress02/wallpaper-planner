namespace Planner.App;

/// <summary>아이콘 뒤에 항상 깔려 있는 배경 창.</summary>
internal sealed class WallpaperForm : Form
{
    private readonly DesktopLayer _layer = new();

    public PlannerWebView Web { get; } = new() { Dock = DockStyle.Fill };

    public WallpaperForm(Rectangle monitor)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        // 붙기 전에 앞에서 번쩍이지 않도록 화면 밖에서 만든다.
        Bounds = new Rectangle(new Point(-32000, -32000), monitor.Size);
        Controls.Add(Web);
    }

    protected override bool ShowWithoutActivation => true;

    public bool IsAttached => IsHandleCreated && _layer.IsAttached(Handle);

    public bool AttachToDesktop(Rectangle monitor)
    {
        Show();
        return _layer.Attach(Handle, monitor);
    }

    public void Place(Rectangle monitor) => _layer.Place(Handle, monitor);

    public void KeepOrder() => _layer.KeepOrder(Handle);

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        Hide();
        _layer.Redraw();
    }
}
