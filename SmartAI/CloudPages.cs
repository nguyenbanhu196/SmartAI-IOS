using System.Text.Json;
using Microsoft.Maui.Controls.Shapes;

namespace SmartAI;

/// <summary>Màu + thành phần giao diện dùng chung cho các màn hình tài khoản SmartAI (cùng kiểu với ConnectPage).</summary>
public static class Ui
{
    public static readonly Color Primary = Color.FromArgb("#2F6BFF");
    public static readonly Color Muted = Color.FromArgb("#8FA3C8");
    public static readonly Color Card = Color.FromArgb("#10234F");
    public static readonly Color Field = Color.FromArgb("#0B1A40");
    public static readonly Color Danger = Color.FromArgb("#EF4444");
    public static readonly Color ErrorText = Color.FromArgb("#FCA5A5");
    public static readonly Color OkText = Color.FromArgb("#86EFAC");

    public static Entry Input(string placeholder, Keyboard? kb = null, bool password = false, string? text = null) => new()
    {
        Text = text, Placeholder = placeholder, Keyboard = kb ?? Keyboard.Default, IsPassword = password, TextColor = Colors.White,
        PlaceholderColor = Color.FromArgb("#5F7299"), BackgroundColor = Field, HeightRequest = 48, FontSize = 16,
        IsSpellCheckEnabled = false, IsTextPredictionEnabled = false,
    };

    public static Label Caption(string text) => new() { Text = text, TextColor = Muted, FontSize = 13 };
    public static Label Note(string text = "") => new() { Text = text, TextColor = Muted, FontSize = 12, IsVisible = text.Length > 0 };
    public static Label Error() => new() { TextColor = ErrorText, FontSize = 13, IsVisible = false };

    public static Button Main(string text, Color? bg = null) => new()
    {
        Text = text, BackgroundColor = bg ?? Primary, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, CornerRadius = 14, HeightRequest = 50,
    };
    public static Button Second(string text) => new()
    {
        Text = text, BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White, CornerRadius = 12, HeightRequest = 46, FontSize = 15,
    };
    public static Button Link(string text) => new()
    {
        Text = text, BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#60A5FA"), FontSize = 14, Padding = new Thickness(6, 0), HeightRequest = 40,
    };

    public static Border CardOf(View content) => new()
    {
        BackgroundColor = Card, StrokeThickness = 1, Stroke = Color.FromArgb("#24FFFFFF"), StrokeShape = new RoundRectangle { CornerRadius = 20 }, Padding = 20, Content = content,
    };

    public static View Logo() => new Border
    {
        WidthRequest = 72, HeightRequest = 72, HorizontalOptions = LayoutOptions.Center, StrokeThickness = 2,
        Stroke = new LinearGradientBrush(new GradientStopCollection { new(Color.FromArgb("#22D3EE"), 0), new(Primary, 1) }),
        StrokeShape = new RoundRectangle { CornerRadius = 20 }, BackgroundColor = Color.FromArgb("#1F2F6BFF"),
        Content = new Label { Text = "⌂", FontSize = 44, TextColor = Color.FromArgb("#38BDF8"), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center },
    };

    public static Label Title(string text, double size = 26) => new() { Text = text, FontSize = size, FontAttributes = FontAttributes.Bold, TextColor = Colors.White };

    /// <summary>Thanh trên cùng: nút ← + tiêu đề (+ nút phải tuỳ chọn).</summary>
    public static Grid TopBar(string title, Action? back, View? right = null)
    {
        var g = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        if (back != null)
        {
            var b = new Button { Text = "←", FontSize = 22, WidthRequest = 44, HeightRequest = 44, CornerRadius = 22, Padding = 0, BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White };
            b.Clicked += (_, _) => back();
            g.Add(b, 0, 0);
        }
        g.Add(new Label { Text = title, FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, VerticalOptions = LayoutOptions.Center }, 1, 0);
        if (right != null) g.Add(right, 2, 0);
        return g;
    }

    public static ScrollView Screen(params View[] children)
    {
        var v = new VerticalStackLayout { Padding = new Thickness(20, 40, 20, 30), Spacing = 14 };
        foreach (var c in children) v.Children.Add(c);
        return new ScrollView { Content = v };
    }

    public static VerticalStackLayout Stack(double spacing, params View[] children)
    {
        var v = new VerticalStackLayout { Spacing = spacing };
        foreach (var c in children) v.Children.Add(c);
        return v;
    }

    /// <summary>Nút chọn kiểu (vd. Số điện thoại | Email, IP Local | IP Public | DDNS).</summary>
    public static Grid Segments((string key, string label)[] items, Func<string> current, Action<string> pick, List<Button> buttons)
    {
        var seg = new Grid { ColumnSpacing = 6 };
        for (int i = 0; i < items.Length; i++)
        {
            seg.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var (key, label) = items[i];
            var b = new Button { Text = label, CornerRadius = 10, HeightRequest = 42, FontSize = 14, BorderWidth = 1, BorderColor = Color.FromArgb("#24FFFFFF"), ClassId = key };
            b.Clicked += (_, _) => { pick(key); Paint(buttons, current()); };
            buttons.Add(b);
            seg.Add(b, i, 0);
        }
        Paint(buttons, current());
        return seg;
    }

    public static void Paint(List<Button> buttons, string current)
    {
        foreach (var b in buttons)
        {
            var on = b.ClassId == current;
            b.BackgroundColor = on ? Primary : Field;
            b.TextColor = on ? Colors.White : Muted;
        }
    }

