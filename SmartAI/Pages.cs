using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace SmartAI;

/// <summary>
/// Gọi SmartHome AI Server trực tiếp từ app: dò http / https trên cổng người dùng nhập (GET /api/public/ping) và đăng nhập
/// (POST /api/auth/login). HTTPS tự ký (cổng 8443 của SmartAI Server): chỉ chấp nhận cho đúng máy chủ người dùng vừa nhập.
/// </summary>
public static class SmartHomeServer
{
    static HttpClient Client(string host, bool https, int seconds)
    {
        var tls = new HttpClientHandler();
        if (https) tls.ServerCertificateCustomValidationCallback = (req, _, _, errors) =>
            errors == System.Net.Security.SslPolicyErrors.None || string.Equals(req.RequestUri?.Host, host, StringComparison.OrdinalIgnoreCase);
        return new HttpClient(tls) { Timeout = TimeSpan.FromSeconds(seconds) };
    }

    static string Base(string host, int port, bool https) => $"{(https ? "https" : "http")}://{host}:{port}";

    /// <summary>1 = SmartHome AI Server, 0 = có trả lời nhưng không phải SmartHome, -1 = không kết nối được.</summary>
    static async Task<int> ProbeAsync(string host, int port, bool https, int seconds = 6)
    {
        try
        {
            using var http = Client(host, https, seconds);
            using var resp = await http.GetAsync(Base(host, port, https) + "/api/public/ping");
            var text = await resp.Content.ReadAsStringAsync();
            return resp.IsSuccessStatusCode && text.Contains("SmartHome") ? 1 : 0;
        }
        catch { return -1; }
    }

    static string Unreachable(string host, int port) =>
        $"Không kết nối được máy chủ {host}:{port}. Kiểm tra IP, cổng, kết nối mạng (Wi-Fi / 4G) và máy chủ SmartHome AI đang chạy.";
    static string NotSmartHome(string host, int port) =>
        $"{host}:{port} không phải SmartHome AI Server. Kiểm tra lại IP và cổng (mặc định 5090).";

    /// <summary>Tự dò kiểu kết nối: thử http rồi https (cổng 443 / 8443 / 5443: https trước). Trả về true nếu là https.</summary>
    public static async Task<bool> DetectHttpsAsync(string host, int port, string scheme = "")
    {
        bool[] order = scheme == "https" ? [true] : scheme == "http" ? [false]
            : ServerConfig.LikelyHttps(port) ? [true, false] : [false, true];
        bool answered = false;
        foreach (var https in order)
        {
            var r = await ProbeAsync(host, port, https);
            if (r == 1) return https;
            if (r == 0) answered = true;
        }
        throw new Exception(answered ? NotSmartHome(host, port) : Unreachable(host, port));
    }

    /// <summary>Kiểm tra địa chỉ là SmartHome AI Server với kiểu kết nối đã biết. Lỗi → ngoại lệ có thông báo.</summary>
    public static async Task PingAsync(string host, int port, bool https)
    {
        var r = await ProbeAsync(host, port, https, 8);
        if (r == 1) return;
        throw new Exception(r == 0 ? NotSmartHome(host, port) : Unreachable(host, port));
    }

