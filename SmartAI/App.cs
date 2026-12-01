namespace SmartAI;

public static class MauiProgram
{
    public const string AppVersion = "1.2.3";

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Ô nhập không có gạch chân / viền mặc định (khung bo tròn do Ui.Field vẽ).
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("SmartAIPlain", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            handler.PlatformView.SetPadding(0, handler.PlatformView.PaddingTop, 0, handler.PlatformView.PaddingBottom);
#elif IOS
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#endif
        });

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
            // "SmartAIMic/1": trang web biết app có micro gốc (NativeMic) — dùng được micro cả khi máy chủ chạy http://.
            if (!(s.UserAgentString ?? "").Contains("SmartAI")) s.UserAgentString += " SmartAI/" + AppVersion + " SmartAIMic/1";
            // Micro / camera (Học tiếng Anh, chụp khuôn mặt) + video toàn màn hình (YouTube, camera).
            if (handler is Microsoft.Maui.Handlers.WebViewHandler wh)
            {
                handler.PlatformView.SetWebChromeClient(new SmartAIChromeClient(wh));
                handler.PlatformView.SetWebViewClient(new SmartAIWebViewClient(wh));
            }
#elif IOS
            handler.PlatformView.CustomUserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Mobile/15E148 SmartAI/" + AppVersion + " SmartAIMic/1";
            // Cầu nối trang web → app (micro gốc, giao diện SmartAI Home): window.webkit.messageHandlers.smartai.postMessage(json).
            var ucc = handler.PlatformView.Configuration.UserContentController;
            ucc.RemoveScriptMessageHandler("smartai");
            ucc.AddScriptMessageHandler(new SmartAIScriptHandler(handler), "smartai");
            // HTTPS chứng chỉ tự ký của SmartAI Server — chỉ chấp nhận cho đúng máy chủ đã đăng nhập (xem Platforms/iOS/AppDelegate.cs).
            handler.PlatformView.NavigationDelegate = new SmartAINavigationDelegate(handler);
#endif
        });
        return builder.Build();
    }
}

public class App : Application
{
    public static readonly Color Bg = Color.FromArgb("#071330");

    /// <summary>App quay lại tiền cảnh (vd. sau khi bật "Cho phép từ nguồn này" để cài bản cập nhật).</summary>
    public static event Action? Resumed;

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Chế độ "Máy chủ" (IP + cổng) hoặc "Tài khoản SmartAI" (SmartAI Cloud) — xem Cloud.cs.
        return new Window(Cloud.StartPage()) { Title = "SmartAI" };
    }

    protected override void OnStart()
    {
        base.OnStart();
        // Kiểm tra bản mới ngầm (tối đa 1 lần / ngày), sau khi giao diện đã hiện.
        _ = Task.Run(async () => { await Task.Delay(5000); await Updater.AutoCheckAsync(); });
    }

    protected override void OnResume()
    {
        base.OnResume();
        Resumed?.Invoke();
    }

    public static Page? CurrentPage => Current?.Windows.FirstOrDefault()?.Page;

    /// <summary>Đổi trang gốc (Đăng nhập ⇄ Giao diện web).</summary>
    public static void Show(Page page)
    {
        var w = Current?.Windows.FirstOrDefault();
        if (w != null) w.Page = page;
    }
}

/// <summary>Lưu thông tin máy chủ SmartHome AI trên điện thoại.</summary>
public static class ServerConfig
{
    /// <summary>Kiểu địa chỉ (giữ cho tương thích danh sách nhà trên SmartAI Cloud, không còn chọn trên màn hình).</summary>
    public static string Type { get => Preferences.Get("server_type", "local_ip"); set => Preferences.Set("server_type", value); }
    public static string Host { get => Preferences.Get("server_host", ""); set => Preferences.Set("server_host", value); }
    public static int Port { get => Preferences.Get("server_port", 6060); set => Preferences.Set("server_port", value); }
    public static bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
    /// <summary>HTTPS: do app tự dò khi đăng nhập (thử http rồi https trên đúng cổng đã nhập).</summary>
    public static bool Https { get => Preferences.Get("server_https", false); set => Preferences.Set("server_https", value); }
    /// <summary>Cổng thường dùng cho HTTPS (dò https trước).</summary>
    public static bool LikelyHttps(int port) => port is 443 or 8443 or 5443;
    /// <summary>Nhà lưu trên SmartAI Cloud bởi bản cũ: cổng 443 / 8443 / 5443 luôn là HTTPS.</summary>
    public static bool UseHttps(int port, bool https) => https || LikelyHttps(port);
    public static string Url => $"{(Https ? "https" : "http")}://{Host}:{Port}/";

    /// <summary>"Ghi nhớ": lưu tài khoản (Preferences) + mật khẩu (SecureStorage — Keystore / Keychain).</summary>
    public static bool Remember { get => Preferences.Get("server_remember", false); set => Preferences.Set("server_remember", value); }
    public static string User { get => Preferences.Get("server_user", ""); set => Preferences.Set("server_user", value); }
    /// <summary>Tự đăng nhập khi mở app (có "Ghi nhớ" và chưa bấm Đăng xuất).</summary>
    public static bool AutoLogin { get => Preferences.Get("server_auto", false); set => Preferences.Set("server_auto", value); }

    public static async Task<string?> GetPasswordAsync()
    {
        try { return await SecureStorage.Default.GetAsync("server_pass"); } catch { return null; }
    }

    public static async Task SaveCredentialsAsync(bool remember, string user, string pass)
    {
        Remember = remember;
        if (remember)
        {
            User = user;
            try { await SecureStorage.Default.SetAsync("server_pass", pass); } catch { /* máy không có Keystore — chỉ nhớ tài khoản */ }
        }
        else
        {
            User = "";
            try { SecureStorage.Default.Remove("server_pass"); } catch { }
        }
        AutoLogin = remember;
    }

    /// <summary>
    /// Ô "IP máy chủ": "192.168.1.10", "192.168.1.10:6060", "https://nha.ddns.net:8443/abc" → (host, cổng nếu có, kiểu nếu gõ rõ).
    /// </summary>
    public static (string host, int port, string scheme) Parse(string input)
    {
        var h = (input ?? "").Trim();
        var scheme = "";
        var m = System.Text.RegularExpressions.Regex.Match(h, "^(https?)://", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (m.Success) { scheme = m.Groups[1].Value.ToLowerInvariant(); h = h[m.Length..]; }
        h = h.Split('/', '?', '#')[0];
        if (h.Contains('@')) h = h[(h.LastIndexOf('@') + 1)..];
        int port = 0;
        var i = h.LastIndexOf(':');
        if (i > 0 && h.IndexOf(':') == i && int.TryParse(h[(i + 1)..], out var p)) { port = p; h = h[..i]; }
        return (h, port, scheme);
    }

    public static string CleanHost(string input) => Parse(input).host;
}