    /// <summary>Chạy thao tác với nút bận (chống bấm 2 lần) + hiện lỗi.</summary>
    public static async Task Busy(Button b, string busyText, Label error, Func<Task> work)
    {
        if (!b.IsEnabled) return;
        string old = b.Text;
        b.IsEnabled = false; b.Text = busyText; error.IsVisible = false;
        try { await work(); }
        catch (CloudException ex) { error.Text = ex.Message; error.IsVisible = true; }
        catch (Exception ex) { error.Text = ex.Message; error.IsVisible = true; }
        finally { b.IsEnabled = true; b.Text = old; }
    }

    /// <summary>
    /// "Địa chỉ SmartAI Cloud" — địa chỉ máy chủ tài khoản (do quản trị cung cấp). Mặc định là địa chỉ mẫu, chưa sửa thì tự mở ô nhập.
    /// </summary>
    public static View CloudUrlEditor(Action? changed = null)
    {
        var head = new Label { TextColor = Muted, FontSize = 13, HorizontalTextAlignment = TextAlignment.Center };
        var entry = Input("https://cloud.tenmien-cua-ban.vn", Keyboard.Url, text: Cloud.Url);
        var save = Second("Lưu địa chỉ");
        var err = Error();
        var hint = Note("Địa chỉ máy chủ SmartAI Cloud do người cài đặt / quản trị cung cấp (vd. https://cloud.congty.vn hoặc http://192.168.1.5:8095 khi thử trong mạng nhà).");
        var box = Stack(8, Caption("Địa chỉ SmartAI Cloud"), entry, err, save, hint);
        box.IsVisible = !Cloud.UrlConfigured;
        void Refresh() => head.Text = Cloud.UrlConfigured ? $"⚙ SmartAI Cloud: {Cloud.Url}" : "⚙ Chưa nhập địa chỉ SmartAI Cloud — bấm để nhập";
        Refresh();
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => box.IsVisible = !box.IsVisible;
        head.GestureRecognizers.Add(tap);
        save.Clicked += (_, _) =>
        {
            var u = Cloud.CleanUrl(entry.Text ?? "");
            if (u == null) { err.Text = "Địa chỉ không hợp lệ (vd. https://cloud.congty.vn)."; err.IsVisible = true; return; }
            err.IsVisible = false;
            if (!string.Equals(u, Cloud.Url, StringComparison.OrdinalIgnoreCase)) { Cloud.Logout(); Cloud.Url = u; }
            entry.Text = u;
            Refresh();
            box.IsVisible = false;
            changed?.Invoke();
        };
        return Stack(8, head, box);
    }
}

/// <summary>Đăng nhập tài khoản SmartAI: chỉ Tài khoản (số điện thoại / email) + Mật khẩu + Đăng nhập.</summary>
public class CloudLoginPage : ContentPage
{
    private readonly Entry _account;
    private readonly Entry _pass = Ui.Input("Mật khẩu", password: true);
    private readonly Label _error = Ui.Error();
    private readonly Button _login = Ui.Main("Đăng nhập");

    public CloudLoginPage(string? account = null, string? info = null)
    {
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        _account = Ui.Input("Số điện thoại hoặc email", Keyboard.Email, text: account ?? Cloud.Account);
        _login.Clicked += async (_, _) => await Ui.Busy(_login, "Đang đăng nhập...", _error, LoginAsync);
        _pass.Completed += async (_, _) => await Ui.Busy(_login, "Đang đăng nhập...", _error, LoginAsync);

        var show = new CheckBox { Color = Ui.Primary };
        show.CheckedChanged += (_, e) => _pass.IsPassword = !e.Value;

        var register = Ui.Link("Đăng ký tài khoản");
        register.Clicked += (_, _) => App.Show(new VerifyPage("register"));
        var forgot = Ui.Link("Quên mật khẩu?");
        forgot.Clicked += (_, _) => App.Show(new VerifyPage("reset"));
        var server = Ui.Link("Đăng nhập bằng IP Máy chủ");
        server.Clicked += (_, _) => { Cloud.Mode = "server"; App.Show(new ConnectPage()); };

        var infoLabel = new Label { Text = info ?? "", TextColor = Ui.OkText, FontSize = 13, IsVisible = !string.IsNullOrEmpty(info) };
        var form = Ui.Stack(10,
            infoLabel,
            Ui.Caption("Tài khoản"), _account,
            Ui.Caption("Mật khẩu"), _pass,
            new HorizontalStackLayout { Spacing = 4, Children = { show, new Label { Text = "Hiện mật khẩu", TextColor = Ui.Muted, FontSize = 13, VerticalOptions = LayoutOptions.Center } } },
            _error, _login,
            new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, Children = { register, Col(forgot, 1) } });

        Content = Ui.Screen(
            Ui.Logo(),
            new Label { Text = "SmartAI", FontSize = 30, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, HorizontalOptions = LayoutOptions.Center },
            new Label { Text = "Đăng nhập tài khoản SmartAI", FontSize = 15, TextColor = Ui.Muted, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, 8) },
            Ui.CardOf(form),
            Ui.CloudUrlEditor(),
            server);
    }

    private static View Col(View v, int col) { Grid.SetColumn(v, col); return v; }

    private async Task LoginAsync()
    {
        var acc = (_account.Text ?? "").Trim();
        if (acc.Length == 0) throw new Exception("Nhập số điện thoại hoặc email đã đăng ký.");
        if (string.IsNullOrEmpty(_pass.Text)) throw new Exception("Nhập mật khẩu.");
        var r = await Cloud.CallAsync(HttpMethod.Post, "/api/login", new { account = acc, password = _pass.Text });
        Cloud.Token = Cloud.Str(r, "token") ?? throw new Exception("SmartAI Cloud không trả phiên đăng nhập.");
        if (r.TryGetProperty("user", out var u)) Cloud.SaveUser(u);
        Cloud.Mode = "cloud";
        Cloud.ResumeHome = false;
        App.Show(new HomesPage());
    }
}

