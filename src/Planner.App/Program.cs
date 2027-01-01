using Microsoft.Web.WebView2.Core;

namespace Planner.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var single = new Mutex(true, "WallpaperPlanner.SingleInstance", out var first);
        if (!first) return;

        ApplicationConfiguration.Initialize();
        Log.Start();
        Log.Write($"시험판 시작, 윈도우 {Environment.OSVersion.Version}");
        Application.ThreadException += (_, e) => Log.Write(e.Exception.ToString());
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"{e.ExceptionObject}");

        try
        {
            Log.Write($"WebView2 {CoreWebView2Environment.GetAvailableBrowserVersionString()}");
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show("Microsoft Edge WebView2 런타임이 없어서 실행할 수 없어요.\n마이크로소프트 홈페이지에서 설치한 뒤 다시 실행해 주세요.",
                "배경화면 플래너 시험판");
            return;
        }

        Application.Run(new TrialContext());
    }
}
