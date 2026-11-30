using System.Text;
using System.Text.Json;

namespace SmartAI;

/// <summary>
/// Cầu nối trang web ⇄ app:
///   trang → app: Android window.prompt('smartai:bridge', json) (SmartAIChromeClient.OnJsPrompt), iOS window.webkit.messageHandlers.smartai.postMessage(json);
///   app → trang: window.SmartAIBridge._r({id, type, ...}).
/// Quyền: micro cho giao diện SmartAI Home (tệp trong app) và trang của SmartHome Server đang kết nối;
/// gọi API / điều hướng app chỉ cho giao diện SmartAI Home (tệp trong app, không phải trang web bên ngoài).
/// </summary>
public static class NativeBridge
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    /// <summary>JS chạy được qua EvaluateJavaScriptAsync trên cả Android / iOS (mã hoá base64 — không lo ký tự đặc biệt).</summary>
    public static string Wrap(string js) =>
        "eval(decodeURIComponent(escape(atob('" + Convert.ToBase64String(Encoding.UTF8.GetBytes(js)) + "'))))";

    public static void Emit(WebView web, object evt)
    {
        var js = "window.SmartAIBridge&&window.SmartAIBridge._r(" + JsonSerializer.Serialize(evt, J) + ")";
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try { await web.EvaluateJavaScriptAsync(Wrap(js)); } catch { /* trang đã đóng */ }
        });
    }

    public static void Reply(WebView web, string id, object? data) => Emit(web, new { id, type = "reply", ok = true, data });
    public static void Fail(WebView web, string id, string error, bool needLogin = false) => Emit(web, new { id, type = "reply", ok = false, error, needLogin });

    public static string? Str(JsonElement e, string k) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : v.GetRawText() : null;
    public static int Int(JsonElement e, string k) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.TryGetInt32(out var i) ? i : 0;

    /// <summary>Tệp giao diện đóng gói trong app (file://…) — không phải trang mạng.</summary>
    private static bool IsLocal(string? url) => url != null && url.StartsWith("file:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Trang của SmartHome Server mà app đang kết nối.</summary>
    private static bool IsOwnServer(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) return false;
        if (string.Equals(u.Host, ServerConfig.Host, StringComparison.OrdinalIgnoreCase)) return true;
        var h = HomeApi.Current;
        return h != null && (string.Equals(u.Host, h.Host, StringComparison.OrdinalIgnoreCase) || string.Equals(u.Host, h.RemoteHost, StringComparison.OrdinalIgnoreCase));
    }

    public static void Handle(WebView web, string? pageUrl, string json)
    {
        JsonElement m;
        try { m = JsonDocument.Parse(json).RootElement.Clone(); } catch { return; }
        var cmd = Str(m, "cmd") ?? "";
        var id = Str(m, "id") ?? "";
        var local = IsLocal(pageUrl);
        switch (cmd)
        {
            case "mic.start":
                if (!local && !IsOwnServer(pageUrl)) { Emit(web, new { id, type = "error", message = "Trang này không được dùng micro." }); return; }
                _ = NativeMic.StartAsync(web, id, Int(m, "maxMs"), Int(m, "silenceMs"));
                return;
            case "mic.stop":
                NativeMic.Stop(id);
                return;
            default:
                if (!local) return;
                _ = HomeAppPage.HandleAsync(web, id, cmd, m);
                return;
        }
    }
}