/// <summary>
/// Đăng ký (register) / Quên mật khẩu (reset) / Liên kết số điện thoại – email (link):
/// mã đồ hoạ → "Lấy mã" OTP (đếm ngược gửi lại) → mã OTP → mật khẩu + nhập lại.
/// Số điện thoại khi SmartAI Cloud chưa bật SMS: chỉ cần mã đồ hoạ (số chưa được xác minh — app nói rõ).
/// </summary>
public class VerifyPage : ContentPage
{
    private readonly string _mode;
    private string _kind = "phone";
    private readonly List<Button> _kindButtons = new();
    private readonly Label _targetLabel = Ui.Caption("");
    private readonly Entry _target = Ui.Input("");
    private readonly Image _captchaImg = new() { WidthRequest = 150, HeightRequest = 54, BackgroundColor = Colors.White, Aspect = Aspect.Fill };
    private readonly Entry _captcha = Ui.Input("Mã đồ hoạ");
    private readonly View _captchaRow;
    private readonly Entry _otp = Ui.Input("Mã OTP 6 số", Keyboard.Numeric);
    private readonly Button _send = new() { Text = "Lấy mã", BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White, CornerRadius = 10, HeightRequest = 48, FontSize = 14, WidthRequest = 130 };
    private readonly View _otpRow;
    private readonly Entry _pass = Ui.Input("Mật khẩu (8–32 ký tự, chữ + số)", password: true);
    private readonly Entry _pass2 = Ui.Input("Nhập lại mật khẩu", password: true);
    private readonly View _passBox;
    private readonly Label _note = Ui.Note();
    private readonly Label _info = new() { TextColor = Ui.OkText, FontSize = 13, IsVisible = false };
    private readonly Label _error = Ui.Error();
    private readonly Button _submit;
    private string? _captchaId;
    private int _countdown;
    // Khả năng của SmartAI Cloud (GET /api/hello)
    private bool _hello, _email = true, _sms, _phoneWithoutSms;

