using System.Text.Json;
using Microsoft.Maui.Controls.Shapes;

namespace SmartAI;

/// <summary>
/// Đăng nhập tài khoản SmartAI (kiểu SuperVMS): chọn Số điện thoại | Email → tài khoản + mật khẩu → Đăng nhập.
/// Không cần nhập địa chỉ máy chủ tài khoản — địa chỉ SmartAI Cloud gắn sẵn trong app (Cloud.Url).
/// </summary>
public class CloudLoginPage : ContentPage
{
    private string _kind;
    private readonly List<Button> _kindButtons = new();
    private readonly Label _accountLabel = Ui.Caption("");
    private readonly Entry _account;
    private readonly Entry _pass = Ui.Input(password: true);
    private readonly Label _error = Ui.Error();
    private readonly Label _info = Ui.Info();
    private readonly Button _login = Ui.Main("Đăng nhập");

    public CloudLoginPage(string? account = null, string? info = null)
    {
        Ui.Setup(this);
        var acc = account ?? Cloud.Account;
        _kind = acc.Contains('@') ? "email" : "phone";
        _account = Ui.Input(text: acc);
        _login.Clicked += async (_, _) => await Ui.Busy(_login, "Đang đăng nhập...", _error, LoginAsync);
        _pass.Completed += async (_, _) => await Ui.Busy(_login, "Đang đăng nhập...", _error, LoginAsync);
        if (!string.IsNullOrEmpty(info)) { _info.Text = info; _info.IsVisible = true; }

        var tabs = Ui.Tabs(new[] { ("phone", "Số điện thoại"), ("email", "Email") }, () => _kind, k => { _kind = k; Apply(); }, _kindButtons);

        var register = Ui.LinkButton("Đăng ký tài khoản");
        register.HorizontalOptions = LayoutOptions.Start;
        register.Clicked += (_, _) => App.Show(new VerifyPage("register", _kind));
        var forgot = Ui.LinkButton("Quên mật khẩu?");
        forgot.HorizontalOptions = LayoutOptions.End;
        forgot.Clicked += (_, _) => App.Show(new VerifyPage("reset", _kind));
        var links = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, Children = { register, Ui.Col(forgot, 1) } };

        var form = Ui.Stack(14,
            tabs,
            Ui.Stack(6, _accountLabel, Ui.Box(_account)),
            Ui.Field("Mật khẩu", _pass, Ui.Eye(_pass)),
            _info, _error,
            _login,
            links);

        var server = Ui.LinkButton("Đăng nhập bằng IP máy chủ", 15);
        server.FontAttributes = FontAttributes.Bold;
        server.HorizontalOptions = LayoutOptions.Center;
        server.Clicked += (_, _) => { Cloud.Mode = "server"; App.Show(new ConnectPage()); };

        Content = Ui.Screen(new Thickness(22, 44, 22, 20),
            Ui.Brand("Đăng nhập bằng số điện thoại hoặc email"),
            new BoxView { HeightRequest = 6, Color = Colors.Transparent },
            Ui.CardOf(form),
            server,
            Ui.Footer(() => new CloudLoginPage()));
        Apply();
    }

    private bool IsEmail => _kind == "email";

    private void Apply()
    {
        _accountLabel.Text = IsEmail ? "Email" : "Số điện thoại";
        _account.Keyboard = IsEmail ? Keyboard.Email : Keyboard.Telephone;
        _error.IsVisible = false;
    }

    private async Task LoginAsync()
    {
        _info.IsVisible = false;
        var acc = (_account.Text ?? "").Trim();
        if (acc.Length == 0) throw new Exception(IsEmail ? "Nhập email đã đăng ký." : "Nhập số điện thoại đã đăng ký.");
        if (IsEmail && !acc.Contains('@')) throw new Exception("Email không hợp lệ.");
        if (!IsEmail && acc.Contains('@')) throw new Exception("Số điện thoại không hợp lệ (vd. 0912345678) — hoặc chọn “Email”.");
        if (string.IsNullOrEmpty(_pass.Text)) throw new Exception("Nhập mật khẩu.");
        if (Cloud.Offline)
        {
            // Tài khoản lưu trên điện thoại (không có SmartAI Cloud) — như SuperVMS.
            acc = LocalAccounts.Normalize(acc);
            if (!LocalAccounts.Exists(acc)) throw new Exception("Tài khoản chưa đăng ký trên điện thoại này — bấm “Đăng ký tài khoản”.");
            if (!await Task.Run(() => LocalAccounts.Check(acc, _pass.Text!))) throw new Exception("Sai mật khẩu.");
            Cloud.Account = acc;
            Cloud.Nickname = LocalAccounts.Get(acc)?.Nickname ?? "";
            Cloud.Token = "local";
            Cloud.Mode = "cloud";
            Cloud.ResumeHome = false;
            Cloud.ShowMain();
            return;
        }
        var r = await Cloud.CallAsync(HttpMethod.Post, "/api/login", new { account = acc, password = _pass.Text });
        Cloud.Token = Cloud.Str(r, "token") ?? throw new Exception("Dịch vụ tài khoản không trả phiên đăng nhập — thử lại.");
        if (r.TryGetProperty("user", out var u)) Cloud.SaveUser(u);
        Cloud.Mode = "cloud";
        Cloud.ResumeHome = false;
        Cloud.ShowMain();
    }
}

