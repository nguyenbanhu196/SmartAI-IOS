using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace SmartAI;

/// <summary>Địa chỉ đang dùng để tới SmartHome Server của một nhà (trong nhà = IP LAN, từ xa = IP Public / DDNS).</summary>
public sealed record HomeEndpoint(string Host, int Port, bool Https, bool Remote)
{
    public string Url => SmartHomeServer.Base(Host, Port, Https);
}

/// <summary>Nhà chưa lưu tài khoản SmartHome Server → giao diện mời đăng nhập Server một lần.</summary>
public sealed class HomeNeedLoginException(string message) : Exception(message);

/// <summary>
/// Kết nối từ app tới SmartHome AI Server của "nhà" đang chọn (chế độ tài khoản số điện thoại / email):
///  • Tự chọn địa chỉ: thử IP trong nhà (LAN) trước, không được thì địa chỉ từ xa (IP Public / DDNS + cổng NAT) — dùng được cả Wi-Fi nhà lẫn 4G.
///  • Tự đăng nhập bằng tài khoản Server đã lưu cho nhà (SecureStorage — Keystore / Keychain), hết phiên thì đăng nhập lại.
///  • Gọi API cho giao diện SmartAI Home (Resources/Raw/home) qua cầu nối NativeBridge.
/// </summary>
public static class HomeApi
{
    private static readonly Dictionary<string, (HomeEndpoint Ep, DateTime At)> Endpoints = new();
    private static readonly Dictionary<string, (string Token, string UserJson)> Sessions = new();
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static string CurrentId { get => Preferences.Get("home_current", ""); set => Preferences.Set("home_current", value); }

    /// <summary>Nhà đang xem (đã chọn, hoặc nhà đầu tiên trong danh sách).</summary>
    public static CloudHome? Current
    {
        get
        {
            var list = Cloud.CachedHomes;
            return list.FirstOrDefault(h => h.Id == CurrentId) ?? list.FirstOrDefault();
        }
    }

    public static void Reset() { lock (Endpoints) Endpoints.Clear(); lock (Sessions) Sessions.Clear(); }

    // ------------------------------------------------------------------ Tài khoản SmartHome Server của từng nhà
    private sealed class Cred { public string User { get; set; } = ""; public string Pass { get; set; } = ""; }

    private static string CredKey(string homeId) => "home_cred_" + homeId;

    public static async Task<(string User, string Pass)?> GetCredAsync(string homeId)
    {
        try
        {
            var s = await SecureStorage.Default.GetAsync(CredKey(homeId));
            var c = s == null ? null : JsonSerializer.Deserialize<Cred>(s);
            return c == null || c.User.Length == 0 ? null : (c.User, c.Pass);
        }
        catch { return null; }
    }

    public static async Task SetCredAsync(string homeId, string user, string pass)
    {
        try { await SecureStorage.Default.SetAsync(CredKey(homeId), JsonSerializer.Serialize(new Cred { User = user, Pass = pass })); } catch { /* máy không có Keystore */ }
        lock (Sessions) Sessions.Remove(homeId);
    }

    /// <summary>Xoá bộ nhớ đệm địa chỉ / phiên của nhà (sau khi sửa nhà) — giữ tài khoản đã lưu.</summary>
    public static void Invalidate(string homeId)
    {
        lock (Sessions) Sessions.Remove(homeId);
        lock (Endpoints) Endpoints.Remove(homeId);
    }

    public static void Forget(string homeId)
    {
        try { SecureStorage.Default.Remove(CredKey(homeId)); } catch { }
        lock (Sessions) Sessions.Remove(homeId);
        lock (Endpoints) Endpoints.Remove(homeId);
    }

    // ------------------------------------------------------------------ Chọn địa chỉ
    /// <summary>Địa chỉ tới được máy chủ của nhà: IP trong nhà trước (chờ ngắn nếu có địa chỉ từ xa), rồi IP Public / DDNS.</summary>
    public static async Task<HomeEndpoint> ResolveAsync(CloudHome h, bool fresh = false)
    {
        lock (Endpoints)
            if (!fresh && Endpoints.TryGetValue(h.Id, out var c) && DateTime.UtcNow - c.At < TimeSpan.FromMinutes(3)) return c.Ep;

        var cands = new List<HomeEndpoint>();
        if (!string.IsNullOrWhiteSpace(h.Host)) cands.Add(new HomeEndpoint(h.Host, h.Port, h.UseHttps, false));
        if (h.HasRemote) cands.Add(new HomeEndpoint(h.RemoteHost.Trim(), h.RemotePort, ServerConfig.UseHttps(h.RemotePort, h.RemoteHttps), true));
        if (cands.Count == 0) throw new Exception("Nhà này chưa có địa chỉ máy chủ — vào Cài đặt → Nhà của tôi để nhập.");

        Exception? last = null;
        foreach (var e in cands)
        {
            var quick = !e.Remote && cands.Count > 1;   // có địa chỉ từ xa → IP LAN chỉ chờ ngắn
            var r = await SmartHomeServer.ProbeAsync(e.Host, e.Port, e.Https, quick ? 3 : SmartHomeServer.IsPrivateHost(e.Host) ? 6 : 12);
            if (r == 1) return Remember(h.Id, e);
            if (quick && r == -1) { last = new Exception(await SmartHomeServer.UnreachableAsync(e.Host, e.Port)); continue; }
            try { return Remember(h.Id, e with { Https = await SmartHomeServer.DetectHttpsAsync(e.Host, e.Port) }); }
            catch (Exception ex) { last = ex; }
        }
        throw last ?? new Exception(SmartHomeServer.UnreachableText);
    }

