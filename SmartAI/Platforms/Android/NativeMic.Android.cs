using Android.Media;

namespace SmartAI;

public static partial class NativeMic
{
    /// <summary>Android: AudioRecord (nguồn VoiceRecognition — có lọc ồn của máy), đọc từng khung 100 ms.</summary>
    private static partial Task<byte[]> RecordPcmAsync(int maxMs, Func<double, bool> onFrame, CancellationToken finish) => Task.Run(() =>
    {
        const int rate = 16000;
        var min = AudioRecord.GetMinBufferSize(rate, ChannelIn.Mono, Android.Media.Encoding.Pcm16bit);
        using var rec = new AudioRecord(AudioSource.VoiceRecognition, rate, ChannelIn.Mono, Android.Media.Encoding.Pcm16bit, Math.Max(min, rate * 2));
        if (rec.State != State.Initialized) throw new Exception("không mở được micro của điện thoại (ứng dụng khác đang dùng?).");
        using var ms = new MemoryStream();
        var buf = new short[1600];
        var bytes = new byte[3200];
        rec.StartRecording();
        try
        {
            while (!finish.IsCancellationRequested)
            {
                var n = rec.Read(buf, 0, buf.Length);
                if (n <= 0) break;
                double sum = 0;
                for (var i = 0; i < n; i++) sum += buf[i] * (double)buf[i];
                var rms = Math.Sqrt(sum / n) / 32768.0;
                Buffer.BlockCopy(buf, 0, bytes, 0, n * 2);
                ms.Write(bytes, 0, n * 2);
                if (onFrame(rms)) break;
            }
        }
        finally
        {
            try { rec.Stop(); } catch { }
            rec.Release();
        }
        return ms.ToArray();
    });
}
