using System.Text.Json;
using System.Text.RegularExpressions;

namespace SmartAI;

/// <summary>Bản phát hành mới nhất trên GitHub.</summary>
public sealed class ReleaseInfo
{
    public string Tag { get; init; } = "";
    public string Version => Tag.TrimStart('v', 'V');
    public string Notes { get; init; } = "";
    public string PageUrl { get; init; } = "";
    /// <summary>Android: file SmartAI_v*.apk đính kèm. iOS: file .ipa (nếu có).</summary>
    public string AssetUrl { get; init; } = "";
    public string AssetName { get; init; } = "";
    public long AssetSize { get; init; }
}

/// <summary>
/// Cập nhật online qua GitHub Releases: GET https://api.github.com/repos/{repo}/releases/latest, so tag "vX.Y.Z" với phiên bản đang chạy.
///   Android: repo AndroidRepo, Release đính kèm "SmartAI_vX.Y.Z.apk" → tải về bộ nhớ đệm của app → mở trình cài đặt Android
///            (người dùng bấm "Cập nhật"; APK mới phải ký cùng khoá với bản đang cài).
///   iOS:     repo IosRepo — app không tự cài được: hiện thông tin bản mới + mở trang Release (cài lại bằng Sideloadly / AltStore,
///            hoặc qua TestFlight / App Store khi app đã ký phát hành).
/// Phát hành bản mới: tăng ApplicationDisplayVersion / ApplicationVersion trong SmartAI.csproj → build → tạo Release tag vX.Y.Z.
/// </summary>
public static class Updater
{
    public const string AndroidRepo = "nguyenbanhu196/SmartAI";
    public const string IosRepo = "nguyenbanhu196/SmartAI-IOS";

    public static string Repo => DeviceInfo.Current.Platform == DevicePlatform.iOS ? IosRepo : AndroidRepo;
    public static string CurrentVersion
    {
        get { try { return AppInfo.Current.VersionString; } catch { return MauiProgram.AppVersion; } }
    }

    static readonly HttpClient Http = CreateClient();
    static HttpClient CreateClient()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("SmartAI-App");
        return h;
    }

    static int[] Parts(string v) => Regex.Replace(v ?? "", "^[vV]", "").Split('.', '-', '+').Select(x => int.TryParse(x, out var n) ? n : 0).ToArray();

    /// <summary>a mới hơn b (so từng phần số: 1.10.0 > 1.9.3).</summary>
    public static bool IsNewer(string a, string b)
    {
        var x = Parts(a); var y = Parts(b);
        for (int i = 0; i < 4; i++)
        {
            int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
            if (p != q) return p > q;
        }
        return false;
    }

    /// <summary>Lấy bản phát hành mới nhất. Lỗi (chưa có bản, mất mạng, giới hạn GitHub) → ngoại lệ có thông báo tiếng Việt.</summary>
    public static async Task<ReleaseInfo> CheckAsync()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repo}/releases/latest");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        HttpResponseMessage resp;
        try { resp = await Http.SendAsync(req); }
        catch (TaskCanceledException) { throw new Exception("Máy chủ cập nhật phản hồi quá lâu — thử lại sau."); }
        catch (HttpRequestException) { throw new Exception("Không có kết nối Internet — kiểm tra Wi-Fi / 4G rồi thử lại."); }
        using (resp)
        {
            var code = (int)resp.StatusCode;
            if (code == 404) throw new Exception("Chưa có bản phát hành nào trên máy chủ cập nhật.");
            if (code is 403 or 429)
                throw new Exception("Máy chủ cập nhật đang giới hạn số lần kiểm tra — vui lòng thử lại sau ít phút.");
            if (!resp.IsSuccessStatusCode) throw new Exception($"Không kiểm tra được bản mới (máy chủ cập nhật lỗi {code}).");
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var j = doc.RootElement;
            string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

            var assets = j.TryGetProperty("assets", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().ToList() : new List<JsonElement>();
            JsonElement? Find(string pattern) => assets.Cast<JsonElement?>().FirstOrDefault(x => Regex.IsMatch(S(x!.Value, "name"), pattern, RegexOptions.IgnoreCase));
            var asset = DeviceInfo.Current.Platform == DevicePlatform.iOS
                ? Find(@"^SmartAI.*\.ipa$") ?? Find(@"\.ipa$")
                : Find(@"^SmartAI_v.*\.apk$") ?? Find(@"^SmartAI.*\.apk$") ?? Find(@"\.apk$");
            return new ReleaseInfo
            {
                Tag = S(j, "tag_name"),
                Notes = S(j, "body").Trim(),
                PageUrl = S(j, "html_url") is { Length: > 0 } u ? u : $"https://github.com/{Repo}/releases/latest",
                AssetUrl = asset is { } x ? S(x, "browser_download_url") : "",
                AssetName = asset is { } y ? S(y, "name") : "",
                AssetSize = asset is { } z && z.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var n) ? n : 0,
            };
        }
    }

    public static bool HasUpdate(ReleaseInfo r) => r.Tag.Length > 0 && IsNewer(r.Tag, CurrentVersion);

    /// <summary>Mở app: kiểm tra ngầm tối đa 1 lần / ngày; có bản mới → hỏi người dùng. Mọi lỗi bỏ qua im lặng.</summary>
    public static async Task AutoCheckAsync()
    {
        try
        {
            var last = Preferences.Get("upd_last_check", 0L);
            if (DateTime.UtcNow.Ticks - last < TimeSpan.FromDays(1).Ticks) return;
            var r = await CheckAsync();
            Preferences.Set("upd_last_check", DateTime.UtcNow.Ticks);
            if (!HasUpdate(r)) return;
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var page = App.CurrentPage;
                if (page == null || page is UpdatePage) return;
                if (await page.DisplayAlertAsync("Có phiên bản mới",
                        $"SmartAI {r.Version} đã có (bạn đang dùng {CurrentVersion}). Cập nhật ngay?", "Cập nhật", "Để sau"))
                    App.Show(new UpdatePage(() => page, r));
            });
        }
        catch { /* mất mạng / chưa có bản phát hành — thử lại lần mở app sau */ }
    }

    static string Mb(long n) => (n / 1048576.0).ToString("0.0") + " MB";
    public static string Size(long n) => n > 0 ? Mb(n) : "";

