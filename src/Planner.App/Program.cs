using System.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace Planner.App;

internal static class Program
{
    public const string AutoStartArgument = "--autostart";
    public const string UpdatedArgument = "--updated";

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var updated = args.Contains(UpdatedArgument);
        var manual = !updated && !args.Contains(AutoStartArgument);
        try { Run(manual, updated); }
        catch (Exception e)
        {
            // 조용히 꺼지면 왜 안 켜지는지 알 길이 없다.
            Log.Write(e.ToString());
            MessageBox.Show($"켜는 중에 문제가 생겼어요.\n\n{e.Message}\n\n기록 파일: {Log.FilePath}", "배경화면 플래너");
        }
    }

    private static void Run(bool manual, bool updated)
    {
        using var single = new Mutex(false, "WallpaperPlanner.SingleInstance");
        // 업데이트로 켜졌을 때는 옛 버전이 마저 꺼지기를 기다린다.
        if (!Acquire(single, updated ? TimeSpan.FromSeconds(30) : TimeSpan.Zero))
        {
            if (!manual) return;
            var answer = MessageBox.Show(
                "플래너나 지난번 시험판이 이미 켜져 있어요.\n끄고 이 파일로 새로 켤까요?",
                "배경화면 플래너", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            StopOthers();
            if (!Acquire(single, TimeSpan.FromSeconds(5)))
                throw new InvalidOperationException("먼저 켜진 플래너를 끄지 못했어요. PC를 다시 시작한 뒤 켜 주세요.");
        }

        Log.Start();
        Log.Write($"버전 {AppController.CurrentVersion.ToString(3)} 시작, 윈도우 {Environment.OSVersion.Version}, 직접 실행={manual}");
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
        Application.Run(new AppController(manual, updated));
    }

    private static bool Acquire(Mutex mutex, TimeSpan wait)
    {
        try { return mutex.WaitOne(wait); }
        catch (AbandonedMutexException) { return true; }
    }

    private static void StopOthers()
    {
        // 다시 내려받으면 "WallpaperPlanner (1)"처럼 이름이 바뀐다.
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == Environment.ProcessId || !process.ProcessName.StartsWith("WallpaperPlanner")) continue;
                process.Kill();
                process.WaitForExit(5000);
            }
        }
    }
}