    private static HomeEndpoint Remember(string id, HomeEndpoint e)
    {
        lock (Endpoints) Endpoints[id] = (e, DateTime.UtcNow);
        return e;
    }

    /// <summary>Phiên đăng nhập SmartHome Server của nhà (token + user JSON) — đăng nhập bằng tài khoản đã lưu.</summary>
    public static async Task<(string Token, string UserJson)> SessionAsync(CloudHome h, bool fresh = false)
    {
        lock (Sessions) if (!fresh && Sessions.TryGetValue(h.Id, out var s)) return s;
        var cred = await GetCredAsync(h.Id) ?? throw new HomeNeedLoginException("Chưa lưu tài khoản SmartHome Server cho nhà này.");
        var ep = await ResolveAsync(h);
        var r = await SmartHomeServer.LoginAsync(ep.Host, ep.Port, ep.Https, cred.User, cred.Pass);
        lock (Sessions) Sessions[h.Id] = r;
        return r;
    }

    /// <summary>Gọi API của SmartHome Server cho nhà đang chọn. Trả về (mã HTTP, nội dung). Lỗi kết nối → ngoại lệ có thông báo.</summary>
    public static async Task<(int Status, string Body)> CallAsync(string method, string path, string? body, int timeoutSeconds = 30, byte[]? raw = null, string? contentType = null)
    {
        var h = Current ?? throw new Exception("Chưa có nhà nào — thêm nhà trong Cài đặt.");
        if (!path.StartsWith("/api/", StringComparison.Ordinal)) throw new Exception("Đường dẫn API không hợp lệ.");
        await Gate.WaitAsync();
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var (token, _) = await SessionAsync(h, fresh: attempt > 0);
                var ep = await ResolveAsync(h, fresh: attempt > 0);
                using var http = SmartHomeServer.Client(ep.Host, ep.Https, timeoutSeconds);
                using var req = new HttpRequestMessage(new HttpMethod(method.ToUpperInvariant()), ep.Url + path);
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                req.Headers.TryAddWithoutValidation("Accept", "application/json");
                if (raw != null) { req.Content = new ByteArrayContent(raw); req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType ?? "application/octet-stream"); }
                else if (body != null) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
                HttpResponseMessage resp;
                try { resp = await http.SendAsync(req); }
                catch (Exception) when (attempt == 0)
                {
                    // Đổi mạng (Wi-Fi ⇄ 4G): dò lại địa chỉ rồi thử lần nữa.
                    lock (Endpoints) Endpoints.Remove(h.Id);
                    continue;
                }
                catch (TaskCanceledException) { throw new Exception($"Máy chủ {ep.Host}:{ep.Port} phản hồi quá lâu."); }
                catch (HttpRequestException) { throw new Exception(await SmartHomeServer.UnreachableAsync(ep.Host, ep.Port)); }
                using (resp)
                {
                    var text = await resp.Content.ReadAsStringAsync();
                    if ((int)resp.StatusCode == 401 && attempt == 0) { lock (Sessions) Sessions.Remove(h.Id); continue; }
                    return ((int)resp.StatusCode, text);
                }
            }
        }
        finally { Gate.Release(); }
    }

    // ------------------------------------------------------------------ Tìm máy chủ trong mạng Wi-Fi
    public sealed record FoundServer(string Ip, int Port, string Version);

    /// <summary>Dò các IP cùng mạng Wi-Fi (x.x.x.1–254) xem máy nào là SmartHome AI Server (cổng mặc định 6060).</summary>
    public static async Task<List<FoundServer>> ScanLanAsync(int port, Action<int>? progress = null, CancellationToken ct = default)
    {
        var prefixes = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var a in ni.GetIPProperties().UnicastAddresses)
                {
                    if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var b = a.Address.GetAddressBytes();
                    var lan = b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
                    var p = $"{b[0]}.{b[1]}.{b[2]}.";
                    if (lan && !prefixes.Contains(p)) prefixes.Add(p);
                }
            }
        }
        catch { /* một số máy không cho đọc danh sách mạng */ }
        if (prefixes.Count == 0) throw new Exception("Không đọc được mạng Wi-Fi của điện thoại — hãy bật Wi-Fi nhà rồi thử lại, hoặc nhập IP máy chủ.");

        var found = new List<FoundServer>();
        var done = 0;
        var total = prefixes.Take(2).Count() * 254;
        using var sem = new SemaphoreSlim(48);
        var tasks = prefixes.Take(2).SelectMany(p => Enumerable.Range(1, 254).Select(async i =>
        {
            await sem.WaitAsync(ct);
            try
            {
                var ip = p + i;
                using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(1500) };
                var text = await http.GetStringAsync($"http://{ip}:{port}/api/public/ping", ct);
                if (text.Contains("SmartHome"))
                {
                    string ver = "";
                    try { ver = JsonDocument.Parse(text).RootElement.GetProperty("version").GetString() ?? ""; } catch { }
                    lock (found) found.Add(new FoundServer(ip, port, ver));
                }
            }
            catch { /* không phải máy chủ */ }
            finally
            {
                sem.Release();
                var d = Interlocked.Increment(ref done);
                if (d % 16 == 0) progress?.Invoke(d * 100 / total);
            }
        }));
        await Task.WhenAll(tasks);
        return found.OrderBy(f => f.Ip, StringComparer.Ordinal).ToList();
    }
}