#if ANDROID
    static string UpdateDir => Path.Combine(FileSystem.CacheDirectory, "updates");

    /// <summary>Tải file .apk về bộ nhớ đệm của app (thư mục updates/ — khai báo trong Resources/xml/file_paths.xml).</summary>
    public static async Task<string> DownloadAsync(ReleaseInfo r, IProgress<(long got, long total)> progress, CancellationToken ct = default)
    {
        Directory.CreateDirectory(UpdateDir);
        foreach (var old in Directory.GetFiles(UpdateDir, "*.apk")) { try { File.Delete(old); } catch { } }
        var name = Regex.Replace(r.AssetName.Length > 0 ? r.AssetName : $"SmartAI_v{r.Version}.apk", @"[^\w.\-]", "_");
        var path = Path.Combine(UpdateDir, name);
        var tmp = path + ".part";
        using var dl = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        dl.DefaultRequestHeaders.UserAgent.ParseAdd("SmartAI-App");
        using var resp = await dl.GetAsync(r.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) throw new Exception($"Tải bản cập nhật lỗi {(int)resp.StatusCode}.");
        long total = resp.Content.Headers.ContentLength ?? r.AssetSize, got = 0;
        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(tmp))
        {
            var buf = new byte[81920];
            int n;
            var lastReport = DateTime.MinValue;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                got += n;
                if ((DateTime.UtcNow - lastReport).TotalMilliseconds > 200) { lastReport = DateTime.UtcNow; progress.Report((got, total)); }
            }
        }
        progress.Report((got, total));
        if (total > 0 && got != total) { File.Delete(tmp); throw new Exception("Tải bản cập nhật bị gián đoạn — thử lại."); }
        File.Move(tmp, path, true);
        return path;
    }

    /// <summary>Android 8+: app đã được phép "Cài ứng dụng không rõ nguồn gốc" chưa.</summary>
    public static bool CanInstall()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return true;
        var ctx = Android.App.Application.Context;
        return ctx.PackageManager?.CanRequestPackageInstalls() ?? false;
    }

    /// <summary>Mở màn hình cài đặt "Cho phép từ nguồn này" cho SmartAI.</summary>
    public static void OpenInstallPermission()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;
        var ctx = Platform.CurrentActivity ?? Android.App.Application.Context;
        var i = new Android.Content.Intent(Android.Provider.Settings.ActionManageUnknownAppSources, Android.Net.Uri.Parse("package:" + ctx.PackageName));
        if (ctx is not Android.App.Activity) i.AddFlags(Android.Content.ActivityFlags.NewTask);
        ctx.StartActivity(i);
    }

    /// <summary>Mở trình cài đặt Android với file .apk đã tải (qua FileProvider content://).</summary>
    public static void Install(string path)
    {
        var ctx = Platform.CurrentActivity ?? Android.App.Application.Context;
        var file = new Java.IO.File(path);
        var uri = AndroidX.Core.Content.FileProvider.GetUriForFile(ctx, ctx.PackageName + ".fileprovider", file);
        var intent = new Android.Content.Intent(Android.Content.Intent.ActionView);
        intent.SetDataAndType(uri, "application/vnd.android.package-archive");
        intent.AddFlags(Android.Content.ActivityFlags.GrantReadUriPermission | Android.Content.ActivityFlags.NewTask);
        ctx.StartActivity(intent);
    }
