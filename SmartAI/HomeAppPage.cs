using System.Text.Json;

namespace SmartAI;

/// <summary>
/// Màn hình chính khi đăng nhập bằng số điện thoại / email: giao diện "SmartAI Home" (Resources/Raw/home — HTML/CSS/JS đóng gói trong app)
/// gồm Trang chủ (thiết bị, phòng), chi tiết thiết bị (đèn, điều hòa, rèm, khoá…), Năng lượng / điện mặt trời, Trợ lý AI, Cài đặt.
/// Dữ liệu lấy từ SmartHome Server của nhà đang chọn qua HomeApi (tự chọn IP trong nhà / IP Public / DDNS).
/// Giao diện đầy đủ giống phần mềm Client chỉ mở khi chọn "Giao diện đầy đủ" hoặc đăng nhập bằng IP máy chủ.
/// </summary>
public class HomeAppPage : ContentPage
{
    /// <summary>Tệp giao diện ở gốc gói app (Resources/Raw) — không dùng thư mục con (iOS có thể đóng gói sai tên).</summary>
    private const string PageFile = "smartai_home.html";

    private readonly WebView _web = new() { BackgroundColor = Color.FromArgb("#0E1116") };
    private readonly Grid _fail;
    private readonly Label _failText = new() { TextColor = Color.FromArgb("#9AA4B2"), FontSize = 14, HorizontalTextAlignment = TextAlignment.Center };
    private static DateTime _bridgeSeen;
    private int _loadSeq;