    public VerifyPage(string mode)
    {
        _mode = mode;
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        string title = mode switch { "reset" => "Quên mật khẩu", "link" => "Liên kết SĐT / email", _ => "Đăng ký tài khoản" };
        _submit = Ui.Main(mode switch { "reset" => "Đặt lại mật khẩu", "link" => "Liên kết", _ => "Đăng ký" });
        _submit.Clicked += async (_, _) => await Ui.Busy(_submit, "Đang xử lý...", _error, SubmitAsync);
        _send.Clicked += async (_, _) => await SendAsync();
        _otp.MaxLength = 6;
        _captcha.MaxLength = 6;

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await LoadCaptchaAsync();
        _captchaImg.GestureRecognizers.Add(tap);
        var refresh = new Button { Text = "↻", FontSize = 18, WidthRequest = 44, HeightRequest = 48, CornerRadius = 10, Padding = 0, BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White };
        refresh.Clicked += async (_, _) => await LoadCaptchaAsync();
        var capGrid = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) } };
        capGrid.Add(_captcha, 0, 0); capGrid.Add(new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 6 }, Content = _captchaImg }, 1, 0); capGrid.Add(refresh, 2, 0);
        _captchaRow = Ui.Stack(6, Ui.Caption("Mã đồ hoạ (bấm ảnh để đổi mã)"), capGrid);

        var otpGrid = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        otpGrid.Add(_otp, 0, 0); otpGrid.Add(_send, 1, 0);
        _otpRow = Ui.Stack(6, Ui.Caption("Mã xác thực OTP"), otpGrid);

        _passBox = Ui.Stack(6, Ui.Caption(mode == "reset" ? "Mật khẩu mới" : "Mật khẩu"), _pass, _pass2);
        _passBox.IsVisible = mode != "link";

        var seg = Ui.Segments(new[] { ("phone", "Số điện thoại"), ("email", "Email") }, () => _kind, k => { _kind = k; Apply(); }, _kindButtons);

        var form = Ui.Stack(10, seg, _targetLabel, _target, _captchaRow, _otpRow, _passBox, _note, _info, _error, _submit);
        var views = new List<View> { Ui.TopBar(title, Back), Ui.CardOf(form) };
        if (mode != "link") views.Add(Ui.CloudUrlEditor(async () => { _hello = false; await LoadHelloAsync(); await LoadCaptchaAsync(); }));
        if (mode == "register")
        {
            var toLogin = Ui.Link("Đã có tài khoản? Đăng nhập");
            toLogin.Clicked += (_, _) => App.Show(new CloudLoginPage());
            views.Add(toLogin);
        }
        Content = Ui.Screen(views.ToArray());
        Apply();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadHelloAsync();
        await LoadCaptchaAsync();
    }

    protected override bool OnBackButtonPressed() { Back(); return true; }

    private void Back()
    {
        _countdown = 0;
        if (_mode == "link") App.Show(new AccountPage());
        else App.Show(new CloudLoginPage());
    }

    private bool IsEmail => _kind == "email";
    /// <summary>Số điện thoại, SmartAI Cloud chưa có SMS: không có OTP, chỉ mã đồ hoạ khi gửi.</summary>
    private bool PhoneNoSms => !IsEmail && _hello && !_sms;

    private void Apply()
    {
        _targetLabel.Text = _mode switch
        {
            "reset" => IsEmail ? "Email đã đăng ký / đã liên kết" : "Số điện thoại đã đăng ký",
            "link" => IsEmail ? "Email cần liên kết" : "Số điện thoại cần liên kết",
            _ => IsEmail ? "Email" : "Số điện thoại",
        };
        _target.Placeholder = IsEmail ? "ten@gmail.com" : "0912345678";
        _target.Keyboard = IsEmail ? Keyboard.Email : Keyboard.Telephone;

        string note = "";
        bool canSubmit = true;
        _otpRow.IsVisible = !PhoneNoSms;
        if (PhoneNoSms)
        {
            if (_mode == "reset") { note = "SmartAI Cloud chưa bật gửi SMS nên không đặt lại mật khẩu bằng số điện thoại được — chọn “Email” và nhập email đã liên kết với tài khoản."; canSubmit = false; }
            else if (!_phoneWithoutSms) { note = "SmartAI Cloud chưa bật gửi SMS — hãy dùng email."; canSubmit = false; }
            else note = "SmartAI Cloud chưa bật gửi SMS: chỉ cần nhập mã đồ hoạ, KHÔNG có mã OTP. Số điện thoại sẽ chưa được xác minh — nên liên kết thêm email (Tài khoản → Liên kết) để lấy lại mật khẩu khi quên.";
        }
        else if (IsEmail && _hello && !_email) note = "SmartAI Cloud chưa cấu hình gửi email — liên hệ quản trị.";
        else if (IsEmail) note = "Mã OTP sẽ được gửi tới email này (kiểm tra cả thư mục Spam).";
        else note = "Mã OTP sẽ được gửi qua SMS tới số điện thoại này.";
        _note.Text = note; _note.IsVisible = note.Length > 0;
        _submit.IsEnabled = canSubmit;
    }

    private async Task LoadHelloAsync()
    {
        if (_hello || !Cloud.UrlConfigured) return;
        try
        {
            var r = await Cloud.CallAsync(HttpMethod.Get, "/api/hello");
            _email = Cloud.Bool(r, "email"); _sms = Cloud.Bool(r, "sms"); _phoneWithoutSms = Cloud.Bool(r, "phoneWithoutSms");
            _hello = true;
            // Không có SMS và không cho đăng ký SĐT → mặc định chọn Email.
            if (!_sms && (_mode == "reset" || !_phoneWithoutSms)) _kind = "email";
            Ui.Paint(_kindButtons, _kind);
            Apply();
        }
        catch (CloudException ex) { ShowError(ex.Message); }
    }

    private async Task LoadCaptchaAsync()
    {
        if (!Cloud.UrlConfigured) { ShowError("Chưa nhập “Địa chỉ SmartAI Cloud” — bấm ⚙ bên dưới để nhập."); return; }
        try
        {
            var r = await Cloud.CallAsync(HttpMethod.Get, "/api/captcha");
            _captchaId = Cloud.Str(r, "id");
            var img = Cloud.Str(r, "img") ?? "";
            var comma = img.IndexOf(',');
            var bytes = Convert.FromBase64String(comma >= 0 ? img[(comma + 1)..] : img);
            _captchaImg.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
            _captcha.Text = "";
        }
        catch (CloudException ex) { ShowError(ex.Message); }
        catch (FormatException) { ShowError("Mã đồ hoạ lỗi — bấm ↻ để lấy lại."); }
    }

    private void ShowError(string msg) { _error.Text = msg; _error.IsVisible = true; }

    private string Target() => (_target.Text ?? "").Trim();

    private async Task SendAsync()
    {
        if (_countdown > 0 || !_send.IsEnabled) return;
        _error.IsVisible = false; _info.IsVisible = false;
        if (Target().Length == 0) { ShowError(IsEmail ? "Nhập email." : "Nhập số điện thoại."); return; }
        if (IsEmail != Target().Contains('@')) { ShowError(IsEmail ? "Email không hợp lệ." : "Số điện thoại không hợp lệ (vd. 0912345678)."); return; }
        if (string.IsNullOrWhiteSpace(_captcha.Text)) { ShowError("Nhập mã đồ hoạ trước khi lấy mã OTP."); return; }
        _send.IsEnabled = false; _send.Text = "Đang gửi...";
        int wait = 0;
        try
        {
            var r = await Cloud.CallAsync(HttpMethod.Post, "/api/otp/send",
                new { target = Target(), purpose = _mode, captchaId = _captchaId, captcha = _captcha.Text?.Trim() }, auth: _mode == "link");
            _info.Text = Cloud.Str(r, "info") ?? "Đã gửi mã OTP."; _info.IsVisible = true;
            wait = Cloud.Int(r, "resendIn", 60);
            _otp.Focus();
        }
        catch (CloudException ex)
        {
            ShowError(ex.Message);
            if (ex.Status == 429 && ex.Message.Contains("giây")) wait = 30;
            if (ex.Status == 401) { App.Show(new CloudLoginPage(info: "Phiên đăng nhập đã hết hạn — đăng nhập lại.")); return; }
        }
        finally
        {
            _send.IsEnabled = true; _send.Text = "Lấy mã";
            await LoadCaptchaAsync();   // mã đồ hoạ chỉ dùng một lần (kể cả khi sai)
        }
        if (wait > 0) StartCountdown(wait);
    }

    private void StartCountdown(int seconds)
    {
        _countdown = seconds;
        _send.IsEnabled = false; _send.Text = $"Gửi lại ({_countdown}s)";
        Dispatcher.StartTimer(TimeSpan.FromSeconds(1), () =>
        {
            _countdown--;
            if (_countdown <= 0) { _send.IsEnabled = true; _send.Text = "Gửi lại mã"; return false; }
            _send.Text = $"Gửi lại ({_countdown}s)";
            return true;
        });
    }

    private async Task SubmitAsync()
    {
        _info.IsVisible = false;
        var t = Target();
        if (t.Length == 0) throw new Exception(IsEmail ? "Nhập email." : "Nhập số điện thoại.");
        if (IsEmail != t.Contains('@')) throw new Exception(IsEmail ? "Email không hợp lệ." : "Số điện thoại không hợp lệ (vd. 0912345678).");
        if (PhoneNoSms) { if (string.IsNullOrWhiteSpace(_captcha.Text)) throw new Exception("Nhập mã đồ hoạ."); }
        else if ((_otp.Text ?? "").Trim().Length != 6) throw new Exception("Nhập mã OTP 6 số (bấm “Lấy mã” nếu chưa có).");
        if (_mode != "link")
        {
            if ((_pass.Text ?? "").Length < 8) throw new Exception("Mật khẩu tối thiểu 8 ký tự, gồm ít nhất hai loại: chữ số, chữ thường, chữ hoa, ký tự đặc biệt.");
            if (_pass.Text != _pass2.Text) throw new Exception("Hai lần nhập mật khẩu không giống nhau.");
        }
        var otp = (_otp.Text ?? "").Trim();
        var cap = _captcha.Text?.Trim();
        try
        {
            switch (_mode)
            {
                case "register":
                {
                    var r = await Cloud.CallAsync(HttpMethod.Post, "/api/register", new { account = t, password = _pass.Text, otp, captchaId = _captchaId, captcha = cap });
                    var acc = Cloud.Str(r, "account") ?? t;
                    _countdown = 0;
                    App.Show(new CloudLoginPage(acc, Cloud.Bool(r, "verified")
                        ? "Đăng ký thành công! Đăng nhập bằng tài khoản vừa tạo."
                        : "Đăng ký thành công (số điện thoại chưa được xác minh qua SMS). Đăng nhập bằng tài khoản vừa tạo."));
                    break;
                }
                case "reset":
                {
                    var r = await Cloud.CallAsync(HttpMethod.Post, "/api/password/reset", new { target = t, otp, password = _pass.Text });
                    _countdown = 0;
                    App.Show(new CloudLoginPage(Cloud.Str(r, "account") ?? t, "Đã đặt lại mật khẩu — đăng nhập bằng mật khẩu mới."));
                    break;
                }
                default:
                    await Cloud.CallAsync(HttpMethod.Post, "/api/link", new { target = t, otp, captchaId = _captchaId, captcha = cap }, auth: true);
                    _countdown = 0;
                    await DisplayAlertAsync("Liên kết", $"Đã liên kết {t} với tài khoản.", "OK");
                    App.Show(new AccountPage());
                    break;
            }
        }
        catch (CloudException ex) when (ex.Status == 401 && _mode == "link")
        {
            App.Show(new CloudLoginPage(info: "Phiên đăng nhập đã hết hạn — đăng nhập lại."));
        }
        catch (CloudException) when (PhoneNoSms)
        {
            await LoadCaptchaAsync();   // mã đồ hoạ đã dùng → lấy mã mới rồi báo lỗi
            throw;
        }
    }
}