#endif
}

/// <summary>"Cập nhật phiên bản": kiểm tra bản mới trên GitHub, Android tải + cài APK, iOS mở trang tải.</summary>
public class UpdatePage : ContentPage
{
    private readonly Func<Page> _back;
    private ReleaseInfo? _rel;
    private readonly Label _status = new() { TextColor = Ui.Text, FontSize = 15 };
    private readonly Label _notes = new() { TextColor = Ui.Muted, FontSize = 13, IsVisible = false };
    private readonly ProgressBar _progress = new() { ProgressColor = Ui.Cyan, IsVisible = false, HeightRequest = 8 };
    private readonly Label _error = Ui.Error();
    private readonly Button _check = Ui.Second("Kiểm tra cập nhật");
    private readonly Button _action = Ui.Main("Tải và cài đặt");
    private readonly Button _page = Ui.Second("Mở trang phát hành");
    private readonly Label _iosNote;
    private bool _busy;
#if ANDROID
    private string? _apk;
    private bool _waitPerm;
#endif

    public UpdatePage(Func<Page> back, ReleaseInfo? release = null)
    {
        _back = back;
        _rel = release;
        Ui.Setup(this);
        _action.IsVisible = false;
        _page.IsVisible = false;
        _iosNote = Ui.Note("Trên iPhone, ứng dụng không tự cài được bản mới. Mở trang phát hành và cài lại file .ipa bằng Sideloadly / AltStore " +
                           "(cắm iPhone vào máy tính như lần cài đầu — dữ liệu được giữ nguyên), hoặc cập nhật qua TestFlight / App Store khi app đã được phát hành ở đó.");
        _iosNote.IsVisible = false;

        _check.Clicked += async (_, _) => await CheckAsync();
        _action.Clicked += async (_, _) => await ActionAsync();
        _page.Clicked += async (_, _) => { if (_rel != null) await OpenUrl(_rel.PageUrl); };

        var head = Ui.Stack(4,
            new Label { Text = "Phiên bản đang dùng", TextColor = Ui.Muted, FontSize = 13 },
            new Label { Text = "SmartAI " + Updater.CurrentVersion, TextColor = Colors.White, FontSize = 22, FontAttributes = FontAttributes.Bold });
        var card = Ui.CardOf(Ui.Stack(12, head, _status, _progress, _notes, _error, _action, _page, _iosNote));
        Content = Ui.Screen(Ui.TopBar("Cập nhật phiên bản", Back), Ui.Logo(72), card, _check,
            Ui.Note($"Nguồn cập nhật: github.com/{Updater.Repo} (Releases)."));
#if ANDROID
        App.Resumed += OnResumed;
#endif
        if (_rel != null) Render(); else _ = CheckAsync();
    }

    protected override bool OnBackButtonPressed() { Back(); return true; }

    private void Back()
    {
#if ANDROID
        App.Resumed -= OnResumed;
#endif
        App.Show(_back());
    }

    private static async Task OpenUrl(string url)
    {
        try { await Launcher.Default.OpenAsync(url); } catch { }
    }