/// <summary>
/// Đăng ký (register) / Quên mật khẩu (reset) / Liên kết số điện thoại – email (link):
/// Số điện thoại | Email → mã đồ hoạ → "Lấy mã" OTP (đếm ngược gửi lại) → mã OTP → mật khẩu + nhập lại.
/// Số điện thoại khi SmartAI Cloud chưa bật SMS: chỉ cần mã đồ hoạ (số chưa được xác minh — app nói rõ).
/// </summary>
public class VerifyPage : ContentPage
{
    private readonly string _mode;
    private string _kind;
    private readonly List<Button> _kindButtons = new();
    private readonly Label _targetLabel = Ui.Caption("");
    private readonly Entry _target = Ui.Input();
    private readonly Image _captchaImg = new() { WidthRequest = 112, HeightRequest = 42, Aspect = Aspect.Fill };
    private readonly Entry _captcha = Ui.Input();
    private readonly View _captchaRow;
    private readonly Entry _otp = Ui.Input(kb: Keyboard.Numeric);
    private readonly Button _send = new() { Text = "Lấy mã", Background = Ui.MainBrush, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, CornerRadius = 11, HeightRequest = 42, FontSize = 14, MinimumWidthRequest = 104, Padding = new Thickness(12, 0) };
    private readonly View _otpRow;
    private readonly Entry _pass = Ui.Input(password: true);
    private readonly Entry _pass2 = Ui.Input(password: true);
    private readonly View _passBox;
    private readonly Label _note = Ui.Note();
    private readonly Label _info = Ui.Info();
    private readonly Label _error = Ui.Error();
    private readonly Button _submit;
    private string? _captchaId;
    private int _countdown;
    // Khả năng của SmartAI Cloud (GET /api/hello)
    private bool _hello, _email = true, _sms, _phoneWithoutSms;

    public VerifyPage(string mode, string kind = "phone")
    {
        _mode = mode;
        _kind = kind == "email" ? "email" : "phone";
        Ui.Setup(this);
        string title = mode switch { "reset" => "Quên mật khẩu", "link" => "Liên kết SĐT / email", _ => "Đăng ký tài khoản" };
        _submit = Ui.Main(mode switch { "reset" => "Đặt lại mật khẩu", "link" => "Liên kết", _ => "Đăng ký" });
        _submit.Clicked += async (_, _) => await Ui.Busy(_submit, "Đang xử lý...", _error, SubmitAsync);
        _send.Clicked += async (_, _) => await SendAsync();
        _otp.MaxLength = 6;
        _captcha.MaxLength = 6;
        _otp.Placeholder = "6 chữ số";

        // Mã đồ hoạ: bấm ảnh để đổi mã.
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await LoadCaptchaAsync();
        var capBox = new Border
        {
            StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 9 }, BackgroundColor = Color.FromArgb("#E8EEF9"),
            Margin = new Thickness(0, 4), Content = _captchaImg, VerticalOptions = LayoutOptions.Center,
        };
        capBox.GestureRecognizers.Add(tap);
        _captchaRow = Ui.Field("Mã đồ hoạ (bấm ảnh để đổi mã)", _captcha, capBox);
        _otpRow = Ui.Field("Mã xác thực OTP", _otp, _send);

        _passBox = Ui.Stack(14,
            Ui.Field(mode == "reset" ? "Mật khẩu mới" : "Mật khẩu", _pass, Ui.Eye(_pass, _pass2)),
            Ui.Field("Nhập lại mật khẩu", _pass2));
        _passBox.IsVisible = mode != "link";

        var tabs = Ui.Tabs(new[] { ("phone", "Số điện thoại"), ("email", "Email") }, () => _kind, k => { _kind = k; Apply(); }, _kindButtons);