    /// <summary>Đăng nhập tài khoản của SmartHome Server → (access_token, user dạng JSON).</summary>
    public static async Task<(string token, string userJson)> LoginAsync(string host, int port, bool https, string user, string pass)
    {
        HttpResponseMessage resp;
        using var http = Client(host, https, 20);
        try
        {
            // client = "web": giao diện mở trong app là giao diện web của Server (quyền "Cho phép đăng nhập Web").
            resp = await http.PostAsJsonAsync(Base(host, port, https) + "/api/auth/login", new { username = user, password = pass, client = "web" });
        }
        catch (TaskCanceledException) { throw new Exception($"Máy chủ {host}:{port} phản hồi quá lâu — vui lòng thử lại."); }
        catch (HttpRequestException) { throw new Exception(Unreachable(host, port)); }
        using (resp)
        {
            var text = await resp.Content.ReadAsStringAsync();
            JsonElement el = default;
            try { el = JsonDocument.Parse(text).RootElement.Clone(); } catch { }
            string? title = el.ValueKind == JsonValueKind.Object && el.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            switch ((int)resp.StatusCode)
            {
                case 200:
                    if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("access_token", out var tok) && tok.ValueKind == JsonValueKind.String)
                    {
                        var u = el.TryGetProperty("user", out var uu) ? uu.GetRawText() : "null";
                        return (tok.GetString()!, u);
                    }
                    throw new Exception(NotSmartHome(host, port));
                case 401: throw new Exception("Sai tài khoản hoặc mật khẩu.");
                case 403: throw new Exception(title ?? "Tài khoản không được phép đăng nhập.");
                case 404: throw new Exception(NotSmartHome(host, port));
                default: throw new Exception(title ?? $"Máy chủ trả lỗi {(int)resp.StatusCode} — vui lòng thử lại.");
            }
        }
    }
}

/// <summary>Phiên đăng nhập vừa lấy ở màn hình đăng nhập — WebPage nạp vào localStorage của web trước khi web khởi động.</summary>
public static class ServerSession
{
    public static (string Token, string UserJson)? Pending { get; set; }
}

/// <summary>Màn hình đăng nhập máy chủ (kiểu VMS Plus): Tài khoản, Mật khẩu, IP máy chủ, Port, Ghi nhớ → Đăng nhập.</summary>
public class ConnectPage : ContentPage
{
    private readonly Entry _user;
    private readonly Entry _pass = Ui.Input(password: true);
    private readonly Entry _host;
    private readonly Entry _port;
    private readonly Switch _remember = new() { IsToggled = ServerConfig.Remember, OnColor = Ui.Primary, ThumbColor = Colors.White, VerticalOptions = LayoutOptions.Center };
    private readonly Label _error = Ui.Error();
    private readonly Label _info = Ui.Info();
    private readonly Button _login = Ui.Main("Đăng nhập");
    private bool _autoLogin, _loaded;