/// <summary>"Nhà của tôi": danh sách SmartHome Server lưu trong tài khoản SmartAI (đồng bộ các điện thoại). Bấm một nhà để mở.</summary>
public class HomesPage : ContentPage
{
    private readonly VerticalStackLayout _list = new() { Spacing = 10 };
    private readonly Label _status = Ui.Note();
    private readonly RefreshView _refresh;
    private List<CloudHome> _homes = Cloud.CachedHomes;
    private bool _opening;

    public HomesPage()
    {
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        var accountBtn = new Button { Text = "👤", FontSize = 20, WidthRequest = 46, HeightRequest = 46, CornerRadius = 23, Padding = 0, BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White };
        accountBtn.Clicked += (_, _) => App.Show(new AccountPage());
        var add = Ui.Main("+ Thêm nhà");
        add.Clicked += (_, _) => App.Show(new HomeEditPage(null, _homes));

        var content = new VerticalStackLayout
        {
            Padding = new Thickness(20, 40, 20, 30), Spacing = 12,
            Children =
            {
                Ui.TopBar("Nhà của tôi", null, accountBtn),
                new Label { Text = Cloud.DisplayName, TextColor = Ui.Muted, FontSize = 13, Margin = new Thickness(0, -10, 0, 4) },
                _status, _list, add,
                Ui.Note("Mỗi nhà là một SmartHome AI Server (IP Local / IP Public / DDNS + cổng). Danh sách lưu trong tài khoản SmartAI, đăng nhập trên điện thoại khác sẽ thấy ngay. Lần đầu mở một nhà, đăng nhập tài khoản của Server đó trên màn hình web như bình thường."),
            },
        };
        _refresh = new RefreshView { Content = new ScrollView { Content = content }, RefreshColor = Ui.Primary };
        _refresh.Command = new Command(async () => { await LoadAsync(); _refresh.IsRefreshing = false; });
        Content = _refresh;
        Render();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            _homes = await Cloud.GetHomesAsync();
            _status.IsVisible = false;
            Render();
        }
        catch (CloudException ex) when (ex.Status == 401)
        {
            App.Show(new CloudLoginPage(info: "Phiên đăng nhập đã hết hạn — đăng nhập lại."));
        }
        catch (CloudException ex)
        {
            _status.Text = $"Không tải được danh sách từ SmartAI Cloud — đang hiện bản lưu trên điện thoại.\n{ex.Message}";
            _status.TextColor = Ui.ErrorText; _status.IsVisible = true;
        }
    }

    private void Render()
    {
        _list.Children.Clear();
        if (_homes.Count == 0)
        {
            _list.Children.Add(Ui.CardOf(Ui.Stack(8,
                new Label { Text = "Chưa có nhà nào", TextColor = Colors.White, FontSize = 17, FontAttributes = FontAttributes.Bold },
                Ui.Note("Bấm “+ Thêm nhà” và nhập IP / DDNS + cổng của SmartHome AI Server."))));
            // Đã từng kết nối bằng IP Máy chủ → gợi ý thêm luôn máy chủ đó.
            if (ServerConfig.IsConfigured)
            {
                var cur = new CloudHome { Name = "Nhà của tôi", Type = ServerConfig.Type, Host = ServerConfig.Host, Port = ServerConfig.Port, Https = ServerConfig.Https };
                var b = Ui.Second($"Thêm máy chủ đang dùng ({cur.Address})");
                b.Clicked += async (_, _) =>
                {
                    try { _homes = await Cloud.SaveHomesAsync(new List<CloudHome>(_homes) { cur }); Render(); }
                    catch (CloudException ex) { await DisplayAlertAsync("Lỗi", ex.Message, "OK"); }
                };
                _list.Children.Add(b);
            }
            return;
        }
        foreach (var h in _homes) _list.Children.Add(HomeCard(h));
    }

    private View HomeCard(CloudHome h)
    {
        var edit = new Button { Text = "Sửa", FontSize = 13, HeightRequest = 36, CornerRadius = 10, Padding = new Thickness(12, 0), BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White };
        edit.Clicked += (_, _) => App.Show(new HomeEditPage(h, _homes));
        var del = new Button { Text = "Xoá", FontSize = 13, HeightRequest = 36, CornerRadius = 10, Padding = new Thickness(12, 0), BackgroundColor = Color.FromArgb("#3B1D2A"), TextColor = Ui.ErrorText };
        del.Clicked += async (_, _) =>
        {
            if (!await DisplayAlertAsync("Xoá nhà", $"Xoá “{h.Name}” khỏi tài khoản? (Không ảnh hưởng tới SmartHome Server.)", "Xoá", "Hủy")) return;
            try { _homes = await Cloud.SaveHomesAsync(_homes.Where(x => x.Id != h.Id).ToList()); Render(); }
            catch (CloudException ex) { await DisplayAlertAsync("Lỗi", ex.Message, "OK"); }
        };
        var info = Ui.Stack(2,
            new Label { Text = "⌂  " + h.Name, TextColor = Colors.White, FontSize = 17, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.TailTruncation },
            new Label { Text = $"{h.TypeLabel} · {h.Address}{(h.UseHttps ? " · 🔒 HTTPS" : "")}", TextColor = Ui.Muted, FontSize = 13 });
        var g = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) } };
        g.Add(info, 0, 0); g.Add(edit, 1, 0); g.Add(del, 2, 0);
        var card = Ui.CardOf(g);
        card.Padding = new Thickness(16, 14);
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await OpenAsync(h);
        info.GestureRecognizers.Add(tap);
        return card;
    }

    private async Task OpenAsync(CloudHome h)
    {
        if (_opening) return;
        _opening = true;
        _status.Text = $"Đang kết nối {h.Name} ({h.Address})..."; _status.TextColor = Ui.Muted; _status.IsVisible = true;
        try
        {
            await ConnectPage.PingAsync(h.Host, h.Port, h.UseHttps);
            Cloud.OpenHome(h);
        }
        catch (Exception ex)
        {
            _status.IsVisible = false;
            if (await DisplayAlertAsync("Không kết nối được",
                    $"Không kết nối được {h.Name} ({h.Address}). Kiểm tra điện thoại cùng Wi-Fi (IP Local) hoặc đã mở port (IP Public / DDNS) và Server đang chạy.\n({ex.Message})",
                    "Vẫn mở", "Hủy"))
                Cloud.OpenHome(h);
        }
        finally { _opening = false; }
    }
}