        var form = Ui.Stack(14, tabs, Ui.Stack(6, _targetLabel, Ui.Box(_target)), _captchaRow, _otpRow, _passBox, _note, _info, _error, _submit);
        var views = new List<View> { Ui.TopBar(title, Back), Ui.CardOf(form) };
        if (mode == "register")
        {
            var toLogin = Ui.LinkButton("Đã có tài khoản? Đăng nhập", 15);
            toLogin.HorizontalOptions = LayoutOptions.Center;
            toLogin.Clicked += (_, _) => Back();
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
        _target.Keyboard = IsEmail ? Keyboard.Email : Keyboard.Telephone;

        string note = "";
        bool canSubmit = true;
        _otpRow.IsVisible = !PhoneNoSms && !Cloud.Offline;
        _captchaRow.IsVisible = !Cloud.Offline;
        if (Cloud.Offline)
        {
            // Như SuperVMS: không có máy chủ tài khoản → đăng ký / đặt lại mật khẩu ngay trên điện thoại, không mã xác nhận.
            note = _mode switch
            {
                "reset" => "Đặt lại mật khẩu cho tài khoản đã đăng ký trên điện thoại này.",
                "link" => "Số điện thoại / email liên kết được lưu trong tài khoản trên điện thoại này.",
                _ => "Tài khoản lưu trên điện thoại này, dùng ngay sau khi đăng ký (không cần mã xác nhận).",
            };
        }
        else if (PhoneNoSms)
        {
            if (_mode == "reset") { note = "Chưa hỗ trợ gửi SMS nên không đặt lại mật khẩu bằng số điện thoại được — chọn “Email” và nhập email đã liên kết với tài khoản."; canSubmit = false; }
            else if (!_phoneWithoutSms) { note = "Chưa hỗ trợ gửi SMS — hãy dùng email."; canSubmit = false; }
            else note = "Chưa hỗ trợ gửi SMS: chỉ cần nhập mã đồ hoạ, KHÔNG có mã OTP. Số điện thoại sẽ chưa được xác minh — nên liên kết thêm email (Tài khoản → Liên kết) để lấy lại mật khẩu khi quên.";
        }
        else if (IsEmail && _hello && !_email) note = "Chưa hỗ trợ gửi email — liên hệ người cung cấp dịch vụ.";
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
        if (!Cloud.UrlConfigured) return;   // báo "chưa sẵn sàng" khi người dùng bấm gửi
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
        catch (FormatException) { ShowError("Mã đồ hoạ lỗi — bấm vào ảnh để lấy lại."); }
    }

    private void ShowError(string msg) { _error.Text = msg; _error.IsVisible = true; }

    private string Target() => (_target.Text ?? "").Trim();

    private async Task SendAsync()
    {
        if (_countdown > 0 || !_send.IsEnabled) return;
        _error.IsVisible = false; _info.IsVisible = false;
        if (!Cloud.UrlConfigured) { ShowError(Cloud.NotReadyMessage); return; }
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
        _send.IsEnabled = false; _send.Text = $"{_countdown}s";
        Dispatcher.StartTimer(TimeSpan.FromSeconds(1), () =>
        {
            _countdown--;
            if (_countdown <= 0) { _send.IsEnabled = true; _send.Text = "Gửi lại"; return false; }
            _send.Text = $"{_countdown}s";
            return true;
        });
    }

