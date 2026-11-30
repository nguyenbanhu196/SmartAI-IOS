using AVFoundation;
using Foundation;

namespace SmartAI;

public static partial class NativeMic
{
    /// <summary>iOS: AVAudioRecorder ghi WAV 16 kHz mono 16-bit, đo mức âm (metering) mỗi 100 ms để biết lúc ngừng nói.</summary>
    private static partial async Task<byte[]> RecordPcmAsync(int maxMs, Func<double, bool> onFrame, CancellationToken finish)
    {
        var session = AVAudioSession.SharedInstance();
        session.SetCategory(AVAudioSessionCategory.PlayAndRecord, AVAudioSessionCategoryOptions.DefaultToSpeaker | AVAudioSessionCategoryOptions.AllowBluetooth);
        session.SetActive(true);

        var path = Path.Combine(Path.GetTempPath(), "smartai-mic.wav");
        if (File.Exists(path)) File.Delete(path);
        var settings = new AudioSettings
        {
            Format = AudioToolbox.AudioFormatType.LinearPCM,
            SampleRate = 16000,
            NumberChannels = 1,
            LinearPcmBitDepth = 16,
            LinearPcmFloat = false,
            LinearPcmBigEndian = false,
        };
        var rec = AVAudioRecorder.Create(NSUrl.FromFilename(path), settings, out NSError? err)
                  ?? throw new Exception(err?.LocalizedDescription ?? "không mở được micro.");
        try
        {
            rec.MeteringEnabled = true;
            if (!rec.Record()) throw new Exception("không bắt đầu ghi âm được.");
            while (!finish.IsCancellationRequested)
            {
                try { await Task.Delay(100, finish); } catch (TaskCanceledException) { break; }
                rec.UpdateMeters();
                var db = rec.AveragePower(0);
                if (onFrame(Math.Pow(10, db / 20.0))) break;
            }
            rec.Stop();
        }
        finally { rec.Dispose(); }
        return PcmFromWav(File.ReadAllBytes(path));
    }
}