/// <summary>Thêm / sửa một nhà: tên + IP Local / IP Public / DDNS + cổng + HTTPS.</summary>
public class HomeEditPage : ContentPage
{
    private readonly CloudHome? _home;
    private readonly List<CloudHome> _all;
    private string _type;
    private readonly List<Button> _typeButtons = new();
    private readonly Entry _name, _host, _port;
    private readonly Label _hostLabel = Ui.Caption("");
    private readonly CheckBox _https;
    private readonly Label _error = Ui.Error();
    private readonly Label _ok = new() { TextColor = Ui.OkText, FontSize = 13, IsVisible = false };

    public HomeEditPage(CloudHome? home, List<CloudHome> all)
    {
        _home = home; _all = all;
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        _type = home?.Type ?? "local_ip";
        _name = Ui.Input("Vd. Nhà Hà Nội", text: home?.Name);
        _host = Ui.Input("", Keyboard.Url, text: home?.Host);
        _port = Ui.Input("5090", Keyboard.Numeric, text: (home?.Port ?? 5090).ToString());
        _https = new CheckBox { IsChecked = home?.Https ?? false, Color = Ui.Primary };

        var seg = Ui.Segments(new[] { ("local_ip", "IP Local"), ("public_ip", "IP Public"), ("ddns", "DDNS") }, () => _type, k => { _type = k; ApplyType(); }, _typeButtons);
        ApplyType();

        var save = Ui.Main("Lưu");
        save.Clicked += async (_, _) => await Ui.Busy(save, "Đang lưu...", _error, SaveAsync);
        var test = Ui.Second("Kiểm tra kết nối");
        test.Clicked += async (_, _) => await Ui.Busy(test, "Đang kiểm tra...", _error, async () =>
        {
            _ok.IsVisible = false;
            var h = Read();
            await ConnectPage.PingAsync(h.Host, h.Port, h.UseHttps);
            _ok.Text = $"Kết nối được SmartHome AI Server {h.Address}."; _ok.IsVisible = true;
        });

        var form = Ui.Stack(10,
            Ui.Caption("Tên nhà"), _name,
            Ui.Caption("Kết nối Server"), seg,
            _hostLabel, _host,
            Ui.Caption("Port"), _port,
            new HorizontalStackLayout { Spacing = 4, Children = { _https, new Label { Text = "HTTPS (cổng 8443 hoặc qua nginx)", TextColor = Ui.Muted, FontSize = 13, VerticalOptions = LayoutOptions.Center } } },
            _ok, _error, test, save);
        Content = Ui.Screen(Ui.TopBar(home == null ? "Thêm nhà" : "Sửa nhà", Back), Ui.CardOf(form),
            Ui.Note("Mật khẩu của SmartHome Server KHÔNG lưu lên SmartAI Cloud — bạn đăng nhập Server trên màn hình web khi mở nhà."));
    }