    public ConnectPage(bool autoLogin = false, string? info = null)
    {
        Ui.Setup(this);
        _autoLogin = autoLogin;
        _user = Ui.Input(text: ServerConfig.Remember ? ServerConfig.User : "");
        _user.Keyboard = Keyboard.Plain;
        _host = Ui.Input(text: ServerConfig.Host, kb: Keyboard.Url);
        _port = Ui.Input(text: ServerConfig.Port.ToString(), kb: Keyboard.Numeric);
        _port.MaxLength = 5;
        if (!string.IsNullOrEmpty(info)) { _info.Text = info; _info.IsVisible = true; }

        _login.Clicked += async (_, _) => await LoginAsync();
        _pass.Completed += async (_, _) => await LoginAsync();
        _port.Completed += async (_, _) => await LoginAsync();
        // "IP:cổng" gõ chung một ô → tách cổng sang ô Port.
        _host.Unfocused += (_, _) =>
        {
            var p = ServerConfig.Parse(_host.Text ?? "");
            if (p.port > 0) { _port.Text = p.port.ToString(); _host.Text = (p.scheme.Length > 0 ? p.scheme + "://" : "") + p.host; }
        };

        var srv = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(new GridLength(2, GridUnitType.Star)), new(GridLength.Star) } };
        srv.Add(Ui.Field("IP máy chủ", _host), 0, 0);
        srv.Add(Ui.Field("Port", _port), 1, 0);

        var rememberLabel = new Label { Text = "Ghi nhớ", TextColor = Ui.Text, FontSize = 15, VerticalOptions = LayoutOptions.Center };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => _remember.IsToggled = !_remember.IsToggled;
        rememberLabel.GestureRecognizers.Add(tap);
        var rememberRow = new HorizontalStackLayout { Spacing = 6, Children = { _remember, rememberLabel } };

        var form = Ui.Stack(14,
            new Label { Text = "Đăng nhập", FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = Colors.White },
            Ui.Field("Tài khoản", _user),
            Ui.Field("Mật khẩu", _pass, Ui.Eye(_pass)),
            srv,
            rememberRow,
            _info, _error,
            _login);

        var cloud = Ui.LinkButton("Đăng nhập bằng số điện thoại / email", 15);
        cloud.FontAttributes = FontAttributes.Bold;
        cloud.HorizontalOptions = LayoutOptions.Center;
        cloud.Clicked += (_, _) =>
        {
            Cloud.Mode = "cloud";
            App.Show(Cloud.LoggedIn ? new HomesPage() : new CloudLoginPage());
        };

        Content = Ui.Screen(new Thickness(22, 44, 22, 20),
            Ui.Brand("Cuộc sống thông minh trong tầm tay"),
            new BoxView { HeightRequest = 6, Color = Colors.Transparent },
            Ui.CardOf(form),
            cloud,
            Ui.Footer(() => new ConnectPage()));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded) return;
        _loaded = true;
        if (ServerConfig.Remember && string.IsNullOrEmpty(_pass.Text))
            _pass.Text = await ServerConfig.GetPasswordAsync() ?? "";
        if (_autoLogin && !string.IsNullOrEmpty(_user.Text) && !string.IsNullOrEmpty(_pass.Text) && ServerConfig.IsConfigured)
        {
            _autoLogin = false;
            await LoginAsync();
        }
    }

    private void ShowError(string msg) { _info.IsVisible = false; _error.Text = msg; _error.IsVisible = true; }

    private async Task LoginAsync()
    {
        if (!_login.IsEnabled) return;
        _error.IsVisible = false;
        var user = (_user.Text ?? "").Trim();
        var pass = _pass.Text ?? "";
        var p = ServerConfig.Parse(_host.Text ?? "");
        if (p.port > 0) _port.Text = p.port.ToString();
        if (user.Length == 0) { ShowError("Vui lòng nhập tài khoản."); return; }
        if (pass.Length == 0) { ShowError("Vui lòng nhập mật khẩu."); return; }
        if (p.host.Length == 0 || !System.Text.RegularExpressions.Regex.IsMatch(p.host, @"^[A-Za-z0-9.\-]+$"))
        { ShowError("IP máy chủ không hợp lệ — nhập IP hoặc tên miền, vd. 192.168.1.10 hoặc nha.ddns.net."); return; }
        if (!int.TryParse(_port.Text, out var port) || port is < 1 or > 65535) { ShowError("Port không hợp lệ (1–65535, mặc định 5090)."); return; }

        _login.IsEnabled = false; _login.Text = "Đang kết nối...";
        try
        {
            var https = await SmartHomeServer.DetectHttpsAsync(p.host, port, p.scheme);
            _login.Text = "Đang đăng nhập...";
            var (token, userJson) = await SmartHomeServer.LoginAsync(p.host, port, https, user, pass);
            ServerConfig.Host = p.host; ServerConfig.Port = port; ServerConfig.Https = https; ServerConfig.Type = "local_ip";
            await ServerConfig.SaveCredentialsAsync(_remember.IsToggled, user, pass);
            ServerSession.Pending = (token, userJson);
            Cloud.Mode = "server";
            App.Show(new WebPage());
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { _login.IsEnabled = true; _login.Text = "Đăng nhập"; }
    }
}

/// <summary>
/// Giao diện SmartHome AI (web của Server) trong app — điều khiển, camera, AI.
/// Đăng nhập từ màn hình của app: phiên (sh_token, sh_user) được ghi vào localStorage của web TRƯỚC khi web khởi động:
/// mở trước một trang nhỏ cùng origin (/api/public/ping) → chạy JS ghi localStorage → chuyển sang giao diện chính (#/dashboard).
/// </summary>
public class WebPage : ContentPage
{
    private readonly WebView _web = new() { BackgroundColor = App.Bg };
    private readonly Grid _error;
    private readonly Grid _loading;
    private readonly Label _errorText = new() { TextColor = Colors.White, FontSize = 15, HorizontalTextAlignment = TextAlignment.Center };
    private readonly Button _homeBtn;
    private (string Token, string UserJson)? _bootstrap;
    private static bool _leaving;

