namespace Planner.App;

/// <summary>exe를 직접 열었을 때 뜨는 작은 창. 배경화면은 다른 창에 가려져서 켜진 줄 모를 수 있다.</summary>
internal sealed class WelcomeForm : Form
{
    private readonly Label _status = new()
    {
        Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 8), Text = "달력을 켜는 중이에요…",
    };
    private readonly Button _show = new() { Text = "달력 보기", AutoSize = true, Enabled = false };

    public WelcomeForm()
    {
        Text = "배경화면 플래너";
        Font = new Font("맑은 고딕", 10.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ClientSize = new Size(440, 200);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        var close = new Button { Text = "닫기", AutoSize = true };
        close.Click += (_, _) => Close();
        _show.Click += (_, _) => { Close(); ShowDesktop(); };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(12),
        };
        buttons.Controls.AddRange([close, _show]);
        Controls.AddRange([_status, buttons]);
    }

    public void Ready()
    {
        _status.Text = "켜졌어요. 달력은 바탕화면에 깔려 있어요.\n\n"
            + "날짜 칸의 빈 곳을 더블클릭하면 할 일을 적을 수 있어요.\n"
            + "이 창은 닫아도 달력은 계속 켜져 있어요.";
        _show.Enabled = true;
        _show.Focus();
    }

    private static void ShowDesktop()
    {
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!)!;
            shell.MinimizeAll();
        }
        catch (Exception e) { Log.Write($"바탕화면 보기 실패: {e.Message}"); }
    }
}
