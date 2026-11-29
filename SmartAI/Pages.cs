using Microsoft.Maui.Controls.Shapes;

namespace SmartAI;

/// <summary>Màn hình kết nối Server: IP Local / IP Public / DDNS + Port.</summary>
public class ConnectPage : ContentPage
{
    private static readonly Color Primary = Color.FromArgb("#2F6BFF");
    private static readonly Color Muted = Color.FromArgb("#8FA3C8");
    private static readonly Color Card = Color.FromArgb("#10234F");
    private readonly Entry _host;
    private readonly Entry _port;
    private readonly Label _hostLabel = new() { TextColor = Muted, FontSize = 13 };
    private readonly Label _error = new() { TextColor = Color.FromArgb("#FCA5A5"), FontSize = 13, IsVisible = false };
    private readonly Button _connect;
    private readonly CheckBox _https = new() { IsChecked = ServerConfig.Https, Color = Color.FromArgb("#2F6BFF") };
    private readonly List<Button> _types = new();
    private string _type = ServerConfig.Type;

    public ConnectPage()
    {
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        Shell.SetNavBarIsVisible(this, false);

        _host = Input(ServerConfig.Host, Keyboard.Url);
        _port = Input(ServerConfig.Port.ToString(), Keyboard.Numeric);
        _connect = new Button { Text = "Kết nối", BackgroundColor = Primary, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, CornerRadius = 14, HeightRequest = 52, Margin = new Thickness(0, 8, 0, 0) };
        _connect.Clicked += async (_, _) => await ConnectAsync();

        var seg = new Grid { ColumnSpacing = 6, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) } };
        var col = 0;
        foreach (var (key, label) in new[] { ("local_ip", "IP Local"), ("public_ip", "IP Public"), ("ddns", "DDNS") })
        {
            var b = new Button { Text = label, CornerRadius = 10, HeightRequest = 42, FontSize = 14, BorderWidth = 1, BorderColor = Color.FromArgb("#24FFFFFF") };
            b.Clicked += (_, _) => { _type = key; ApplyType(); };
            b.ClassId = key;
            _types.Add(b);
            seg.Add(b, col++, 0);
        }
        ApplyType();

        var logo = new Border
        {
            WidthRequest = 84, HeightRequest = 84, HorizontalOptions = LayoutOptions.Center, StrokeThickness = 2,
            Stroke = new LinearGradientBrush(new GradientStopCollection { new(Color.FromArgb("#22D3EE"), 0), new(Primary, 1) }),
            StrokeShape = new RoundRectangle { CornerRadius = 24 }, BackgroundColor = Color.FromArgb("#1F2F6BFF"),
            Content = new Label { Text = "⌂", FontSize = 52, TextColor = Color.FromArgb("#38BDF8"), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center },
        };

        var form = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                new Label { Text = "Kết nối Server", TextColor = Muted, FontSize = 13 }, seg,
                _hostLabel, _host,
                new Label { Text = "Port", TextColor = Muted, FontSize = 13 }, _port,
                new HorizontalStackLayout { Spacing = 4, Children = { _https, new Label { Text = "HTTPS (bảo mật — cổng 8443 hoặc qua nginx)", TextColor = Muted, FontSize = 13, VerticalOptions = LayoutOptions.Center } } },
                _error, _connect,
                new Label { Text = "Server SmartHome AI mặc định dùng cổng 5090. Dùng IP Public / DDNS khi ở ngoài nhà (cần mở port trên modem hoặc dùng VPN).", TextColor = Muted, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) },
            },
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 60, 24, 30), Spacing = 14,
                Children =
                {
                    logo,
                    new Label { Text = "SmartAI", FontSize = 32, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, HorizontalOptions = LayoutOptions.Center },
                    new Label { Text = "Cuộc sống thông minh trong tầm tay", FontSize = 15, TextColor = Muted, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, 16) },
                    new Border { BackgroundColor = Card, StrokeThickness = 1, Stroke = Color.FromArgb("#24FFFFFF"), StrokeShape = new RoundRectangle { CornerRadius = 20 }, Padding = 20, Content = form },
                    CloudLink(),
                },
            },
        };
    }

    /// <summary>Chuyển sang chế độ "Tài khoản SmartAI" (đăng ký / đăng nhập bằng số điện thoại / email, không cần nhớ IP).</summary>
    private static View CloudLink()
    {
        var b = Ui.Link("Đăng nhập bằng tài khoản SmartAI");
        b.Clicked += (_, _) =>
        {
            Cloud.Mode = "cloud";
            App.Show(Cloud.LoggedIn ? new HomesPage() : new CloudLoginPage());
        };
        return new VerticalStackLayout
        {
            Spacing = 0, Margin = new Thickness(0, 4, 0, 0),
            Children = { b, new Label { Text = "Chưa có tài khoản? Đăng ký bằng số điện thoại hoặc email ngay trong app.", TextColor = Muted, FontSize = 12, HorizontalTextAlignment = TextAlignment.Center } },
        };
    }

    /// <summary>Kiểm tra địa chỉ là SmartHome AI Server (GET /api/public/ping). Lỗi → ném ngoại lệ có thông báo.</summary>
    public static async Task PingAsync(string host, int port, bool https)
    {
        var url = $"{(https ? "https" : "http")}://{host}:{port}/api/public/ping";
        // HTTPS tự ký (cổng 8443 của SmartAI Server): chỉ chấp nhận cho đúng máy chủ người dùng vừa nhập.
        var tls = new HttpClientHandler();
        if (https) tls.ServerCertificateCustomValidationCallback = (req, _, _, errors) =>
            errors == System.Net.Security.SslPolicyErrors.None || string.Equals(req.RequestUri?.Host, host, StringComparison.OrdinalIgnoreCase);
        using var http = new HttpClient(tls) { Timeout = TimeSpan.FromSeconds(8) };
        var resp = await http.GetAsync(url);
        if (!resp.IsSuccessStatusCode) throw new Exception($"Server trả lỗi {(int)resp.StatusCode}.");
        // Đúng là SmartHome AI Server (không phải chương trình khác dùng chung cổng).
        if (!(await resp.Content.ReadAsStringAsync()).Contains("SmartHome")) throw new Exception("Địa chỉ này không phải SmartHome AI Server.");
    }

    private static Entry Input(string text, Keyboard kb) => new()
    {
        Text = text, Keyboard = kb, TextColor = Colors.White, PlaceholderColor = Color.FromArgb("#5F7299"), BackgroundColor = Color.FromArgb("#0B1A40"),
        HeightRequest = 48, FontSize = 16, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false,
    };

    private void ApplyType()
    {
        foreach (var b in _types)
        {
            var on = b.ClassId == _type;
            b.BackgroundColor = on ? Primary : Color.FromArgb("#0B1A40");
            b.TextColor = on ? Colors.White : Muted;
        }
        (_hostLabel.Text, _host.Placeholder) = _type switch
        {
            "public_ip" => ("IP Public", "113.161.x.x"),
            "ddns" => ("Tên miền DDNS", "nhacuatoi.ddns.net"),
            _ => ("Địa chỉ IP Server trong mạng LAN", "192.168.1.10"),
        };
    }

    private async Task ConnectAsync()
    {
        _error.IsVisible = false;
        var host = ServerConfig.CleanHost(_host.Text ?? "");
        if (string.IsNullOrEmpty(host)) { ShowError("Nhập địa chỉ Server."); return; }
        if (!int.TryParse(_port.Text, out var port) || port is < 1 or > 65535) { ShowError("Port không hợp lệ (mặc định 5090)."); return; }
        _connect.IsEnabled = false; _connect.Text = "Đang kết nối...";
        try
        {
            var https = ServerConfig.UseHttps(port, _https.IsChecked);
            await PingAsync(host, port, https);
            ServerConfig.Type = _type; ServerConfig.Host = host; ServerConfig.Port = port; ServerConfig.Https = https;
            Cloud.Mode = "server";
            App.Show(new WebPage());
        }
        catch (Exception ex)
        {
            ShowError($"Không kết nối được Server {host}:{port}. Kiểm tra điện thoại cùng mạng Wi-Fi (IP Local) hoặc đã mở port (IP Public/DDNS), Server đang chạy và tường lửa đã mở cổng.\n({ex.Message})");
        }
        finally { _connect.IsEnabled = true; _connect.Text = "Kết nối"; }
    }

    private void ShowError(string msg) { _error.Text = msg; _error.IsVisible = true; }
}