    private async Task SubmitAsync()
    {
        _info.IsVisible = false;
        if (Cloud.Offline) { await SubmitLocalAsync(); return; }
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

    /// <summary>Không có SmartAI Cloud: đăng ký / quên mật khẩu / liên kết ngay trên điện thoại (như SuperVMS).</summary>
    private async Task SubmitLocalAsync()
    {
        var t = LocalAccounts.Normalize(Target());
        if (t.Length == 0) throw new Exception(IsEmail ? "Nhập email." : "Nhập số điện thoại.");
        if (IsEmail != t.Contains('@')) throw new Exception(IsEmail ? "Email không hợp lệ." : "Số điện thoại không hợp lệ (vd. 0912345678) — hoặc chọn “Email”.");
        if (LocalAccounts.Validate(t, IsEmail) is { } bad) throw new Exception(bad);
        if (_mode != "link")
        {
            if (LocalAccounts.PasswordRule(_pass.Text) is { } pr) throw new Exception(pr);
            if (_pass.Text != _pass2.Text) throw new Exception("Hai lần nhập mật khẩu không giống nhau.");
        }
        _countdown = 0;
        switch (_mode)
        {
            case "register":
                if (LocalAccounts.Exists(t)) throw new Exception($"“{t}” đã đăng ký trên điện thoại này — đăng nhập hoặc dùng “Quên mật khẩu”.");
                await Task.Run(() => LocalAccounts.Register(t, _pass.Text!));
                // Đăng ký xong vào thẳng "Nhà của tôi" như SuperVMS.
                Cloud.Account = t; Cloud.Nickname = ""; Cloud.Token = "local"; Cloud.Mode = "cloud"; Cloud.ResumeHome = false;
                await DisplayAlertAsync("Đăng ký", "Đăng ký thành công!", "OK");
                Cloud.ShowMain();
                break;
            case "reset":
                if (!LocalAccounts.Exists(t)) throw new Exception("Tài khoản chưa đăng ký trên điện thoại này.");
                await Task.Run(() => LocalAccounts.ResetPassword(t, _pass.Text!));
                App.Show(new CloudLoginPage(t, "Đã đặt lại mật khẩu — đăng nhập bằng mật khẩu mới."));
                break;
            default:
                LocalAccounts.Update(Cloud.Account, a => { if (IsEmail) a.Email = t; else a.Phone = t; });
                await DisplayAlertAsync("Liên kết", $"Đã liên kết {t} với tài khoản.", "OK");
                App.Show(new AccountPage());
                break;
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
        Ui.Setup(this);
        var accountBtn = new Button { Text = "👤", FontSize = 20, WidthRequest = 46, HeightRequest = 46, CornerRadius = 23, Padding = 0, BackgroundColor = Color.FromArgb("#162C60"), TextColor = Colors.White };
        accountBtn.Clicked += (_, _) => App.Show(new AccountPage());
        var add = Ui.Main("+ Thêm nhà");
        add.Clicked += (_, _) => App.Show(new HomeEditPage(null, _homes));

        var content = new VerticalStackLayout
        {
            Padding = new Thickness(20, 36, 20, 24), Spacing = 12,
            Children =
            {
                Ui.TopBar("Nhà của tôi", Cloud.ShowMain, accountBtn),
                new Label { Text = Cloud.DisplayName, TextColor = Ui.Muted, FontSize = 13, Margin = new Thickness(0, -10, 0, 4) },
                _status, _list, add,
                Ui.Note(Cloud.Offline
                    ? "Mỗi nhà là một SmartHome AI Server: địa chỉ trong nhà (IP LAN) và/hoặc địa chỉ từ xa (IP Public / DDNS + cổng NAT), cùng tài khoản của Server đó. Bấm một nhà để điều khiển. Danh sách lưu trong tài khoản trên điện thoại này."
                    : "Mỗi nhà là một SmartHome AI Server: địa chỉ trong nhà (IP LAN) và/hoặc địa chỉ từ xa (IP Public / DDNS + cổng NAT), cùng tài khoản của Server đó. Bấm một nhà để điều khiển. Danh sách đồng bộ theo tài khoản SmartAI (mật khẩu Server chỉ lưu trên điện thoại)."),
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

    protected override bool OnBackButtonPressed() { Cloud.ShowMain(); return true; }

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
            _status.Text = $"Không tải được danh sách — đang hiện bản lưu trên điện thoại.\n{ex.Message}";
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
                Ui.Note("Bấm “+ Thêm nhà” và nhập IP máy chủ + cổng của SmartHome AI Server."))));
            // Đã từng đăng nhập bằng IP máy chủ → gợi ý thêm luôn máy chủ đó.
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
            try { _homes = await Cloud.SaveHomesAsync(_homes.Where(x => x.Id != h.Id).ToList()); HomeApi.Forget(h.Id); Render(); }
            catch (CloudException ex) { await DisplayAlertAsync("Lỗi", ex.Message, "OK"); }
        };
        var addr = string.Join("  ·  ", new[] { h.Host.Length > 0 ? $"🏠 {h.Host}:{h.Port}" : "", h.HasRemote ? $"🌐 {h.RemoteAddress}" : "" }.Where(s => s.Length > 0));
        var info = Ui.Stack(2,
            new Label { Text = (h.Id == HomeApi.Current?.Id ? "✓  " : "⌂  ") + h.Name, TextColor = Colors.White, FontSize = 17, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.TailTruncation },
            new Label { Text = addr, TextColor = Ui.Muted, FontSize = 13 });
        var g = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) } };
        g.Add(info, 0, 0); g.Add(edit, 1, 0); g.Add(del, 2, 0);
        var card = Ui.CardOf(g);
        card.Padding = new Thickness(16, 14);
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await OpenAsync(h);
        info.GestureRecognizers.Add(tap);
        return card;
    }

    /// <summary>Chọn nhà → về giao diện SmartAI Home của nhà đó (giao diện tự kết nối và báo lỗi nếu không tới được máy chủ).</summary>
    private Task OpenAsync(CloudHome h)
    {
        if (_opening) return Task.CompletedTask;
        _opening = true;
        HomeApi.CurrentId = h.Id;
        Cloud.ShowMain();
        return Task.CompletedTask;
    }
}

