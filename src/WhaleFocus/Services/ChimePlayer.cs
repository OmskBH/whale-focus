using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using WhaleFocus.Core;

namespace WhaleFocus.Services;

/// <summary>
/// Builds and plays each reminder's audio bundle asynchronously through winmm:
/// the existing chime first, then the matching voice line(s), once and never looped.
/// Volume is applied to both the chime and voice samples before playback.
/// The bundle is cached as a WAV inside the app's data folder. No extra dependency,
/// media session, browser, console or window is created.
/// </summary>
public sealed class ChimePlayer
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndFileName = 0x00020000;
    private const int SampleRate = 44100;
    private const int GapAfterChimeFrames = SampleRate * 120 / 1000;   // 120 ms
    private const int GapBetweenVoicesFrames = SampleRate * 160 / 1000; // 160 ms
    private const string BundleFolderName = "playback-bundles-v2";

    public static readonly string[] SoundFiles =
    [
        "eye.wav",
        "sedentary.wav",
        "water.wav",
        "combo_eye_sedentary.wav",
        "combo_eye_water.wav",
        "combo_sedentary_water.wav",
        "combo_all.wav",
        "护眼.wav",
        "久坐.wav",
        "喝水.wav",
    ];

    public static readonly string[] VoiceFiles = ["护眼.wav", "久坐.wav", "喝水.wav"];

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string? sound, IntPtr module, uint flags);

    private readonly string? _soundDirectory;
    private readonly string? _bundleDirectory;

    public string? LastError { get; private set; }
    public string? SoundDirectory => _soundDirectory;
    public string? BundleDirectory => _bundleDirectory;
    public string? LastPlayedFile { get; private set; }
    public int LastVolumePercent { get; private set; }
    public bool LastPlaySucceeded { get; private set; }

    public ChimePlayer()
    {
        try
        {
            _soundDirectory = ExtractSounds();
            _bundleDirectory = Path.Combine(StoragePaths.DataDirectory, BundleFolderName);
            Directory.CreateDirectory(_bundleDirectory);
        }
        catch (Exception ex)
        {
            // A locked-down profile should still get the visual reminder.
            _soundDirectory = null;
            _bundleDirectory = null;
            LastError = ex.Message;
        }
    }

    /// <summary>
    /// Plays the chime followed by one voice line per triggered reminder.
    /// The whole sequence plays exactly once at the requested master volume (0–100).
    /// </summary>
    public bool Play(IReadOnlyList<ReminderKind> triggers, int volumePercent)
    {
        LastPlaySucceeded = false;
        LastPlayedFile = null;

        if (_soundDirectory is null || _bundleDirectory is null || triggers.Count == 0) return false;
        var volume = Math.Clamp(volumePercent, 0, 100);
        LastVolumePercent = volume;
        if (volume == 0) return false;

        try
        {
            var sequence = AudioSequenceFor(triggers);
            if (sequence.Length == 0) return false;

            var mask = MaskFor(triggers);
            var bundlePath = Path.Combine(_bundleDirectory, $"bundle-{mask}-{volume}.wav");
            EnsureBundle(bundlePath, mask, sequence, volume);
            LastPlayedFile = bundlePath;
            LastPlaySucceeded = PlaySound(
                bundlePath,
                IntPtr.Zero,
                SndFileName | SndAsync | SndNoDefault);
            return LastPlaySucceeded;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            // Audio is an enhancement, never a reason to interrupt the timer.
            return false;
        }
    }

    public void Stop()
    {
        try { PlaySound(null, IntPtr.Zero, 0); }
        catch { /* ignore audio-device failures */ }
    }

    /// <summary>Maps the set of reminders that fired together to the right chime WAV.</summary>
    public static string FileFor(IReadOnlyList<ReminderKind> triggers)
    {
        return MaskFor(triggers) switch
        {
            0 => string.Empty,
            1 => "eye.wav",
            2 => "sedentary.wav",
            4 => "water.wav",
            3 => "combo_eye_sedentary.wav",
            5 => "combo_eye_water.wav",
            6 => "combo_sedentary_water.wav",
            7 => "combo_all.wav",
            _ => "combo_all.wav",
        };
    }

    public static string VoiceFileFor(ReminderKind kind) => kind switch
    {
        ReminderKind.EyeCare => "护眼.wav",
        ReminderKind.Sedentary => "久坐.wav",
        ReminderKind.Hydration => "喝水.wav",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>The exact file order in the bundle: one chime, then voices in 护眼→久坐→喝水 order.</summary>
    public static string[] AudioSequenceFor(IReadOnlyList<ReminderKind> triggers)
    {
        var mask = MaskFor(triggers);
        if (mask == 0) return Array.Empty<string>();
        var files = new List<string> { FileFor(triggers) };
        if ((mask & 1) != 0) files.Add(VoiceFileFor(ReminderKind.EyeCare));
        if ((mask & 2) != 0) files.Add(VoiceFileFor(ReminderKind.Sedentary));
        if ((mask & 4) != 0) files.Add(VoiceFileFor(ReminderKind.Hydration));
        return files.ToArray();
    }

    private static int MaskFor(IReadOnlyList<ReminderKind> triggers)
    {
        var mask = 0;
        foreach (var kind in triggers)
            mask |= 1 << (int)kind;
        return mask & 7;
    }

    private static string ExtractSounds()
    {
        var directory = Path.Combine(
            StoragePaths.DataDirectory,
            "sounds-v5");
        Directory.CreateDirectory(directory);

        foreach (var name in SoundFiles)
        {
            var destination = Path.Combine(directory, name);
            var resourceUri = new Uri($"pack://application:,,,/Assets/sounds/{name}", UriKind.Absolute);
            var resource = System.Windows.Application.GetResourceStream(resourceUri)
                           ?? throw new FileNotFoundException("找不到内置音频资源。", name);

            using (resource.Stream)
            {
                if (File.Exists(destination) && new FileInfo(destination).Length == resource.Stream.Length)
                    continue;

                var temp = destination + ".tmp";
                using (var output = File.Create(temp))
                    resource.Stream.CopyTo(output);
                File.Move(temp, destination, overwrite: true);
            }
        }

        return directory;
    }

    private void EnsureBundle(string bundlePath, int mask, string[] sequence, int volumePercent)
    {
        if (File.Exists(bundlePath) && new FileInfo(bundlePath).Length > 44) return;

        var parts = new List<short[]>(sequence.Length);
        foreach (var file in sequence)
            parts.Add(ReadPcm16Stereo(Path.Combine(_soundDirectory!, file)));

        var totalFrames = 0;
        for (var i = 0; i < parts.Count; i++)
        {
            if (i > 0) totalFrames += i == 1 ? GapAfterChimeFrames : GapBetweenVoicesFrames;
            totalFrames += parts[i].Length / 2;
        }

        var dataBytes = totalFrames * 4; // stereo × 2 bytes per sample
        using var stream = new MemoryStream(44 + dataBytes);
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            WriteFourCc(writer, "RIFF");
            writer.Write(36 + dataBytes);
            WriteFourCc(writer, "WAVE");
            WriteFourCc(writer, "fmt ");
            writer.Write(16);
            writer.Write((short)1);       // PCM
            writer.Write((short)2);       // stereo
            writer.Write(SampleRate);
            writer.Write(SampleRate * 4); // byte rate
            writer.Write((short)4);       // block align
            writer.Write((short)16);      // bits per sample
            WriteFourCc(writer, "data");
            writer.Write(dataBytes);

            var gain = volumePercent / 100.0;
            for (var i = 0; i < parts.Count; i++)
            {
                if (i > 0)
                {
                    var gapFrames = i == 1 ? GapAfterChimeFrames : GapBetweenVoicesFrames;
                    writer.Write(new byte[gapFrames * 4]);
                }

                var samples = parts[i];
                if (gain >= 0.9999)
                {
                    var bytes = new byte[samples.Length * 2];
                    Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
                    writer.Write(bytes);
                }
                else
                {
                    for (var s = 0; s < samples.Length; s++)
                        writer.Write((short)Math.Round(samples[s] * gain));
                }
            }
        }

        var tempPath = bundlePath + ".tmp";
        File.WriteAllBytes(tempPath, stream.ToArray());
        File.Move(tempPath, bundlePath, overwrite: true);

        // Keep at most one cached bundle per reminder set (the most recent volume).
        try
        {
            foreach (var oldBundle in Directory.GetFiles(_bundleDirectory!, $"bundle-{mask}-*.wav"))
            {
                if (!string.Equals(Path.GetFullPath(oldBundle), Path.GetFullPath(bundlePath),
                                   StringComparison.OrdinalIgnoreCase))
                    File.Delete(oldBundle);
            }
        }
        catch
        {
            // A bundle still being released by winmm can be cleaned up next time.
        }
    }

    private static short[] ReadPcm16Stereo(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 12 ||
            Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
            Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
            throw new InvalidDataException("不是有效的 RIFF/WAVE 文件：" + Path.GetFileName(path));

        int position = 12;
        int dataOffset = -1;
        int dataLength = 0;
        short channels = 0;
        short bits = 0;
        int rate = 0;
        while (position + 8 <= bytes.Length)
        {
            var id = Encoding.ASCII.GetString(bytes, position, 4);
            var size = BitConverter.ToInt32(bytes, position + 4);
            if (size < 0 || position + 8 + size > bytes.Length) break;
            if (id == "fmt " && size >= 16)
            {
                channels = BitConverter.ToInt16(bytes, position + 10);
                rate = BitConverter.ToInt32(bytes, position + 12);
                bits = BitConverter.ToInt16(bytes, position + 22);
            }
            else if (id == "data")
            {
                dataOffset = position + 8;
                dataLength = size;
                break;
            }
            position += 8 + size + (size & 1);
        }

        if (dataOffset < 0 || channels != 2 || bits != 16 || rate != SampleRate)
            throw new InvalidDataException("音频必须是 44.1 kHz / 双声道 / 16-bit PCM：" + Path.GetFileName(path));

        var samples = new short[dataLength / 2];
        Buffer.BlockCopy(bytes, dataOffset, samples, 0, samples.Length * 2);
        return samples;
    }

    private static void WriteFourCc(BinaryWriter writer, string id)
    {
        writer.Write(Encoding.ASCII.GetBytes(id));
    }
}
