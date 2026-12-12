using System.Buffers.Binary;
using System.Diagnostics;
using Aureole.Core.Audio;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Aureole.Infrastructure;

/// <summary>
/// Listens to what Windows is playing (WASAPI loopback on the default output device) and keeps
/// <see cref="AudioAnalyzer"/> levels up to date. Only levels are computed; audio is never stored.
/// Capture restarts itself after errors and moves to a new default output device within a few seconds.
/// </summary>
public sealed class SystemAudioMonitor : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DeviceCheckInterval = TimeSpan.FromSeconds(5);

    private readonly object sync = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Action<string> log;
    private readonly Timer deviceCheck;
    private WasapiRecorder? recorder;
    private AudioAnalyzer? analyzer;
    private WaveFormat? format;
    private float[] mono = [];
    private bool wanted;
    private bool disposed;
    private int beatSensitivity = AudioAnalyzer.DefaultSensitivity;

    public SystemAudioMonitor(Action<string> log)
    {
        this.log = log;
        deviceCheck = new Timer(_ => RestartIfDefaultDeviceChanged(), null, DeviceCheckInterval, DeviceCheckInterval);
    }

    /// <summary>Beat sensitivity (1..10); applies to the running analysis immediately and to later restarts.</summary>
    public int BeatSensitivity
    {
        set
        {
            lock (sync)
            {
                beatSensitivity = value;
                if (analyzer != null) analyzer.Sensitivity = value;
            }
        }
    }

    public bool IsRunning { get { lock (sync) return recorder != null; } }

    public string? DeviceName { get; private set; }

    public AudioLevels Current
    {
        get
        {
            var current = analyzer;
            return current?.Read(clock.Elapsed.TotalSeconds) ?? AudioLevels.Silence;
        }
    }

    public void Start()
    {
        lock (sync)
        {
            wanted = true;
            if (recorder != null || disposed) return;

            try
            {
                using var enumerator = new MMDeviceEnumerator();
                var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                var created = new WasapiRecorderBuilder()
                    .WithDevice(device)
                    .WithLoopbackCapture()
                    .WithSharedMode()
                    .Build();

                format = created.WaveFormat;
                analyzer = new AudioAnalyzer(format.SampleRate) { Sensitivity = beatSensitivity };
                created.DataAvailable += OnData;
                created.RecordingStopped += OnStopped;
                created.StartRecording();

                recorder = created;
                DeviceName = created.DeviceFriendlyName;
                log($"Audio capture started: {DeviceName}, {format.SampleRate} Hz, {format.Channels} ch, {format.BitsPerSample}-bit {format.Encoding}");
            }
            catch (Exception e)
            {
                log("Audio capture unavailable: " + e.Message);
                ScheduleRetry();
            }
        }
    }

    public void Stop()
    {
        lock (sync)
        {
            wanted = false;
            Release();
        }
    }

    public void Dispose()
    {
        deviceCheck.Dispose();
        lock (sync)
        {
            disposed = true;
            wanted = false;
            Release();
        }
    }

    private void OnData(ReadOnlySpan<byte> data, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
    {
        var currentFormat = format;
        var currentAnalyzer = analyzer;
        if (currentFormat is null || currentAnalyzer is null) return;

        int frames = data.Length / currentFormat.BlockAlign;
        if (frames == 0) return;
        if (mono.Length < frames) mono = new float[frames];

        bool silent = (flags & AudioClientBufferFlags.Silent) != 0;
        for (int frame = 0; frame < frames; frame++)
            mono[frame] = silent ? 0 : ReadMonoFrame(data, frame, currentFormat);

        currentAnalyzer.Process(mono.AsSpan(0, frames), clock.Elapsed.TotalSeconds);
    }

    /// <summary>Averages all channels of one frame. Shared-mode loopback is normally 32-bit float.</summary>
    private static float ReadMonoFrame(ReadOnlySpan<byte> data, int frame, WaveFormat format)
    {
        int bytesPerSample = format.BitsPerSample / 8;
        int offset = frame * format.BlockAlign;
        float sum = 0;
        for (int channel = 0; channel < format.Channels; channel++)
        {
            var sample = data.Slice(offset + channel * bytesPerSample, bytesPerSample);
            sum += bytesPerSample switch
            {
                4 => BinaryPrimitives.ReadSingleLittleEndian(sample),
                2 => BinaryPrimitives.ReadInt16LittleEndian(sample) / 32768f,
                _ => 0
            };
        }
        return sum / format.Channels;
    }

    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        lock (sync)
        {
            if (!ReferenceEquals(sender, recorder)) return;
            if (e.Exception != null) log("Audio capture stopped: " + e.Exception.Message);
            Release();
            if (wanted && !disposed) ScheduleRetry();
        }
    }

    private void RestartIfDefaultDeviceChanged()
    {
        lock (sync)
        {
            if (recorder is null || disposed) return;
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                if (!enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device)) return;
                using (device)
                {
                    if (device.ID == recorder.DeviceId) return;
                }
            }
            catch (Exception e)
            {
                log("Audio device check failed: " + e.Message);
                return;
            }

            log("Default output device changed; restarting audio capture.");
            Release();
        }
        Start();
    }

    private void ScheduleRetry() =>
        _ = Task.Delay(RetryDelay).ContinueWith(_ => { if (wanted && !disposed) Start(); }, TaskScheduler.Default);

    private void Release()
    {
        var current = recorder;
        recorder = null;
        if (current is null) return;

        current.DataAvailable -= OnData;
        current.RecordingStopped -= OnStopped;
        try
        {
            current.StopRecording();
        }
        catch (Exception e)
        {
            log("Audio capture stop failed: " + e.Message);
        }
        current.Dispose();
    }
}
