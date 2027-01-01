using Microsoft.Win32;

namespace Planner.App;

internal static class AutoStart
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "WallpaperPlanner";

    /// <summary>exe를 옮겨도 맞게 켜지도록 실행할 때마다 지금 위치로 다시 적는다.</summary>
    public static void Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            // 압축 파일 안에서 바로 실행하면 곧 지워질 임시 폴더라서 등록하지 않는다.
            var temporary = Environment.ProcessPath!.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase);
            if (enabled && !temporary) key.SetValue(Name, $"\"{Environment.ProcessPath}\" {Program.AutoStartArgument}");
            else if (!enabled) key.DeleteValue(Name, false);
            Log.Write($"시작 시 실행={enabled} 임시 폴더={temporary}");
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Log.Write($"시작 시 실행 설정 실패: {e.Message}");
        }
    }
}
