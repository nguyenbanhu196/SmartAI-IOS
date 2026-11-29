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
    public int Port { get; set; } = 5090;
    public bool Https { get; set; }

    public string TypeLabel => Type switch { "public_ip" => "IP Public", "ddns" => "DDNS", _ => "IP Local" };
    public bool UseHttps => ServerConfig.UseHttps(Port, Https);
    public string Address => $"{Host}:{Port}";
}

/// <summary>
/// Chế độ đăng nhập của app + máy khách SmartAI Cloud (máy chủ tài khoản, xem src/SmartAI.Cloud).
///   Mode "server": nhập IP Local / IP Public / DDNS + Port như trước (ConnectPage).
///   Mode "cloud":  đăng nhập tài khoản SmartAI (số điện thoại / email) → "Nhà của tôi" (danh sách lưu trên cloud) → chọn nhà.
/// </summary>
public static class Cloud
{
    /// <summary>Địa chỉ mẫu — người dùng phải sửa thành địa chỉ SmartAI Cloud thật (do quản trị cung cấp).</summary>
    public const string DefaultUrl = "https://cloud.example.com";

    public static string Mode { get => Preferences.Get("app_mode", "server"); set => Preferences.Set("app_mode", value); }
    public static bool IsCloudMode => Mode == "cloud";
    public static string Url { get => Preferences.Get("cloud_url", DefaultUrl); set => Preferences.Set("cloud_url", value); }
    public static string Token { get => Preferences.Get("cloud_token", ""); set => Preferences.Set("cloud_token", value); }
    public static string Account { get => Preferences.Get("cloud_account", ""); set => Preferences.Set("cloud_account", value); }
    public static string Nickname { get => Preferences.Get("cloud_nickname", ""); set => Preferences.Set("cloud_nickname", value); }
    /// <summary>Mở lại thẳng nhà đang xem khi khởi động app (bỏ khi quay về danh sách).</summary>
    public static bool ResumeHome { get => Preferences.Get("cloud_resume", false); set => Preferences.Set("cloud_resume", value); }
    public static bool LoggedIn => !string.IsNullOrEmpty(Token);
    public static string DisplayName => string.IsNullOrWhiteSpace(Nickname) ? Account : $"{Nickname} ({Account})";

    /// <summary>Địa chỉ hợp lệ (http/https) và không còn là địa chỉ mẫu.</summary>
    public static bool UrlConfigured =>
        Uri.TryCreate(Url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") &&
        !u.Host.Equals(new Uri(DefaultUrl).Host, StringComparison.OrdinalIgnoreCase);

    /// <summary>Chuẩn hoá địa chỉ người dùng nhập: thêm https:// nếu thiếu, bỏ "/" cuối. null nếu không hợp lệ.</summary>
    public static string? CleanUrl(string input)
    {
        var s = (input ?? "").Trim().TrimEnd('/');
        if (s.Length == 0) return null;
        if (!s.Contains("://")) s = "https://" + s;
        return Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") && !string.IsNullOrEmpty(u.Host)
            ? $"{u.Scheme}://{u.Authority}{u.AbsolutePath.TrimEnd('/')}" : null;
    }

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    /// <summary>Gọi API SmartAI Cloud. Lỗi → CloudException (Status 0 = không kết nối được).</summary>
    public static async Task<JsonElement> CallAsync(HttpMethod method, string path, object? body = null, bool auth = false)
    {
        if (!UrlConfigured) throw new CloudException("Chưa nhập “Địa chỉ SmartAI Cloud” — bấm ⚙ ở cuối màn hình để nhập địa chỉ do quản trị cung cấp.", 0);
        using var req = new HttpRequestMessage(method, Url.TrimEnd('/') + path);
        if (body != null) req.Content = JsonContent.Create(body, options: J);
        if (auth) req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
        HttpResponseMessage resp;
        try { resp = await Http.SendAsync(req); }
        catch (TaskCanceledException) { throw new CloudException("SmartAI Cloud không trả lời — kiểm tra kết nối mạng và địa chỉ SmartAI Cloud.", 0); }
        catch (HttpRequestException ex) { throw new CloudException($"Không kết nối được SmartAI Cloud ({Url}). Kiểm tra mạng / địa chỉ.\n({ex.Message})", 0); }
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
        Token = ""; ResumeHome = false;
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
        var list = ParseHomes(await CallAsync(HttpMethod.Get, "/api/homes", auth: true));
        CachedHomes = list;
        return list;
    }

    public static async Task<List<CloudHome>> SaveHomesAsync(List<CloudHome> homes)
    {
        var list = ParseHomes(await CallAsync(HttpMethod.Put, "/api/homes", new { homes }, auth: true));
        CachedHomes = list;
        return list;
    }

    /// <summary>Mở giao diện SmartHome AI của một nhà (đăng nhập tài khoản của SmartHome Server trên trang web như trước).</summary>
    public static void OpenHome(CloudHome h)
    {
        ServerConfig.Type = h.Type; ServerConfig.Host = h.Host; ServerConfig.Port = h.Port; ServerConfig.Https = h.UseHttps;
        ResumeHome = true;
        App.Show(new WebPage());
    }

    /// <summary>Trang đầu tiên khi mở app.</summary>
    public static Page StartPage()
    {
        if (IsCloudMode)
        {
            if (!LoggedIn) return new CloudLoginPage();
            return ResumeHome && ServerConfig.IsConfigured ? new WebPage() : new HomesPage();
        }
        return ServerConfig.IsConfigured ? new WebPage() : new ConnectPage();
    }

    /// <summary>Từ giao diện web quay về: danh sách nhà (chế độ tài khoản) hoặc màn hình nhập Server.</summary>
    public static void BackToStart()
    {
        if (IsCloudMode && LoggedIn) { ResumeHome = false; App.Show(new HomesPage()); }
        else if (IsCloudMode) App.Show(new CloudLoginPage());
        else App.Show(new ConnectPage());
    }
}
