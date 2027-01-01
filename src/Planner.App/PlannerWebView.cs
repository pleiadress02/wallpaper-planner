using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Planner.App;

/// <summary>exe에 들어 있는 화면을 띄우고 JSON 메시지를 주고받는 WebView2.</summary>
internal sealed class PlannerWebView : WebView2
{
    private const string Origin = "https://planner.local/";
    private static Task<CoreWebView2Environment>? _environment;

    public event Action<JsonElement>? MessageReceived;

    public PlannerWebView() => AllowExternalDrop = false;

    public async Task LoadAsync()
    {
        _environment ??= CoreWebView2Environment.CreateAsync(null,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WallpaperPlanner", "WebView2"),
            // 아이콘 뒤에 있는 창을 가려진 창으로 보고 그리기를 멈추는 일을 막는다.
            new CoreWebView2EnvironmentOptions("--disable-features=CalculateNativeWinOcclusion"));
        var environment = await _environment;
        await EnsureCoreWebView2Async(environment);

        var settings = CoreWebView2.Settings;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsGeneralAutofillEnabled = false;

        CoreWebView2.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        CoreWebView2.WebResourceRequested += (_, e) => e.Response = Serve(environment, e.Request.Uri);
        CoreWebView2.NewWindowRequested += (_, e) => e.Handled = true;
        CoreWebView2.NavigationCompleted += (_, e) => Log.Write($"화면 불러옴: {e.IsSuccess} {e.WebErrorStatus}");
        CoreWebView2.ProcessFailed += (_, e) =>
        {
            Log.Write($"WebView2 오류: {e.ProcessFailedKind}");
            // 다시 불러오면 화면이 ready를 보내고, 들고 있던 문서로 다시 채워진다.
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke(Reload);
        };
        CoreWebView2.WebMessageReceived += (_, e) =>
        {
            using var message = JsonDocument.Parse(e.WebMessageAsJson);
            MessageReceived?.Invoke(message.RootElement.Clone());
        };
        CoreWebView2.Navigate(Origin + "index.html");
    }

    public void Post(object message) => CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message));

    /// <summary>우리 화면 파일만 내주고 바깥 주소는 모두 막는다.</summary>
    private static CoreWebView2WebResourceResponse Serve(CoreWebView2Environment environment, string uri)
    {
        var path = uri.StartsWith(Origin, StringComparison.Ordinal) ? uri[Origin.Length..] : "";
        var file = typeof(PlannerWebView).Assembly.GetManifestResourceStream("ui/" + path);
        if (file is null) return environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
        var type = Path.GetExtension(path) switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            ".woff2" => "font/woff2",
            _ => "application/octet-stream",
        };
        return environment.CreateWebResourceResponse(file, 200, "OK", $"Content-Type: {type}");
    }
}
