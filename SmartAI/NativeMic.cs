using System.Diagnostics;

namespace SmartAI;

/// <summary>
/// Micro của điện thoại cho trang web (Học tiếng Anh, Trợ lý AI): trình duyệt / WebView chỉ cho getUserMedia trên HTTPS,
/// còn máy chủ trong nhà thường chạy http:// → app tự thu âm (16 kHz, mono, 16-bit), tự dừng khi người nói ngừng,
/// rồi trả WAV về trang qua NativeBridge (sự kiện level / speech / done / error). Quyền micro chỉ hỏi một lần, Android / iOS nhớ lựa chọn.
/// </summary>
public static partial class NativeMic
{
    private static CancellationTokenSource? _finish;
    private static string? _id;

    public static async Task StartAsync(WebView web, string id, int maxMs, int silenceMs)
    {
        try { _finish?.Cancel(); } catch { }
        var status = await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var s = await Permissions.CheckStatusAsync<Permissions.Microphone>();
            return s == PermissionStatus.Granted ? s : await Permissions.RequestAsync<Permissions.Microphone>();
        });
        if (status != PermissionStatus.Granted)
        {
            NativeBridge.Emit(web, new { id, type = "error", message = "Chưa cho phép SmartAI dùng micro — vào Cài đặt điện thoại → Ứng dụng → SmartAI → Quyền → Micro → Cho phép." });
            return;
        }

        var fin = new CancellationTokenSource();
        _finish = fin; _id = id;
        try
        {
            maxMs = Math.Clamp(maxMs <= 0 ? 9000 : maxMs, 1500, 30000);
            silenceMs = Math.Clamp(silenceMs <= 0 ? 1300 : silenceMs, 500, 4000);
            var vad = new Vad(maxMs, silenceMs);
            var lastLevel = 0L;
            var clock = Stopwatch.StartNew();
            var pcm = await RecordPcmAsync(maxMs, rms =>
            {
                var stop = vad.Feed(rms);
                if (vad.SpeechStarted) NativeBridge.Emit(web, new { id, type = "speech" });
                if (clock.ElapsedMilliseconds - lastLevel > 90)
                {
                    lastLevel = clock.ElapsedMilliseconds;
                    NativeBridge.Emit(web, new { id, type = "level", v = Math.Round(Math.Min(1, rms * 8), 3) });
                }
                return stop;
            }, fin.Token);
            var wav = Wav(pcm, 16000);
            NativeBridge.Emit(web, new { id, type = "done", wav = Convert.ToBase64String(wav), seconds = pcm.Length / 32000.0, spoke = vad.Spoke });
        }
        catch (Exception ex)
        {
            NativeBridge.Emit(web, new { id, type = "error", message = "Không thu âm được: " + ex.Message });
        }
        finally
        {
            if (_finish == fin) { _finish = null; _id = null; }
            fin.Dispose();
        }
    }

    /// <summary>Người dùng bấm dừng: kết thúc thu âm và gửi phần đã ghi.</summary>
    public static void Stop(string id)
    {
        if (_id == id) try { _finish?.Cancel(); } catch { }
    }

    /// <summary>Thu âm PCM 16 kHz mono 16-bit. onFrame(rms 0..1) trả về true = dừng. finish bị huỷ = dừng và trả phần đã ghi.</summary>
    private static partial Task<byte[]> RecordPcmAsync(int maxMs, Func<double, bool> onFrame, CancellationToken finish);

    /// <summary>Phát hiện bắt đầu / ngừng nói (giống recordUtterance trong english-voice.js).</summary>
    private sealed class Vad(int maxMs, int silenceMs)
    {
        private readonly Stopwatch _t = Stopwatch.StartNew();
        private double _noise = 0.01;
        private int _frames;
        private long _lastLoud;
        public bool Spoke { get; private set; }
        public bool SpeechStarted { get; private set; }

        public bool Feed(double rms)
        {
            SpeechStarted = false;
            var now = _t.ElapsedMilliseconds;
            if (_frames++ < 3) _noise = Math.Max(_noise, rms);
            var thr = Math.Max(0.018, _noise * 2.5);
            if (rms > thr) { _lastLoud = now; if (!Spoke) { Spoke = true; SpeechStarted = true; } }
            return (Spoke && now - _lastLoud > silenceMs) || now > maxMs || (!Spoke && now > Math.Min(maxMs, 7000));
        }
    }

    /// <summary>Đóng gói PCM 16-bit mono thành WAV (header 44 byte).</summary>
    public static byte[] Wav(byte[] pcm, int rate)
    {
        using var ms = new MemoryStream(44 + pcm.Length);
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + pcm.Length); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(pcm.Length); w.Write(pcm);
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Lấy phần dữ liệu PCM ("data") từ tệp WAV bất kỳ (bỏ các chunk phụ như FLLR của iOS).</summary>
    public static byte[] PcmFromWav(byte[] wav)
    {
        var i = 12;
        while (i + 8 <= wav.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(wav, i, 4);
            var size = BitConverter.ToInt32(wav, i + 4);
            if (id == "data") return wav.AsSpan(i + 8, Math.Max(0, Math.Min(size, wav.Length - i - 8))).ToArray();
            i += 8 + size + (size & 1);
        }
        return wav.Length > 44 ? wav[44..] : [];
    }
}