    private async Task CheckAsync()
    {
        if (_busy) return;
        _busy = true; _check.IsEnabled = false; _error.IsVisible = false;
        _status.Text = "Đang kiểm tra phiên bản mới...";
        try
        {
            _rel = await Updater.CheckAsync();
            Preferences.Set("upd_last_check", DateTime.UtcNow.Ticks);
            Render();
        }
        catch (Exception ex) { _status.Text = "Không kiểm tra được."; _error.Text = ex.Message; _error.IsVisible = true; }
        finally { _busy = false; _check.IsEnabled = true; }
    }

    private void Render()
    {
        var r = _rel;
        if (r == null) return;
        var isIos = DeviceInfo.Current.Platform == DevicePlatform.iOS;
        if (!Updater.HasUpdate(r))
        {
            _status.Text = $"Bạn đang dùng phiên bản mới nhất ({Updater.CurrentVersion}).";
            _notes.IsVisible = false; _action.IsVisible = false; _page.IsVisible = false; _iosNote.IsVisible = false;
            return;
        }
        var size = Updater.Size(r.AssetSize);
        _status.Text = $"Có phiên bản mới: {r.Version}{(size.Length > 0 ? $" ({size})" : "")}";
        _notes.Text = r.Notes.Length > 600 ? r.Notes[..600] + "…" : r.Notes;
        _notes.IsVisible = r.Notes.Length > 0;
        _page.IsVisible = true;
        if (isIos)
        {
            _action.IsVisible = false;
            _iosNote.IsVisible = true;
        }
        else if (r.AssetUrl.Length == 0)
        {
            _action.IsVisible = false;
            _error.Text = $"Bản {r.Version} chưa đính kèm file cài đặt SmartAI_v{r.Version}.apk."; _error.IsVisible = true;
        }
        else { _action.IsVisible = true; _action.Text = "Tải và cài đặt"; }
    }

    private async Task ActionAsync()
    {
#if ANDROID
        if (_busy || _rel == null) return;
        _busy = true; _action.IsEnabled = false; _check.IsEnabled = false; _error.IsVisible = false;
        try
        {
            if (_apk == null || !File.Exists(_apk))
            {
                _progress.IsVisible = true; _progress.Progress = 0;
                _status.Text = $"Đang tải bản {_rel.Version}...";
                var prog = new Progress<(long got, long total)>(p =>
                {
                    if (p.total > 0)
                    {
                        _progress.Progress = (double)p.got / p.total;
                        _status.Text = $"Đang tải... {p.got * 100 / p.total}% ({Updater.Size(p.got)} / {Updater.Size(p.total)})";
                    }
                    else _status.Text = $"Đang tải... {Updater.Size(p.got)}";
                });
                _apk = await Updater.DownloadAsync(_rel, prog);
            }
            InstallOrAskPermission();
        }
        catch (Exception ex) { _status.Text = "Cập nhật chưa hoàn tất."; _error.Text = "Cập nhật lỗi: " + ex.Message; _error.IsVisible = true; }
        finally { _busy = false; _action.IsEnabled = true; _check.IsEnabled = true; }
#else
        if (_rel != null) await OpenUrl(_rel.PageUrl);
#endif
    }

#if ANDROID
    private void InstallOrAskPermission()
    {
        if (_apk == null) return;
        if (!Updater.CanInstall())
        {
            _waitPerm = true;
            _status.Text = "Bật “Cho phép từ nguồn này” cho SmartAI rồi quay lại app — trình cài đặt sẽ tự mở.";
            _action.Text = "Cài đặt";
            Updater.OpenInstallPermission();
            return;
        }
        _waitPerm = false;
        _status.Text = "Bấm “Cập nhật” trên màn hình cài đặt của Android để hoàn tất. Tài khoản và cài đặt được giữ nguyên.";
        _action.Text = "Cài đặt lại";
        Updater.Install(_apk);
    }

    private void OnResumed()
    {
        if (!_waitPerm) return;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Updater.CanInstall()) InstallOrAskPermission();
            else _status.Text = "SmartAI chưa được phép cài ứng dụng — bấm “Cài đặt” để mở lại phần cấp quyền.";
        });
    }
#endif
}
