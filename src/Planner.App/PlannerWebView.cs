using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Planner.App;

/// <summary>화면을 띄우고 JSON 메시지를 주고받는 WebView2.</summary>
internal sealed class PlannerWebView : WebView2
{
    private static Task<CoreWebView2Environment>? _environment;

    public event Action<JsonElement>? MessageReceived;

    public PlannerWebView() => DefaultBackgroundColor = Color.FromArgb(0x20, 0x24, 0x2c);

    public async Task LoadAsync(string html)
    {
        _environment ??= CoreWebView2Environment.CreateAsync(null,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WallpaperPlanner", "WebView2"),
            // 아이콘 뒤에 있는 창을 가려진 창으로 보고 그리기를 멈추는 일을 막는다.
            new CoreWebView2EnvironmentOptions("--disable-features=CalculateNativeWinOcclusion"));
        await EnsureCoreWebView2Async(await _environment);

        var settings = CoreWebView2.Settings;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;

        CoreWebView2.ProcessFailed += (_, e) => Log.Write($"WebView2 오류: {e.ProcessFailedKind}");
        CoreWebView2.WebMessageReceived += (_, e) =>
        {
            using var message = JsonDocument.Parse(e.WebMessageAsJson);
            MessageReceived?.Invoke(message.RootElement.Clone());
        };
        NavigateToString(html);
    }

    public void Post(object message) => CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message));
}