    public HomeAppPage()
    {
        BackgroundColor = Color.FromArgb("#0E1116");
        NavigationPage.SetHasNavigationBar(this, false);
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetUseSafeArea(this, true);
        Cloud.Mode = "cloud";
        // Chỉ nạp trang khi WebView đã gắn xong (User-Agent, cầu nối app ⇄ trang, WebViewClient của app đã cài) —
        // nạp sớm hơn thì trang không gọi được app → màn hình đen.
        _web.HandlerChanged += (_, _) => { if (_web.Handler != null && _web.Source == null) Load(); };
        _web.Navigated += (_, e) => { if (e.Result != WebNavigationResult.Success && e.Url?.Contains(PageFile) == true) ShowFail("Không mở được giao diện SmartAI Home."); };

        var retry = new Button { Text = "Thử lại", BackgroundColor = Color.FromArgb("#FF8A1E"), TextColor = Colors.White, CornerRadius = 14, HeightRequest = 46 };
        retry.Clicked += (_, _) => Load();
        var full = new Button { Text = "Mở giao diện đầy đủ", BackgroundColor = Color.FromArgb("#1C2230"), TextColor = Colors.White, CornerRadius = 14, HeightRequest = 46 };
        full.Clicked += async (_, _) =>
        {
            if (HomeApi.Current is not { } h) { App.Show(new HomesPage()); return; }
            try { await Cloud.OpenFullAsync(h); } catch (Exception ex) { _failText.Text = ex.Message; }
        };
        var logout = new Button { Text = "Đăng xuất", BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#9AA4B2") };
        logout.Clicked += (_, _) => { Cloud.Logout(); HomeApi.Reset(); App.Show(new CloudLoginPage()); };
        _fail = new Grid
        {
            IsVisible = false, BackgroundColor = Color.FromArgb("#0E1116"), Padding = 30,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 14, VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label { Text = "⚠", FontSize = 44, TextColor = Color.FromArgb("#FF8A1E"), HorizontalOptions = LayoutOptions.Center },
                        new Label { Text = "Không mở được SmartAI Home", FontSize = 17, TextColor = Colors.White, HorizontalOptions = LayoutOptions.Center },
                        _failText, retry, full, logout,
                    },
                },
            },
        };
        Content = new Grid { Children = { _web, _fail } };
    }

    /// <summary>Nạp (lại) giao diện; sau 15 giây trang chưa liên lạc được với app → màn hình lỗi của app (Thử lại / Giao diện đầy đủ / Đăng xuất).</summary>
    private void Load()
    {
        var seq = ++_loadSeq;
        var started = DateTime.UtcNow;
        _fail.IsVisible = false;
        if (_web.Source is UrlWebViewSource) _web.Reload();
        else _web.Source = new UrlWebViewSource { Url = PageFile };
        Dispatcher.StartTimer(TimeSpan.FromSeconds(15), () =>
        {
            if (seq == _loadSeq && _bridgeSeen < started) ShowFail("Giao diện không phản hồi. Bấm Thử lại, hoặc mở giao diện đầy đủ của nhà đang chọn.");
            return false;
        });
    }

    private void ShowFail(string msg) => MainThread.BeginInvokeOnMainThread(() => { _failText.Text = msg; _fail.IsVisible = true; });

    protected override bool OnBackButtonPressed()
    {
        _ = _web.EvaluateJavaScriptAsync(NativeBridge.Wrap("window.SmartHome&&window.SmartHome.back()"));
        return true;
    }

    private static Page Main() => new HomeAppPage();

    /// <summary>Lệnh từ giao diện SmartAI Home (NativeBridge).</summary>
    public static async Task HandleAsync(WebView web, string id, string cmd, JsonElement m)
    {
        _bridgeSeen = DateTime.UtcNow;
        try
        {
            switch (cmd)
            {
                case "state":
                    NativeBridge.Reply(web, id, await StateAsync());
                    return;

                case "select":
                    HomeApi.CurrentId = NativeBridge.Str(m, "homeId") ?? "";
                    NativeBridge.Reply(web, id, await StateAsync());
                    return;

                case "api":
                {
                    var method = NativeBridge.Str(m, "method") ?? "GET";
                    var path = NativeBridge.Str(m, "path") ?? "";
                    string? body = m.TryGetProperty("body", out var b) && b.ValueKind != JsonValueKind.Null && b.ValueKind != JsonValueKind.Undefined
                        ? b.ValueKind == JsonValueKind.String ? b.GetString() : b.GetRawText() : null;
                    var timeout = NativeBridge.Int(m, "timeout");
                    try
                    {
                        byte[]? raw = NativeBridge.Str(m, "bodyBase64") is { Length: > 0 } b64 ? Convert.FromBase64String(b64) : null;
                        var (status, text) = await HomeApi.CallAsync(method, path, body, timeout > 0 ? Math.Min(timeout / 1000, 180) : 30, raw, NativeBridge.Str(m, "contentType"));
                        NativeBridge.Reply(web, id, new { status, body = text });
                    }
                    catch (HomeNeedLoginException ex) { NativeBridge.Fail(web, id, ex.Message, needLogin: true); }
                    catch (Exception ex) when (ex.Message.Contains("Sai tài khoản") || ex.Message.Contains("không được phép"))
                    { NativeBridge.Fail(web, id, ex.Message, needLogin: true); }
                    return;
                }

                case "login":
                {
                    // Lưu tài khoản SmartHome Server cho nhà đang chọn (đăng nhập thử trước khi lưu).
                    var h = HomeApi.Current ?? throw new Exception("Chưa có nhà nào.");
                    var user = (NativeBridge.Str(m, "user") ?? "").Trim();
                    var pass = NativeBridge.Str(m, "pass") ?? "";
                    if (user.Length == 0 || pass.Length == 0) throw new Exception("Nhập tài khoản và mật khẩu của SmartHome Server.");
                    var ep = await HomeApi.ResolveAsync(h, fresh: true);
                    await SmartHomeServer.LoginAsync(ep.Host, ep.Port, ep.Https, user, pass);
                    await HomeApi.SetCredAsync(h.Id, user, pass);
                    NativeBridge.Reply(web, id, await StateAsync());
                    return;
                }

                case "nav":
                    await NavAsync(web, id, NativeBridge.Str(m, "to") ?? "");
                    return;

                default:
                    NativeBridge.Fail(web, id, "Lệnh không hỗ trợ: " + cmd);
                    return;
            }
        }
        catch (Exception ex) { NativeBridge.Fail(web, id, ex.Message); }
    }

    private static async Task<object> StateAsync()
    {
        List<CloudHome> homes;
        try { homes = await Cloud.GetHomesAsync(); } catch { homes = Cloud.CachedHomes; }
        var cur = HomeApi.Current;
        var list = new List<object>();
        foreach (var h in homes)
            list.Add(new { id = h.Id, name = h.Name, address = h.Host.Length > 0 ? $"{h.Host}:{h.Port}" : "", remote = h.RemoteAddress, hasCred = await HomeApi.GetCredAsync(h.Id) != null });
        return new
        {
            account = Cloud.Account, nickname = Cloud.Nickname, display = Cloud.DisplayName, version = MauiProgram.AppVersion,
            offline = Cloud.Offline, current = cur?.Id, homes = list, platform = DeviceInfo.Platform.ToString(),
        };
    }

    private static Task NavAsync(WebView web, string id, string to) => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        switch (to)
        {
            case "homes": App.Show(new HomesPage()); break;
            case "addHome": App.Show(new HomeEditPage(null, Cloud.CachedHomes, Main)); break;
            case "editHome":
                if (HomeApi.Current is { } h) App.Show(new HomeEditPage(h, Cloud.CachedHomes, Main));
                else App.Show(new HomeEditPage(null, Cloud.CachedHomes, Main));
                break;
            case "account": App.Show(new AccountPage()); break;
            case "update": App.Show(new UpdatePage(Main)); break;
            case "full":
                if (HomeApi.Current is not { } cur) { NativeBridge.Fail(web, id, "Chưa có nhà nào."); return; }
                try { await Cloud.OpenFullAsync(cur); }
                catch (Exception ex) { NativeBridge.Fail(web, id, ex.Message); return; }
                break;
            case "server":
                Cloud.Mode = "server"; Cloud.ResumeHome = false;
                App.Show(new ConnectPage());
                break;
            case "logout":
                Cloud.Logout(); HomeApi.Reset();
                App.Show(new CloudLoginPage());
                break;
            case "exit":
#if ANDROID
                Platform.CurrentActivity?.MoveTaskToBack(true);
#endif
                break;
        }
        NativeBridge.Reply(web, id, true);
    });
}
