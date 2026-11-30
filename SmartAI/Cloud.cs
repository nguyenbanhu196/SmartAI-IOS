using System.Net.Http.Json;
using System.Text.Json;

namespace SmartAI;

/// <summary>Lỗi trả về từ SmartAI Cloud (thông báo tiếng Việt lấy từ máy chủ). Captcha = sai / hết hạn mã đồ hoạ.</summary>
public sealed class CloudException(string message, int status, bool captcha = false, bool noOtp = false) : Exception(message)
{
    public int Status { get; } = status;
    public bool Captcha { get; } = captcha;
    public bool NoOtp { get; } = noOtp;
}

/// <summary>Một "nhà" (SmartHome Server) lưu trong tài khoản SmartAI — đồng bộ giữa các điện thoại.</summary>
public sealed class CloudHome
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "local_ip";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 6060;
    public bool Https { get; set; }

    /// <summary>Địa chỉ từ xa (IP Public / tên miền DDNS + cổng NAT) — dùng khi ở ngoài mạng nhà (4G, Wi-Fi khác). Rỗng = không có.</summary>
    public string RemoteHost { get; set; } = "";
    public int RemotePort { get; set; } = 6060;
    public bool RemoteHttps { get; set; }

    public string TypeLabel => Type switch { "public_ip" => "IP Public", "ddns" => "DDNS", _ => "IP Local" };
    public bool UseHttps => ServerConfig.UseHttps(Port, Https);
    public string Address => string.IsNullOrEmpty(Host) ? RemoteAddress : $"{Host}:{Port}";
    public bool HasRemote => !string.IsNullOrWhiteSpace(RemoteHost);
    public string RemoteAddress => HasRemote ? $"{RemoteHost}:{RemotePort}" : "";
}

/// <summary>
/// Chế độ đăng nhập của app + máy khách SmartAI Cloud (máy chủ tài khoản, xem src/SmartAI.Cloud).
///   Mode "server": Tài khoản + Mật khẩu + IP máy chủ + Port (ConnectPage) — app tự đăng nhập Server.
///   Mode "cloud":  đăng nhập tài khoản SmartAI (số điện thoại / email) → "Nhà của tôi" (danh sách lưu trên cloud) → chọn nhà.
/// </summary>
public static class Cloud
{
    /// <summary>
    /// Địa chỉ SmartAI Cloud (máy chủ tài khoản, src/SmartAI.Cloud) GẮN SẴN trong app — người dùng KHÔNG phải nhập (như SuperVMS).
    /// Người phát hành điền tên miền SmartAI Cloud thật (vd. "https://cloud.ten-mien-cua-ban.vn") trước khi build,
    /// hoặc truyền lúc build: dotnet publish ... -p:SmartAICloudUrl=https://cloud.ten-mien-cua-ban.vn (ưu tiên hơn hằng số này).
    /// Để trống (mặc định) = không dùng máy chủ tài khoản: tài khoản số điện thoại / email lưu trên điện thoại (Offline, như SuperVMS).
    /// </summary>
    public const string DefaultCloudUrl = "";

    /// <summary>Thông báo khi app chưa được gắn địa chỉ SmartAI Cloud.</summary>
    public const string NotReadyMessage = "Dịch vụ tài khoản SmartAI chưa sẵn sàng — vui lòng đăng nhập bằng IP máy chủ.";

    /// <summary>
    /// Không gắn SmartAI Cloud (mặc định) → giống SuperVMS: tài khoản số điện thoại / email lưu NGAY TRÊN ĐIỆN THOẠI,
    /// đăng ký dùng ngay, không cần mã đồ hoạ / mã OTP. "Nhà của tôi" cũng lưu trên điện thoại (xem LocalAccounts).
    /// </summary>
    public static bool Offline => !UrlConfigured;

    public static string Mode { get => Preferences.Get("app_mode", "server"); set => Preferences.Set("app_mode", value); }
    public static bool IsCloudMode => Mode == "cloud";
    /// <summary>Địa chỉ dùng thật: -p:SmartAICloudUrl (BuildConfig, sinh lúc build) hoặc DefaultCloudUrl.</summary>
    public static string Url => (string.IsNullOrWhiteSpace(BuildConfig.CloudUrl) ? DefaultCloudUrl : BuildConfig.CloudUrl).Trim().TrimEnd('/');
    public static string Token { get => Preferences.Get("cloud_token", ""); set => Preferences.Set("cloud_token", value); }
    public static string Account { get => Preferences.Get("cloud_account", ""); set => Preferences.Set("cloud_account", value); }
    public static string Nickname { get => Preferences.Get("cloud_nickname", ""); set => Preferences.Set("cloud_nickname", value); }
    /// <summary>Mở lại thẳng nhà đang xem khi khởi động app (bỏ khi quay về danh sách).</summary>
    public static bool ResumeHome { get => Preferences.Get("cloud_resume", false); set => Preferences.Set("cloud_resume", value); }
    public static bool LoggedIn => !string.IsNullOrEmpty(Token);
    public static string DisplayName => string.IsNullOrWhiteSpace(Nickname) ? Account : $"{Nickname} ({Account})";

