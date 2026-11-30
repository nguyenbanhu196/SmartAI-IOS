using Android.App;
using Android.Content.PM;
using Android.Runtime;
using Android.Views;
using Android.Webkit;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using View = Android.Views.View;

namespace SmartAI;

[Activity(Label = "SmartAI", Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
}

[Application]
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership) { }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

/// <summary>
/// HTTPS chứng chỉ tự ký của SmartAI Server (cổng 8443): chỉ chấp nhận khi app đã dò ra máy chủ dùng HTTPS và đúng máy chủ đã đăng nhập.
/// Cần HTTPS để trang web được dùng micro (Học tiếng Anh nói chuyện bằng giọng nói).
/// </summary>
public class SmartAIWebViewClient(WebViewHandler handler) : MauiWebViewClient(handler)
{
    public override void OnReceivedSslError(Android.Webkit.WebView? view, SslErrorHandler? handler, Android.Net.Http.SslError? error)
    {
        var host = Android.Net.Uri.Parse(error?.Url ?? "")?.Host ?? "";
        if (ServerConfig.Https && string.Equals(host, ServerConfig.Host, StringComparison.OrdinalIgnoreCase)) handler?.Proceed();
        else handler?.Cancel();
    }

    /// <summary>Đăng nhập Google mở bằng trình duyệt của điện thoại (Google chặn đăng nhập trong WebView: "disallowed_useragent").</summary>
    public override bool ShouldOverrideUrlLoading(Android.Webkit.WebView? view, IWebResourceRequest? request)
    {
        var url = request?.Url?.ToString() ?? "";
        var host = request?.Url?.Host ?? "";
        // Web về trang đăng nhập (đăng xuất / hết phiên) → màn hình đăng nhập của app (xem WebPage).
        if (string.Equals(request?.Url?.Scheme, "smartai", StringComparison.OrdinalIgnoreCase))
        {
            WebPage.RequestNativeLogin();
            return true;
        }
        if (host.EndsWith("accounts.google.com", StringComparison.OrdinalIgnoreCase))
        {
            _ = Launcher.Default.OpenAsync(url);
            return true;
        }
        return base.ShouldOverrideUrlLoading(view, request);
    }
}

/// <summary>
/// WebChromeClient của app: cấp quyền micro / camera cho trang SmartHome AI (chỉ trang của Server đang kết nối),
/// và cho phép video (YouTube, camera) xem toàn màn hình.
/// </summary>
public class SmartAIChromeClient(WebViewHandler handler) : MauiWebChromeClient(handler)
{
    private View? _fullView;
    private ICustomViewCallback? _fullCallback;

    public override void OnPermissionRequest(PermissionRequest? request)
    {
        if (request == null) return;
        var origin = request.Origin?.Host ?? "";
        if (!string.Equals(origin, ServerConfig.Host, StringComparison.OrdinalIgnoreCase)) { request.Deny(); return; }
        // Xin quyền hệ thống (lần đầu) rồi cấp cho trang web.
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            var res = request.GetResources() ?? [];
            var ok = true;
            if (res.Contains(PermissionRequest.ResourceAudioCapture)) ok &= await Permissions.RequestAsync<Permissions.Microphone>() == PermissionStatus.Granted;
            if (res.Contains(PermissionRequest.ResourceVideoCapture)) ok &= await Permissions.RequestAsync<Permissions.Camera>() == PermissionStatus.Granted;
            if (ok) request.Grant(res); else request.Deny();
        });
    }

    /// <summary>Cầu nối trang web → app: window.prompt('smartai:bridge', json) — trả lời ngay (không hiện hộp thoại), kết quả gửi lại qua NativeBridge.</summary>
    public override bool OnJsPrompt(Android.Webkit.WebView? view, string? url, string? message, string? defaultValue, JsPromptResult? result)
    {
        if (message == "smartai:bridge")
        {
            result?.Confirm("");
            if (handler.VirtualView is Microsoft.Maui.Controls.WebView web) NativeBridge.Handle(web, view?.Url ?? url, defaultValue ?? "");
            return true;
        }
        return base.OnJsPrompt(view, url, message, defaultValue, result);
    }

    public override void OnShowCustomView(View? view, ICustomViewCallback? callback)
    {
        var activity = Platform.CurrentActivity;
        if (view == null || activity?.Window?.DecorView is not ViewGroup decor) { callback?.OnCustomViewHidden(); return; }
        _fullView = view; _fullCallback = callback;
        decor.AddView(view, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        activity.RequestedOrientation = ScreenOrientation.Sensor;
    }

    public override void OnHideCustomView()
    {
        var activity = Platform.CurrentActivity;
        if (_fullView != null && activity?.Window?.DecorView is ViewGroup decor) decor.RemoveView(_fullView);
        _fullView = null;
        _fullCallback?.OnCustomViewHidden();
        _fullCallback = null;
    }
}