    protected override bool OnBackButtonPressed() { Back(); return true; }
    private static void Back() => App.Show(new HomesPage());

    private void ApplyType()
    {
        (_hostLabel.Text, _host.Placeholder) = _type switch
        {
            "public_ip" => ("IP Public", "113.161.x.x"),
            "ddns" => ("Tên miền DDNS", "nhacuatoi.ddns.net"),
            _ => ("Địa chỉ IP Server trong mạng LAN", "192.168.1.10"),
        };
    }

    private CloudHome Read()
    {
        var host = ServerConfig.CleanHost(_host.Text ?? "");
        if (string.IsNullOrEmpty(host)) throw new Exception("Nhập địa chỉ Server.");
        if (!int.TryParse(_port.Text, out var port) || port is < 1 or > 65535) throw new Exception("Port không hợp lệ (mặc định 5090).");
        var name = (_name.Text ?? "").Trim();
        return new CloudHome
        {
            Id = _home?.Id ?? "", Name = name.Length == 0 ? host : name, Type = _type, Host = host, Port = port,
            Https = ServerConfig.UseHttps(port, _https.IsChecked),
        };
    }

    private async Task SaveAsync()
    {
        var h = Read();
        var list = _all.Select(x => x.Id == h.Id && h.Id != "" ? h : x).ToList();
        if (_home == null) list.Add(h);
        await Cloud.SaveHomesAsync(list);
        App.Show(new HomesPage());
    }
}

/// <summary>Tài khoản SmartAI: tên hiển thị, liên kết, đổi mật khẩu, đăng xuất, xoá tài khoản, chuyển sang đăng nhập bằng IP Máy chủ.</summary>
public class AccountPage : ContentPage
{
    private readonly Label _info = new() { TextColor = Colors.White, FontSize = 14, LineHeight = 1.3 };
    private readonly Label _error = Ui.Error();

