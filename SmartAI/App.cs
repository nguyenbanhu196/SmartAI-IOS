namespace SmartAI;

public static class MauiProgram
{
    public const string AppVersion = "1.1.0";

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Đánh dấu WebView là app SmartAI (web hiển thị tên SmartAI + giao diện điện thoại), cho phép phát video tự động.
        Microsoft.Maui.Handlers.WebViewHandler.Mapper.AppendToMapping("SmartAI", (handler, view) =>
        {
#if ANDROID
            var s = handler.PlatformView.Settings;
            s.JavaScriptEnabled = true;
            s.DomStorageEnabled = true;
            s.MediaPlaybackRequiresUserGesture = false;
            s.MixedContentMode = Android.Webkit.MixedContentHandling.AlwaysAllow;
            s.AllowFileAccess = false;
            s.LoadWithOverviewMode = true;
            s.UseWideViewPort = true;
            if (!(s.UserAgentString ?? "").Contains("SmartAI")) s.UserAgentString += " SmartAI/" + AppVersion;
            // Micro / camera (Học tiếng Anh, chụp khuôn mặt) + video toàn màn hình (YouTube, camera).
            if (handler is Microsoft.Maui.Handlers.WebViewHandler wh)
            {
                handler.PlatformView.SetWebChromeClient(new SmartAIChromeClient(wh));
                handler.PlatformView.SetWebViewClient(new SmartAIWebViewClient(wh));
            }
#elif IOS
            handler.PlatformView.CustomUserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Mobile/15E148 SmartAI/" + AppVersion;
#endif
        });
        return builder.Build();
    }
}

public class App : Application
{
    public static readonly Color Bg = Color.FromArgb("#071330");

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Chế độ "Máy chủ" (IP / DDNS) hoặc "Tài khoản SmartAI" (SmartAI Cloud) — xem Cloud.cs.
        return new Window(Cloud.StartPage()) { Title = "SmartAI" };
    }

    /// <summary>Đổi trang gốc (Kết nối ⇄ Giao diện web).</summary>
    public static void Show(Page page)
    {
        var w = Current?.Windows.FirstOrDefault();
        if (w != null) w.Page = page;
    }
}

/// <summary>Lưu thông tin Server trên điện thoại.</summary>
public static class ServerConfig
{
    public static string Type { get => Preferences.Get("server_type", "local_ip"); set => Preferences.Set("server_type", value); }
    public static string Host { get => Preferences.Get("server_host", ""); set => Preferences.Set("server_host", value); }
    public static int Port { get => Preferences.Get("server_port", 5090); set => Preferences.Set("server_port", value); }
    public static bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
    /// <summary>HTTPS: tự bật với cổng 443 / 8443 (HTTPS tích hợp) / 5443 (nginx), hoặc người dùng tích chọn.</summary>
    public static bool Https { get => Preferences.Get("server_https", false); set => Preferences.Set("server_https", value); }
    public static bool UseHttps(int port, bool https) => https || port is 443 or 8443 or 5443;
    public static string Url => $"{(UseHttps(Port, Https) ? "https" : "http")}://{Host}:{Port}/";

    public static string CleanHost(string input)
    {
        var h = input.Trim();
        h = System.Text.RegularExpressions.Regex.Replace(h, "^https?://", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return h.Split('/')[0].Split(':')[0];
    }
}
