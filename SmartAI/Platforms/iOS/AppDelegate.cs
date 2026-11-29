using Foundation;
using UIKit;
using WebKit;

namespace SmartAI;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

public static class Program
{
    static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}

/// <summary>
/// Giữ nguyên xử lý điều hướng của MAUI (Navigating / Navigated), thêm: HTTPS chứng chỉ tự ký của SmartAI Server (cổng 8443)
/// chỉ được chấp nhận khi app đã dò ra máy chủ dùng HTTPS và đúng máy chủ đã đăng nhập (giống SmartAIWebViewClient trên Android).
/// </summary>
public class SmartAINavigationDelegate : Microsoft.Maui.Platform.MauiWebViewNavigationDelegate
{
    public SmartAINavigationDelegate(Microsoft.Maui.Handlers.IWebViewHandler handler) : base(handler) { }

    [Export("webView:didReceiveAuthenticationChallenge:completionHandler:")]
    public void SmartAIAuthenticationChallenge(WKWebView webView, NSUrlAuthenticationChallenge challenge,
        Action<NSUrlSessionAuthChallengeDisposition, NSUrlCredential> completionHandler)
    {
        var space = challenge.ProtectionSpace;
        var trust = space.ServerSecTrust;
        if (string.Equals(space.AuthenticationMethod?.ToString(), NSUrlProtectionSpace.AuthenticationMethodServerTrust?.ToString(), StringComparison.Ordinal) && trust != null &&
            ServerConfig.Https && string.Equals(space.Host, ServerConfig.Host, StringComparison.OrdinalIgnoreCase))
        {
            completionHandler(NSUrlSessionAuthChallengeDisposition.UseCredential, new NSUrlCredential(trust));
            return;
        }
        completionHandler(NSUrlSessionAuthChallengeDisposition.PerformDefaultHandling, null!);
    }
}