    public WebPage()
    {
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetUseSafeArea(this, true);
        _leaving = false;

        _bootstrap = ServerSession.Pending;
        ServerSession.Pending = null;
        _web.Source = new UrlWebViewSource { Url = _bootstrap != null ? ServerConfig.Url + "api/public/ping" : ServerConfig.Url };

        // Nút "← SmartHome": hiện khi đang mở trang ngoài trong app (vd. Zing MP3), bấm để quay về tab Thư giãn.
        _homeBtn = new Button
        {
            Text = "← SmartHome", FontSize = 14, FontAttributes = FontAttributes.Bold, HeightRequest = 40, CornerRadius = 20, Padding = new Thickness(16, 0),
            BackgroundColor = Color.FromArgb("#E62F6BFF"), TextColor = Colors.White, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(12, 0, 0, 18), IsVisible = false,
        };
        _homeBtn.Clicked += (_, _) => _web.Source = new UrlWebViewSource { Url = ServerConfig.Url + "#/relax" };

        _web.Navigating += (_, e) =>
        {
            // Web chuyển về trang đăng nhập (đăng xuất / hết phiên) → màn hình đăng nhập của app.
            if (e.Url != null && e.Url.StartsWith("smartai://", StringComparison.OrdinalIgnoreCase)) { e.Cancel = true; RequestNativeLogin(); }
        };
        _web.Navigated += async (_, e) => await OnNavigated(e);

        var retry = new Button { Text = "Thử lại", BackgroundColor = Ui.Primary, TextColor = Colors.White, CornerRadius = 12 };
        retry.Clicked += (_, _) => { _error!.IsVisible = false; _web.Reload(); };
        var change = new Button { Text = Cloud.IsCloudMode ? "Nhà của tôi" : "Về màn hình đăng nhập", BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White, CornerRadius = 12 };
        change.Clicked += (_, _) => Cloud.BackToStart();
        _error = new Grid
        {
            IsVisible = false, BackgroundColor = App.Bg, Padding = 30,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 14, VerticalOptions = LayoutOptions.Center,
                    Children = { new Label { Text = "⚠", FontSize = 44, TextColor = Color.FromArgb("#F59E0B"), HorizontalOptions = LayoutOptions.Center }, _errorText, retry, change },
                },
            },
        };

        _loading = new Grid
        {
            IsVisible = _bootstrap != null, Background = Ui.PageBrush,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 16, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center,
                    Children =
                    {
                        Ui.Logo(84),
                        new ActivityIndicator { IsRunning = true, Color = Ui.Cyan, HeightRequest = 32 },
                        new Label { Text = "Đang mở SmartHome AI...", TextColor = Ui.Muted, FontSize = 15, HorizontalOptions = LayoutOptions.Center },
                    },
                },
            },
        };
        if (_bootstrap != null)
            Dispatcher.StartTimer(TimeSpan.FromSeconds(12), () => { _loading.IsVisible = false; return false; });

        // Nút nhỏ (góc trên trái): đổi máy chủ / đăng xuất / cập nhật phiên bản.
        var menuBtn = new Button
        {
            Text = "⇄", FontSize = 16, WidthRequest = 38, HeightRequest = 38, CornerRadius = 19, Padding = 0, Opacity = 0.55,
            BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(8, 8, 0, 0),
        };
        menuBtn.Clicked += async (_, _) => await MenuAsync();

        Content = new Grid { Children = { _web, menuBtn, _homeBtn, _error, _loading } };
    }

    private async Task MenuAsync()
    {
        const string upd = "Cập nhật phiên bản";
        if (Cloud.IsCloudMode)
        {
            const string homes = "Nhà của tôi";
            var a = await DisplayActionSheetAsync($"{ServerConfig.Host}:{ServerConfig.Port} · {Cloud.Account}", "Hủy", null, homes, upd);
            if (a == homes) Cloud.BackToStart();
            else if (a == upd) App.Show(new UpdatePage(() => this));
        }
        else
        {
            const string logout = "Đăng xuất / Đổi máy chủ";
            var a = await DisplayActionSheetAsync($"Máy chủ {ServerConfig.Host}:{ServerConfig.Port}", "Hủy", null, logout, upd);
            if (a == logout)
            {
                _leaving = true;
                try { await _web.EvaluateJavaScriptAsync("try{localStorage.removeItem('sh_token');localStorage.removeItem('sh_user')}catch(e){}"); } catch { }
                ServerConfig.AutoLogin = false;
                App.Show(new ConnectPage());
            }
            else if (a == upd) App.Show(new UpdatePage(() => this));
        }
    }

    /// <summary>JS chạy được qua EvaluateJavaScriptAsync trên cả Android / iOS (mã hoá base64 — không lo ký tự đặc biệt).</summary>
    private static string Wrap(string js) =>
        "eval(decodeURIComponent(escape(atob('" + Convert.ToBase64String(Encoding.UTF8.GetBytes(js)) + "'))))";

    private async Task OnNavigated(WebNavigatedEventArgs e)
    {
        var onServer = Uri.TryCreate(e.Url, UriKind.Absolute, out var u) && string.Equals(u.Host, ServerConfig.Host, StringComparison.OrdinalIgnoreCase);
        var external = u != null && (u.Scheme == "http" || u.Scheme == "https") && !onServer;
        _homeBtn.IsVisible = external;

        // Bước 1: trang nhỏ cùng origin đã mở → ghi phiên vào localStorage rồi mở giao diện chính.
        if (_bootstrap is { } b && onServer && u!.AbsolutePath.Contains("/api/public/ping"))
        {
            _bootstrap = null;
            if (e.Result != WebNavigationResult.Success) { _loading.IsVisible = false; ShowLoadError(); return; }
            var server = JsonSerializer.Serialize(new { type = "local_ip", host = ServerConfig.Host, port = ServerConfig.Port, https = ServerConfig.Https });
            var js = "(function(){try{" +
                     $"localStorage.setItem('sh_token',{JsonSerializer.Serialize(b.Token)});" +
                     $"localStorage.setItem('sh_user',{JsonSerializer.Serialize(b.UserJson)});" +
                     $"localStorage.setItem('sh_server',{JsonSerializer.Serialize(server)});" +
                     "}catch(e){}" +
                     $"location.replace({JsonSerializer.Serialize(ServerConfig.Url + "#/dashboard")});" +
                     "})()";
            try { await _web.EvaluateJavaScriptAsync(Wrap(js)); }
            catch { _web.Source = new UrlWebViewSource { Url = ServerConfig.Url }; }
            return;
        }

        _loading.IsVisible = false;
        // Trang ngoài lỗi tải không hiện màn hình lỗi của Server.
        _error.IsVisible = !external && e.Result != WebNavigationResult.Success;
        if (_error.IsVisible) { ShowLoadError(); return; }

        // Chế độ máy chủ: web về #/login (đăng xuất / hết phiên) → màn hình đăng nhập của app.
        if (onServer && !Cloud.IsCloudMode && e.Result == WebNavigationResult.Success)
        {
            const string hook = "(function(){if(window.__smartaiHook)return;window.__smartaiHook=1;" +
                                "function c(){if((location.hash||'').indexOf('#/login')===0)location.href='smartai://login';}" +
                                "window.addEventListener('hashchange',c);c();})()";
            try { await _web.EvaluateJavaScriptAsync(Wrap(hook)); } catch { }
        }
    }

    private void ShowLoadError()
    {
        _error.IsVisible = true;
        _errorText.Text = $"Không tải được giao diện từ máy chủ {ServerConfig.Host}:{ServerConfig.Port}.";
    }

    /// <summary>Web yêu cầu đăng nhập lại → màn hình đăng nhập của app (không tự đăng nhập lại).</summary>
    public static void RequestNativeLogin()
    {
        if (Cloud.IsCloudMode || _leaving) return;
        _leaving = true;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            ServerConfig.AutoLogin = false;
            App.Show(new ConnectPage());
        });
    }

    protected override bool OnBackButtonPressed()
    {
        if (_web.CanGoBack) { _web.GoBack(); return true; }
        return base.OnBackButtonPressed();
    }
}