    public AccountPage()
    {
        BackgroundColor = App.Bg;
        NavigationPage.SetHasNavigationBar(this, false);
        ShowInfo(null);

        var nick = Ui.Second("Đổi tên hiển thị");
        nick.Clicked += async (_, _) =>
        {
            var n = await DisplayPromptAsync("Tên hiển thị", "Tên hiện trong app (tối đa 40 ký tự):", "Lưu", "Hủy", maxLength: 40, initialValue: Cloud.Nickname);
            if (n == null) return;
            await Run(async () => { await Cloud.CallAsync(HttpMethod.Post, "/api/nickname", new { nickname = n.Trim() }, auth: true); Cloud.Nickname = n.Trim(); await LoadAsync(); });
        };
        var link = Ui.Second("Liên kết số điện thoại / email");
        link.Clicked += (_, _) => App.Show(new VerifyPage("link"));

        // Đổi mật khẩu
        var oldP = Ui.Input("Mật khẩu hiện tại", password: true);
        var newP = Ui.Input("Mật khẩu mới (8–32 ký tự, chữ + số)", password: true);
        var newP2 = Ui.Input("Nhập lại mật khẩu mới", password: true);
        var savePass = Ui.Main("Lưu mật khẩu mới");
        var passErr = Ui.Error();
        var passBox = Ui.Stack(8, oldP, newP, newP2, passErr, savePass);
        passBox.IsVisible = false;
        var passBtn = Ui.Second("Đổi mật khẩu");
        passBtn.Clicked += (_, _) => passBox.IsVisible = !passBox.IsVisible;
        savePass.Clicked += async (_, _) => await Ui.Busy(savePass, "Đang lưu...", passErr, async () =>
        {
            if (string.IsNullOrEmpty(oldP.Text)) throw new Exception("Nhập mật khẩu hiện tại.");
            if ((newP.Text ?? "").Length < 8) throw new Exception("Mật khẩu mới tối thiểu 8 ký tự, gồm ít nhất hai loại: chữ số, chữ thường, chữ hoa, ký tự đặc biệt.");
            if (newP.Text != newP2.Text) throw new Exception("Hai lần nhập mật khẩu mới không giống nhau.");
            try
            {
                var r = await Cloud.CallAsync(HttpMethod.Post, "/api/password/change", new { old = oldP.Text, @new = newP.Text }, auth: true);
                if (Cloud.Str(r, "token") is { Length: > 0 } t) Cloud.Token = t;   // phiên cũ trên các điện thoại khác hết hiệu lực
            }
            catch (CloudException ex) when (ex.Status == 401) { App.Show(new CloudLoginPage(info: "Phiên đăng nhập đã hết hạn — đăng nhập lại.")); return; }
            oldP.Text = newP.Text = newP2.Text = "";
            passBox.IsVisible = false;
            await DisplayAlertAsync("Đổi mật khẩu", "Đã đổi mật khẩu. Các điện thoại khác phải đăng nhập lại.", "OK");
        });

        var logout = Ui.Second("Đăng xuất");
        logout.Clicked += async (_, _) =>
        {
            if (!await DisplayAlertAsync("Đăng xuất", "Đăng xuất tài khoản SmartAI trên điện thoại này?", "Đăng xuất", "Hủy")) return;
            Cloud.Logout();
            App.Show(new CloudLoginPage());
        };

        var toServer = Ui.Second("Chuyển sang đăng nhập bằng IP Máy chủ");
        toServer.Clicked += (_, _) => { Cloud.Mode = "server"; Cloud.ResumeHome = false; App.Show(new ConnectPage()); };

        // Xoá tài khoản
        var delPass = Ui.Input("Nhập mật khẩu để xác nhận", password: true);
        var delBtn = Ui.Main("Xoá vĩnh viễn tài khoản", Ui.Danger);
        var delErr = Ui.Error();
        var delBox = Ui.Stack(8, Ui.Note("Xoá tài khoản và toàn bộ thư mục cloud (danh sách nhà, cài đặt). Không thể khôi phục. SmartHome Server ở nhà không bị ảnh hưởng."), delPass, delErr, delBtn);
        delBox.IsVisible = false;
        var delToggle = Ui.Link("Xoá tài khoản");
        delToggle.TextColor = Ui.ErrorText;
        delToggle.Clicked += (_, _) => delBox.IsVisible = !delBox.IsVisible;
        delBtn.Clicked += async (_, _) => await Ui.Busy(delBtn, "Đang xoá...", delErr, async () =>
        {
            if (string.IsNullOrEmpty(delPass.Text)) throw new Exception("Nhập mật khẩu.");
            if (!await DisplayAlertAsync("Xoá tài khoản", $"Xoá vĩnh viễn tài khoản {Cloud.Account}?", "Xoá", "Hủy")) return;
            await Cloud.CallAsync(HttpMethod.Delete, "/api/account", new { password = delPass.Text }, auth: true);
            Cloud.Logout(); Cloud.Account = ""; Cloud.Nickname = "";
            App.Show(new CloudLoginPage(info: "Đã xoá tài khoản."));
        });

        Content = Ui.Screen(
            Ui.TopBar("Tài khoản", Back),
            Ui.CardOf(Ui.Stack(8, _info, _error)),
            nick, link, passBtn, passBox,
            new Label { Text = $"Địa chỉ SmartAI Cloud: {Cloud.Url}\n(đổi ở màn hình đăng nhập sau khi Đăng xuất)", TextColor = Ui.Muted, FontSize = 12 },
            logout, toServer, delToggle, delBox);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    protected override bool OnBackButtonPressed() { Back(); return true; }
    private static void Back() => App.Show(new HomesPage());

    private async Task Run(Func<Task> work)
    {
        try { _error.IsVisible = false; await work(); }
        catch (CloudException ex) when (ex.Status == 401) { App.Show(new CloudLoginPage(info: "Phiên đăng nhập đã hết hạn — đăng nhập lại.")); }
        catch (Exception ex) { _error.Text = ex.Message; _error.IsVisible = true; }
    }

    private Task LoadAsync() => Run(async () =>
    {
        var me = await Cloud.CallAsync(HttpMethod.Get, "/api/me", auth: true);
        Cloud.SaveUser(me);
        ShowInfo(me);
    });

    private void ShowInfo(JsonElement? me)
    {
        string phone = "", email = "";
        bool verified = true;
        if (me is { } m)
        {
            phone = Cloud.Str(m, "phone") ?? ""; email = Cloud.Str(m, "email") ?? ""; verified = Cloud.Bool(m, "phoneVerified");
        }
        _info.Text =
            $"Tài khoản: {Cloud.Account}\n" +
            $"Tên hiển thị: {(string.IsNullOrWhiteSpace(Cloud.Nickname) ? "(chưa đặt)" : Cloud.Nickname)}" +
            (me == null ? "" :
                $"\nSố điện thoại: {(phone.Length == 0 ? "(chưa liên kết)" : phone + (verified ? "" : " — chưa xác minh"))}" +
                $"\nEmail: {(email.Length == 0 ? "(chưa liên kết)" : email)}");
    }
}