    /// <summary>App đã được gắn địa chỉ SmartAI Cloud hợp lệ (http/https).</summary>
    public static bool UrlConfigured =>
        Uri.TryCreate(Url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") && !string.IsNullOrEmpty(u.Host);

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    /// <summary>Gọi API SmartAI Cloud. Lỗi → CloudException (Status 0 = không kết nối được).</summary>
    public static async Task<JsonElement> CallAsync(HttpMethod method, string path, object? body = null, bool auth = false)
    {
        if (!UrlConfigured) throw new CloudException(NotReadyMessage, 0);
        using var req = new HttpRequestMessage(method, Url + path);
        if (body != null) req.Content = JsonContent.Create(body, options: J);
        if (auth) req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
        HttpResponseMessage resp;
        try { resp = await Http.SendAsync(req); }
        catch (TaskCanceledException) { throw new CloudException("Dịch vụ tài khoản SmartAI không trả lời — kiểm tra kết nối mạng rồi thử lại.", 0); }
        catch (HttpRequestException ex) { throw new CloudException($"Không kết nối được dịch vụ tài khoản SmartAI — kiểm tra kết nối mạng (Wi-Fi / 4G).\n({ex.Message})", 0); }
        using (resp)
        {
            var text = await resp.Content.ReadAsStringAsync();
            JsonElement el = default;
            try { el = JsonDocument.Parse(text).RootElement.Clone(); } catch { }
            if (resp.IsSuccessStatusCode) return el;
            int code = (int)resp.StatusCode;
            string msg = Str(el, "error") ?? $"SmartAI Cloud trả lỗi {code}.";
            if (code == 401 && auth) Logout();
            throw new CloudException(msg, code, Bool(el, "captcha"), Bool(el, "noOtp"));
        }
    }

    public static string? Str(JsonElement e, string k) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    public static bool Bool(JsonElement e, string k) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
    public static int Int(JsonElement e, string k, int def = 0) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.TryGetInt32(out var i) ? i : def;

    public static void SaveUser(JsonElement user)
    {
        Account = Str(user, "account") ?? Account;
        Nickname = Str(user, "nickname") ?? "";
    }

    public static void Logout()
    {
        Token = ""; ResumeHome = false; HomeApi.Reset();
        Preferences.Remove("cloud_homes");
    }

    // ---------------------------------------------------------------- Nhà của tôi (bản sao trên điện thoại để mở khi mất mạng)
    public static List<CloudHome> CachedHomes
    {
        get
        {
            try { return JsonSerializer.Deserialize<List<CloudHome>>(Preferences.Get("cloud_homes", "[]"), J) ?? new(); }
            catch { return new(); }
        }
        set => Preferences.Set("cloud_homes", JsonSerializer.Serialize(value, J));
    }

    static List<CloudHome> ParseHomes(JsonElement el) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty("homes", out var h) ? h.Deserialize<List<CloudHome>>(J) ?? new() : new();

    public static async Task<List<CloudHome>> GetHomesAsync()
    {
        if (Offline) return CachedHomes = LocalAccounts.GetHomes(Account);
        var list = ParseHomes(await CallAsync(HttpMethod.Get, "/api/homes", auth: true));
        CachedHomes = list;
        return list;
    }

    public static async Task<List<CloudHome>> SaveHomesAsync(List<CloudHome> homes)
    {
        if (Offline) return CachedHomes = LocalAccounts.SaveHomes(Account, homes);
        var list = ParseHomes(await CallAsync(HttpMethod.Put, "/api/homes", new { homes }, auth: true));
        CachedHomes = list;
        return list;
    }

    /// <summary>
    /// Mở giao diện ĐẦY ĐỦ của SmartHome AI Server (giống phần mềm Client) cho một nhà — từ trang Cài đặt của giao diện SmartAI Home.
    /// Đã lưu tài khoản Server cho nhà → vào thẳng (không phải đăng nhập lại trên web).
    /// </summary>
    public static async Task OpenFullAsync(CloudHome h)
    {
        var ep = await HomeApi.ResolveAsync(h);
        ServerConfig.Type = h.Type; ServerConfig.Host = ep.Host; ServerConfig.Port = ep.Port; ServerConfig.Https = ep.Https;
        try { ServerSession.Pending = await HomeApi.SessionAsync(h); } catch { ServerSession.Pending = null; }
        ResumeHome = false;
        App.Show(new WebPage());
    }

    /// <summary>Màn hình chính khi đăng nhập bằng số điện thoại / email: giao diện SmartAI Home (điều khiển nhà, năng lượng, điện mặt trời).</summary>
    public static void ShowMain() => App.Show(new HomeAppPage());

    /// <summary>Trang đầu tiên khi mở app.</summary>
    public static Page StartPage()
    {
        if (IsCloudMode)
        {
            if (!LoggedIn) return new CloudLoginPage();
            return new HomeAppPage();
        }
        // "Ghi nhớ" + chưa Đăng xuất → tự đăng nhập lại (lấy phiên mới) rồi mở giao diện.
        if (ServerConfig.AutoLogin && ServerConfig.Remember && ServerConfig.IsConfigured && ServerConfig.User.Length > 0) return new ConnectPage(autoLogin: true);
        return ServerConfig.IsConfigured ? new WebPage() : new ConnectPage();
    }

    /// <summary>Từ giao diện web quay về: danh sách nhà (chế độ tài khoản) hoặc màn hình đăng nhập máy chủ.</summary>
    public static void BackToStart()
    {
        if (IsCloudMode && LoggedIn) { ResumeHome = false; ShowMain(); }
        else if (IsCloudMode) App.Show(new CloudLoginPage());
        else App.Show(new ConnectPage());
    }
}
