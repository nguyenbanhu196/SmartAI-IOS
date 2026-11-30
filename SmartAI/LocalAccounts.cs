using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SmartAI;

/// <summary>
/// Tài khoản số điện thoại / email LƯU TRÊN ĐIỆN THOẠI (giống SuperVMS khi không có máy chủ tài khoản):
/// đăng ký dùng ngay, không mã đồ hoạ / OTP; mật khẩu chỉ lưu dạng băm PBKDF2-SHA256 + salt riêng.
/// Danh sách "Nhà của tôi" lưu theo từng tài khoản. Dùng khi app chưa gắn SmartAI Cloud (Cloud.Offline).
/// </summary>
public static partial class LocalAccounts
{
    public sealed class Acc
    {
        public string Salt { get; set; } = "";
        public string Hash { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public long Created { get; set; }
    }

    static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);
    const int Iterations = 100_000;

    static Dictionary<string, Acc> All
    {
        get
        {
            try { return JsonSerializer.Deserialize<Dictionary<string, Acc>>(Preferences.Get("local_accounts", "{}"), J) ?? new(); }
            catch { return new(); }
        }
        set => Preferences.Set("local_accounts", JsonSerializer.Serialize(value, J));
    }

    [GeneratedRegex(@"^0\d{9}$")] private static partial Regex PhoneRe();
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[a-zA-Z]{2,}$")] private static partial Regex EmailRe();

    /// <summary>Chuẩn hoá: email viết thường; số điện thoại bỏ khoảng trắng / dấu chấm, +84 → 0.</summary>
    public static string Normalize(string acc)
    {
        acc = (acc ?? "").Trim();
        if (acc.Contains('@')) return acc.ToLowerInvariant();
        acc = Regex.Replace(acc, @"[\s.\-()]", "");
        if (acc.StartsWith("+84")) acc = "0" + acc[3..];
        else if (acc.StartsWith("84") && acc.Length == 11) acc = "0" + acc[2..];
        return acc;
    }

    /// <summary>Kiểm tra định dạng; trả về thông báo lỗi hoặc null.</summary>
    public static string? Validate(string acc, bool email)
    {
        if (email) return EmailRe().IsMatch(acc) ? null : "Email không hợp lệ.";
        return PhoneRe().IsMatch(acc) ? null : "Số điện thoại Việt Nam gồm 10 số (vd. 0912 345 678).";
    }

    /// <summary>Mật khẩu 8–32 ký tự, ít nhất hai loại: chữ số, chữ thường, chữ hoa, ký tự đặc biệt.</summary>
    public static string? PasswordRule(string? p)
    {
        p ??= "";
        int kinds = (p.Any(char.IsDigit) ? 1 : 0) + (p.Any(char.IsLower) ? 1 : 0) + (p.Any(char.IsUpper) ? 1 : 0) + (p.Any(c => !char.IsLetterOrDigit(c)) ? 1 : 0);
        return p.Length is < 8 or > 32 || kinds < 2 ? "Mật khẩu 8–32 ký tự, gồm ít nhất hai loại: chữ số, chữ thường, chữ hoa, ký tự đặc biệt." : null;
    }

    static string HashOf(string pass, string salt) =>
        Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pass), Convert.FromHexString(salt), Iterations, HashAlgorithmName.SHA256, 32));

    public static bool Exists(string acc) => All.ContainsKey(acc);
    public static Acc? Get(string acc) => All.TryGetValue(acc, out var a) ? a : null;

    public static void Register(string acc, string pass)
    {
        var all = All;
        if (all.ContainsKey(acc)) throw new Exception($"“{acc}” đã đăng ký trên điện thoại này — đăng nhập hoặc dùng “Quên mật khẩu”.");
        var a = new Acc { Created = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        if (acc.Contains('@')) a.Email = acc; else a.Phone = acc;
        SetPass(a, pass);
        all[acc] = a;
        All = all;
    }

    public static bool Check(string acc, string pass)
    {
        var a = Get(acc);
        return a != null && CryptographicOperations.FixedTimeEquals(Convert.FromHexString(a.Hash), Convert.FromHexString(HashOf(pass, a.Salt)));
    }

    static void SetPass(Acc a, string pass)
    {
        a.Salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        a.Hash = HashOf(pass, a.Salt);
    }

    public static void ResetPassword(string acc, string pass)
    {
        var all = All;
        if (!all.TryGetValue(acc, out var a)) throw new Exception("Tài khoản chưa đăng ký trên điện thoại này.");
        SetPass(a, pass);
        All = all;
    }

    public static void Update(string acc, Action<Acc> change)
    {
        var all = All;
        if (!all.TryGetValue(acc, out var a)) throw new Exception("Tài khoản không còn trên điện thoại này — đăng nhập lại.");
        change(a);
        All = all;
    }

    public static void Delete(string acc)
    {
        var all = All;
        all.Remove(acc);
        All = all;
        Preferences.Remove(HomesKey(acc));
    }

    // ---------------------------------------------------------------- Nhà của tôi (theo tài khoản)
    static string HomesKey(string acc) => "local_homes_" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(acc)))[..16];

    public static List<CloudHome> GetHomes(string acc)
    {
        try { return JsonSerializer.Deserialize<List<CloudHome>>(Preferences.Get(HomesKey(acc), "[]"), J) ?? new(); }
        catch { return new(); }
    }

    public static List<CloudHome> SaveHomes(string acc, List<CloudHome> homes)
    {
        foreach (var h in homes.Where(h => string.IsNullOrEmpty(h.Id))) h.Id = Guid.NewGuid().ToString("N")[..12];
        Preferences.Set(HomesKey(acc), JsonSerializer.Serialize(homes, J));
        return homes;
    }
}