/// <summary>Giao diện SmartHome AI (web của Server) trong app — đăng nhập, điều khiển, camera, AI.</summary>
public class WebPage : ContentPage
{
    private readonly WebView _web = new() { BackgroundColor = App.Bg };
    private readonly Grid _error;
    private readonly Label _errorText = new() { TextColor = Colors.White, FontSize = 15, HorizontalTextAlignment = TextAlignment.Center };

    public WebPage()
    {
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetUseSafeArea(this, true);

        _web.Source = new UrlWebViewSource { Url = ServerConfig.Url };
        // Nút "← SmartHome": hiện khi đang mở trang ngoài trong app (vd. Zing MP3), bấm để quay về tab Thư giãn.
        var homeBtn = new Button
        {
            Text = "← SmartHome", FontSize = 14, FontAttributes = FontAttributes.Bold, HeightRequest = 40, CornerRadius = 20, Padding = new Thickness(16, 0),
            BackgroundColor = Color.FromArgb("#E62F6BFF"), TextColor = Colors.White, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(12, 0, 0, 18), IsVisible = false,
        };
        homeBtn.Clicked += (_, _) => _web.Source = new UrlWebViewSource { Url = ServerConfig.Url + "#/relax" };
        _homeBtn = homeBtn;

        _web.Navigated += (_, e) =>
        {
            var external = Uri.TryCreate(e.Url, UriKind.Absolute, out var u) && !string.Equals(u.Host, ServerConfig.Host, StringComparison.OrdinalIgnoreCase);
            _homeBtn.IsVisible = external;
            // Trang ngoài lỗi tải không hiện màn hình lỗi của Server.
            _error.IsVisible = !external && e.Result != WebNavigationResult.Success;
            if (_error.IsVisible) _errorText.Text = $"Không tải được giao diện từ Server {ServerConfig.Host}:{ServerConfig.Port}.";
        };

        var retry = new Button { Text = "Thử lại", BackgroundColor = Color.FromArgb("#2F6BFF"), TextColor = Colors.White, CornerRadius = 12 };
        retry.Clicked += (_, _) => { _error.IsVisible = false; _web.Reload(); };
        var change = new Button { Text = Cloud.IsCloudMode ? "Nhà của tôi" : "Đổi Server", BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White, CornerRadius = 12 };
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

        // Nút nhỏ đổi Server (góc dưới trái, trên thanh điều hướng của web)
        var serverBtn = new Button
        {
            Text = "⇄", FontSize = 16, WidthRequest = 38, HeightRequest = 38, CornerRadius = 19, Padding = 0, Opacity = 0.55,
            BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(8, 8, 0, 0),
        };
        serverBtn.Clicked += async (_, _) =>
        {
            if (Cloud.IsCloudMode)
            {
                if (await DisplayAlertAsync("Nhà của tôi", $"Đang xem {ServerConfig.Host}:{ServerConfig.Port}. Về danh sách nhà trong tài khoản {Cloud.Account}?", "Nhà của tôi", "Hủy"))
                    Cloud.BackToStart();
            }
            else if (await DisplayAlertAsync("Server", $"Đang kết nối {ServerConfig.Host}:{ServerConfig.Port}. Đổi Server khác?", "Đổi Server", "Hủy"))
                Cloud.BackToStart();
        };

        Content = new Grid { Children = { _web, serverBtn, homeBtn, _error } };
    }

    private Button _homeBtn = null!;

    protected override bool OnBackButtonPressed()
    {
        if (_web.CanGoBack) { _web.GoBack(); return true; }
        return base.OnBackButtonPressed();
    }
}