/// <summary>
/// Thêm / sửa một nhà: tên, địa chỉ trong nhà (IP LAN — có nút tìm trong Wi-Fi), địa chỉ từ xa (IP Public / DDNS + cổng NAT, dùng khi 4G / Wi-Fi khác),
/// tài khoản SmartHome Server (lưu trên điện thoại bằng SecureStorage để app tự đăng nhập). App tự dò http / https.
/// </summary>
public class HomeEditPage : ContentPage
{
    private readonly CloudHome? _home;
    private readonly List<CloudHome> _all;
    private readonly Func<Page> _back;
    private readonly Entry _name, _host, _port, _rhost, _rport, _user;
    private readonly Entry _pass = Ui.Input(password: true);
    private readonly Label _error = Ui.Error();
    private readonly Label _ok = Ui.Info();
    private readonly VerticalStackLayout _found = new() { Spacing = 6, IsVisible = false };

    public HomeEditPage(CloudHome? home, List<CloudHome> all, Func<Page>? back = null)
    {
        _home = home; _all = all; _back = back ?? (() => new HomesPage());
        Ui.Setup(this);
        _name = Ui.Input(text: home?.Name);
        _host = Ui.Input(kb: Keyboard.Url, text: home?.Host, placeholder: "vd. 192.168.1.10");
        _port = Ui.Input(kb: Keyboard.Numeric, text: (home?.Port ?? 6060).ToString());
        _port.MaxLength = 5;
        _rhost = Ui.Input(kb: Keyboard.Url, text: home?.RemoteHost, placeholder: "vd. 113.161.x.x hoặc nha.ddns.net");
        _rport = Ui.Input(kb: Keyboard.Numeric, text: (home?.RemotePort ?? 6060).ToString());
        _rport.MaxLength = 5;
        _user = Ui.Input(placeholder: "vd. admin");
        _user.Keyboard = Keyboard.Plain;

        var save = Ui.Main("Lưu");
        save.Clicked += async (_, _) => await Ui.Busy(save, "Đang lưu...", _error, SaveAsync);
        var test = Ui.Second("Kiểm tra kết nối");
        test.Clicked += async (_, _) => await Ui.Busy(test, "Đang kiểm tra...", _error, TestAsync);
        var scan = Ui.Second("🔍 Tìm máy chủ trong Wi-Fi này");
        scan.Clicked += async (_, _) => await Ui.Busy(scan, "Đang tìm...", _error, async () =>
        {
            _ok.IsVisible = false;
            int.TryParse(_port.Text, out var p);
            var list = await HomeApi.ScanLanAsync(p is > 0 and < 65536 ? p : 6060, pct => MainThread.BeginInvokeOnMainThread(() => scan.Text = $"Đang tìm... {pct}%"));
            _found.Children.Clear();
            if (list.Count == 0) throw new Exception("Không thấy SmartHome AI Server nào trong Wi-Fi này (cổng " + (p > 0 ? p : 6060) + "). Kiểm tra máy chủ đang chạy và tường lửa, hoặc nhập IP.");
            foreach (var f in list)
            {
                var b = Ui.Second($"🖥  {f.Ip}:{f.Port}{(f.Version.Length > 0 ? "  ·  v" + f.Version : "")}");
                b.Clicked += (_, _) => { _host.Text = f.Ip; _port.Text = f.Port.ToString(); _found.IsVisible = false; };
                _found.Children.Add(b);
            }
            _found.IsVisible = true;
        });

        Grid Row(string l1, Entry e1, string l2, Entry e2)
        {
            var g = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(new GridLength(2, GridUnitType.Star)), new(GridLength.Star) } };
            g.Add(Ui.Field(l1, e1), 0, 0); g.Add(Ui.Field(l2, e2), 1, 0);
            return g;
        }

        var form = Ui.Stack(14,
            Ui.Field("Tên nhà", _name),
            new Label { Text = "🏠 Trong nhà (cùng Wi-Fi với máy chủ)", TextColor = Colors.White, FontAttributes = FontAttributes.Bold },
            Row("IP LAN máy chủ", _host, "Port", _port), scan, _found,
            new Label { Text = "🌐 Từ xa (4G / Wi-Fi khác)", TextColor = Colors.White, FontAttributes = FontAttributes.Bold },
            Row("IP Public hoặc tên miền DDNS", _rhost, "Port NAT", _rport),
            Ui.Note("Mở NAT (Port Forwarding) trên router: cổng ngoài → IP LAN máy chủ, cổng 6060. Để trống nếu chỉ dùng trong nhà."),
            new Label { Text = "🔑 Tài khoản SmartHome Server", TextColor = Colors.White, FontAttributes = FontAttributes.Bold },
            Ui.Field("Tài khoản", _user), Ui.Field("Mật khẩu", _pass, Ui.Eye(_pass)),
            Ui.Note(home == null ? "Tài khoản đăng nhập SmartHome Server (như trên phần mềm Client). Lưu mã hoá trên điện thoại này để app tự đăng nhập."
                : "Để trống mật khẩu = giữ tài khoản đã lưu."),
            _ok, _error, test, save);
        Content = Ui.Screen(Ui.TopBar(home == null ? "Thêm nhà" : "Sửa nhà", Back), Ui.CardOf(form));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_home != null && string.IsNullOrEmpty(_user.Text) && await HomeApi.GetCredAsync(_home.Id) is { } c) _user.Text = c.User;
    }

    protected override bool OnBackButtonPressed() { Back(); return true; }
    private void Back() => App.Show(_back());

    private static (string host, int port, string scheme) Addr(Entry host, Entry port, string what, bool required)
    {
        var p = ServerConfig.Parse(host.Text ?? "");
        if (p.port > 0) port.Text = p.port.ToString();
        if (p.host.Length == 0) { if (required) throw new Exception($"Nhập {what}."); return ("", 6060, ""); }
        if (!System.Text.RegularExpressions.Regex.IsMatch(p.host, @"^[A-Za-z0-9.\-]+$")) throw new Exception($"{what} không hợp lệ.");
        if (!int.TryParse(port.Text, out var n) || n is < 1 or > 65535) throw new Exception($"Port của {what} không hợp lệ (mặc định 6060).");
        return (p.host, n, p.scheme);
    }

    private CloudHome Read()
    {
        var lan = Addr(_host, _port, "IP LAN máy chủ", false);
        var rem = Addr(_rhost, _rport, "địa chỉ từ xa", false);
        if (lan.host.Length == 0 && rem.host.Length == 0) throw new Exception("Nhập IP LAN của máy chủ (trong nhà) hoặc IP Public / DDNS (từ xa).");
        var name = (_name.Text ?? "").Trim();
        var type = lan.host.Length > 0 ? "local_ip" : System.Net.IPAddress.TryParse(rem.host, out _) ? "public_ip" : "ddns";
        return new CloudHome
        {
            Id = string.IsNullOrEmpty(_home?.Id) ? Guid.NewGuid().ToString("N") : _home!.Id,
            Name = name.Length == 0 ? (lan.host.Length > 0 ? lan.host : rem.host) : name, Type = type,
            Host = lan.host, Port = lan.host.Length > 0 ? lan.port : 6060, Https = lan.scheme == "https" || (_home != null && _home.Host == lan.host && _home.Port == lan.port && _home.Https),
            RemoteHost = rem.host, RemotePort = rem.host.Length > 0 ? rem.port : 6060,
            RemoteHttps = rem.scheme == "https" || (_home != null && _home.RemoteHost == rem.host && _home.RemotePort == rem.port && _home.RemoteHttps),
        };
    }

    private async Task TestAsync()
    {
        _ok.IsVisible = false;
        var h = Read();
        var lines = new List<string>();
        string? firstErr = null;
        HomeEndpoint? ok = null;
        if (h.Host.Length > 0)
        {
            try { h.Https = await SmartHomeServer.DetectHttpsAsync(h.Host, h.Port, h.Https ? "https" : ""); lines.Add($"✓ Trong nhà {h.Host}:{h.Port}{(h.Https ? " (HTTPS)" : "")}"); ok ??= new(h.Host, h.Port, h.Https, false); }
            catch (Exception ex) { lines.Add($"✗ Trong nhà {h.Host}:{h.Port}: không tới được (bình thường nếu điện thoại đang ở ngoài Wi-Fi nhà)."); firstErr ??= ex.Message; }
        }
        if (h.HasRemote)
        {
            try { h.RemoteHttps = await SmartHomeServer.DetectHttpsAsync(h.RemoteHost, h.RemotePort, h.RemoteHttps ? "https" : ""); lines.Add($"✓ Từ xa {h.RemoteAddress}{(h.RemoteHttps ? " (HTTPS)" : "")}"); ok ??= new(h.RemoteHost, h.RemotePort, h.RemoteHttps, true); }
            catch (Exception ex) { lines.Add($"✗ Từ xa {h.RemoteAddress}:"); firstErr = ex.Message; lines.Add(ex.Message); }
        }
        if (ok != null && (_user.Text ?? "").Trim().Length > 0 && !string.IsNullOrEmpty(_pass.Text))
        {
            await SmartHomeServer.LoginAsync(ok.Host, ok.Port, ok.Https, _user.Text!.Trim(), _pass.Text!);
            lines.Add("✓ Tài khoản SmartHome Server đăng nhập được.");
        }
        if (ok == null) throw new Exception(string.Join("\n", lines));
        _ok.Text = string.Join("\n", lines); _ok.IsVisible = true;
    }

    private async Task SaveAsync()
    {
        var h = Read();
        var user = (_user.Text ?? "").Trim();
        var pass = _pass.Text ?? "";
        // Dò http / https (không tới được — vd. đang ở ngoài — vẫn lưu, giữ kiểu cũ).
        if (h.Host.Length > 0) try { h.Https = await SmartHomeServer.DetectHttpsAsync(h.Host, h.Port, h.Https ? "https" : ""); } catch { }
        if (h.HasRemote) try { h.RemoteHttps = await SmartHomeServer.DetectHttpsAsync(h.RemoteHost, h.RemotePort, h.RemoteHttps ? "https" : ""); } catch { }
        // Có tài khoản mới → đăng nhập thử khi tới được máy chủ (sai mật khẩu thì báo ngay, không lưu).
        if (user.Length > 0 && pass.Length > 0)
        {
            HomeEndpoint? ep = null;
            try { ep = await HomeApi.ResolveAsync(h, fresh: true); } catch { }
            if (ep != null) await SmartHomeServer.LoginAsync(ep.Host, ep.Port, ep.Https, user, pass);
        }
        var list = _all.Select(x => x.Id == h.Id ? h : x).ToList();
        if (!list.Any(x => x.Id == h.Id)) list.Add(h);
        var saved = await Cloud.SaveHomesAsync(list);
        var id = saved.FirstOrDefault(x => x.Id == h.Id)?.Id
                 ?? saved.FirstOrDefault(x => x.Name == h.Name && x.Host == h.Host && x.RemoteHost == h.RemoteHost)?.Id ?? h.Id;
        HomeApi.Invalidate(id);
        if (user.Length > 0 && pass.Length > 0) await HomeApi.SetCredAsync(id, user, pass);
        else if (_home != null && await HomeApi.GetCredAsync(_home.Id) is { } old && _home.Id != id) await HomeApi.SetCredAsync(id, old.User, old.Pass);
        HomeApi.CurrentId = id;
        Back();
    }
}
/// <summary>Tài khoản SmartAI: tên hiển thị, liên kết, đổi mật khẩu, cập nhật phiên bản, đăng xuất, xoá tài khoản, chuyển sang đăng nhập bằng IP máy chủ.</summary>
public class AccountPage : ContentPage
{
    private readonly Label _info = new() { TextColor = Colors.White, FontSize = 14, LineHeight = 1.3 };
    private readonly Label _error = Ui.Error();

