using Microsoft.Web.WebView2.Core;

namespace Planner.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var single = new Mutex(true, "WallpaperPlanner.SingleInstance", out var first);
        ApplicationConfiguration.Initialize();
        if (!first)
        {
            MessageBox.Show("이미 실행 중이에요. 작업 표시줄 오른쪽 아이콘에서 종료한 뒤 다시 실행해 주세요.", "배경화면 플래너");
            return;
        }

        Log.Start();
        Log.Write($"시작, 윈도우 {Environment.OSVersion.Version}");
        Application.ThreadException += (_, e) => Log.Write(e.Exception.ToString());
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"{e.ExceptionObject}");

        try
        {
            Log.Write($"WebView2 {CoreWebView2Environment.GetAvailableBrowserVersionString()}");
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show("Microsoft Edge WebView2 런타임이 없어서 실행할 수 없어요.\n마이크로소프트 홈페이지에서 설치한 뒤 다시 실행해 주세요.",
                "배경화면 플래너");
            return;
        }

        // AppController가 첫 창을 만들기 전에 UI 스레드의 컨텍스트가 필요하다.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        Application.Run(new AppController());
    }
}
