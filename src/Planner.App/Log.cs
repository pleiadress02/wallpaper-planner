namespace Planner.App;

/// <summary>문제가 생겼을 때 보내 줄 수 있는 기록. 플래너에 적은 내용은 남기지 않는다.</summary>
internal static class Log
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WallpaperPlanner");
    public static readonly string FilePath = Path.Combine(Folder, "planner.log");

    public static void Start()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, "");
    }

    public static void Write(string line)
    {
        try { File.AppendAllText(FilePath, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}"); }
        catch (IOException) { }
    }
}