    public AccountPage()
    {
        Ui.Setup(this);
        ShowInfo(null);

        var nick = Ui.Second("Đổi tên hiển thị");
        nick.Clicked += async (_, _) =>
        {
            var n = await DisplayPromptAsync("Tên hiển thị", "Tên hiện trong app (tối đa 40 ký tự):", "Lưu", "Hủy", maxLength: 40, initialValue: Cloud.Nickname);
            if (n == null) return;
            await Run(async () =>
            {
                if (Cloud.Offline) LocalAccounts.Update(Cloud.Account, a => a.Nickname = n.Trim());
                else await Cloud.CallAsync(HttpMethod.Post, "/api/nickname", new { nickname = n.Trim() }, auth: true);
                Cloud.Nickname = n.Trim(); await LoadAsync();
            });
        };
        var link = Ui.Second("Liên kết số điện thoại / email");
        link.Clicked += (_, _) => App.Show(new VerifyPage("link"));

        // Đổi mật khẩu
        var oldP = Ui.Input(password: true);
        var newP = Ui.Input(password: true);
        var newP2 = Ui.Input(password: true);
        var savePass = Ui.Main("Lưu mật khẩu mới");
        var passErr = Ui.Error();
        var passBox = Ui.Stack(12, Ui.Field("Mật khẩu hiện tại", oldP, Ui.Eye(oldP)), Ui.Field("Mật khẩu mới (8–32 ký tự, chữ + số)", newP, Ui.Eye(newP, newP2)),
            Ui.Field("Nhập lại mật khẩu mới", newP2), passErr, savePass);
        passBox.IsVisible = false;
        var passBtn = Ui.Second("Đổi mật khẩu");
        passBtn.Clicked += (_, _) => passBox.IsVisible = !passBox.IsVisible;
        savePass.Clicked += async (_, _) => await Ui.Busy(savePass, "Đang lưu...", passErr, async () =>
        {
            if (string.IsNullOrEmpty(oldP.Text)) throw new Exception("Nhập mật khẩu hiện tại.");
            if ((newP.Text ?? "").Length < 8) throw new Exception("Mật khẩu mới tối thiểu 8 ký tự, gồm ít nhất hai loại: chữ số, chữ thường, chữ hoa, ký tự đặc biệt.");
            if (newP.Text != newP2.Text) throw new Exception("Hai lần nhập mật khẩu mới không giống nhau.");
            if (Cloud.Offline)
            {
                if (LocalAccounts.PasswordRule(newP.Text) is { } pr) throw new Exception(pr);
                if (!await Task.Run(() => LocalAccounts.Check(Cloud.Account, oldP.Text!))) throw new Exception("Mật khẩu hiện tại không đúng.");
                await Task.Run(() => LocalAccounts.ResetPassword(Cloud.Account, newP.Text!));
                oldP.Text = newP.Text = newP2.Text = "";
                passBox.IsVisible = false;
                await DisplayAlertAsync("Đổi mật khẩu", "Đã đổi mật khẩu.", "OK");
                return;
            }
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

        var update = Ui.Second($"Cập nhật phiên bản (đang dùng {Updater.CurrentVersion})");
        update.Clicked += (_, _) => App.Show(new UpdatePage(() => new AccountPage()));

        var logout = Ui.Second("Đăng xuất");
        logout.Clicked += async (_, _) =>
        {
            if (!await DisplayAlertAsync("Đăng xuất", "Đăng xuất tài khoản SmartAI trên điện thoại này?", "Đăng xuất", "Hủy")) return;
            Cloud.Logout();
            App.Show(new CloudLoginPage());
        };

        var toServer = Ui.Second("Chuyển sang đăng nhập bằng IP máy chủ");
        toServer.Clicked += (_, _) => { Cloud.Mode = "server"; Cloud.ResumeHome = false; App.Show(new ConnectPage()); };

        // Xoá tài khoản
        var delPass = Ui.Input(password: true);
        var delBtn = Ui.Main("Xoá vĩnh viễn tài khoản", Ui.Danger);
        var delErr = Ui.Error();
        var delBox = Ui.Stack(10, Ui.Note("Xoá tài khoản và toàn bộ dữ liệu trên cloud (danh sách nhà, cài đặt). Không thể khôi phục. SmartHome Server ở nhà không bị ảnh hưởng."),
            Ui.Field("Nhập mật khẩu để xác nhận", delPass), delErr, delBtn);
        delBox.IsVisible = false;
        var delToggle = Ui.LinkButton("Xoá tài khoản");
        delToggle.TextColor = Ui.ErrorText;
        delToggle.Clicked += (_, _) => delBox.IsVisible = !delBox.IsVisible;
        delBtn.Clicked += async (_, _) => await Ui.Busy(delBtn, "Đang xoá...", delErr, async () =>
        {
            if (string.IsNullOrEmpty(delPass.Text)) throw new Exception("Nhập mật khẩu.");
            if (!await DisplayAlertAsync("Xoá tài khoản", $"Xoá vĩnh viễn tài khoản {Cloud.Account}?", "Xoá", "Hủy")) return;
            if (Cloud.Offline)
            {
                if (!await Task.Run(() => LocalAccounts.Check(Cloud.Account, delPass.Text!))) throw new Exception("Mật khẩu không đúng.");
                LocalAccounts.Delete(Cloud.Account);
            }
            else await Cloud.CallAsync(HttpMethod.Delete, "/api/account", new { password = delPass.Text }, auth: true);
            Cloud.Logout(); Cloud.Account = ""; Cloud.Nickname = "";
            App.Show(new CloudLoginPage(info: "Đã xoá tài khoản."));
        });

        Content = Ui.Screen(
            Ui.TopBar("Tài khoản", Back),
            Ui.CardOf(Ui.Stack(8, _info, _error)),
            nick, link, passBtn, passBox,
            update,
            logout, toServer, delToggle, delBox);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    protected override bool OnBackButtonPressed() { Back(); return true; }
    private static void Back() => Cloud.ShowMain();

    private async Task Run(Func<Task> work)
    {
        try { _error.IsVisible = false; await work(); }
        catch (CloudException ex) when (ex.Status == 401) { App.Show(new CloudLoginPage(info: "Phiên đăng nhập đã hết hạn — đăng nhập lại.")); }
        catch (Exception ex) { _error.Text = ex.Message; _error.IsVisible = true; }
    }

    private Task LoadAsync() => Run(async () =>
    {
        if (Cloud.Offline)
        {
            var a = LocalAccounts.Get(Cloud.Account);
            if (a == null) { Cloud.Logout(); App.Show(new CloudLoginPage()); return; }
            Cloud.Nickname = a.Nickname;
            ShowInfo(JsonSerializer.SerializeToElement(new { phone = a.Phone, email = a.Email, phoneVerified = true }));
            return;
        }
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
