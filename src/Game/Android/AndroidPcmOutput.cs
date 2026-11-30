using System.Buffers;
using global::Android.Media;

namespace TrainzLab.Platform.Android;

/// <summary>Real nonblocking Android PCM16 transport. This consumes the shared
/// mixer's interleaved frames; it does not synthesize or replace game voices.</summary>
public sealed class AndroidPcmOutput : IPcmOutput
{
    private readonly object _gate = new();
    private readonly AudioTrack _track;
    private readonly int _capacityFrames;
    private readonly AndroidPcmQueueCounter _counter = new();
    private bool _disposed;
    public PcmFormat Format { get; }
    public AndroidPcmOutput(PcmFormat format, int queueMilliseconds = 100)
    {
        format.Validate();
        if (queueMilliseconds is < 10 or > 1000) throw new ArgumentOutOfRangeException(nameof(queueMilliseconds));
        Format = format;
        var channels = format.Channels == 1 ? ChannelOut.Mono : ChannelOut.Stereo;
        int minimum = AudioTrack.GetMinBufferSize(format.SampleRate, channels, Encoding.Pcm16bit);
        if (minimum <= 0) throw new IOException("AudioTrack rejected the requested PCM format: " + minimum);
        int frameBytes = checked(format.Channels * sizeof(short));
        int bytes = Math.Max(minimum, checked(format.SampleRate * queueMilliseconds / 1000 * frameBytes));
        bytes = checked((bytes + frameBytes - 1) / frameBytes * frameBytes);
        using var attributesBuilder = new AudioAttributes.Builder();
        using var attributes = attributesBuilder.SetUsage(AudioUsageKind.Game)!
            .SetContentType(AudioContentType.Music)!.Build()!;
        using var formatBuilder = new AudioFormat.Builder();
        using var nativeFormat = formatBuilder.SetSampleRate(format.SampleRate)!
            .SetChannelMask(channels)!.SetEncoding(Encoding.Pcm16bit)!.Build()!;
        using var builder = new AudioTrack.Builder();
        _track = builder.SetAudioAttributes(attributes)!.SetAudioFormat(nativeFormat)!
            .SetTransferMode(AudioTrackMode.Stream)!.SetBufferSizeInBytes(bytes)!.Build()!;
        if (_track.State != AudioTrackState.Initialized)
        { _track.Release(); _track.Dispose(); throw new IOException("AudioTrack did not initialize."); }
        _capacityFrames = _track.BufferSizeInFrames;
        _counter.Reset(unchecked((uint)_track.PlaybackHeadPosition));
    }
    public int PendingFrames
    {
        get { lock (_gate) { RequireLive(); return Pending(); } }
    }
    private int Pending()
    {
        return _counter.Pending(unchecked((uint)_track.PlaybackHeadPosition));
    }
    public int WriteFrames(ReadOnlySpan<short> interleavedSamples)
    {
        if (interleavedSamples.Length % Format.Channels != 0)
            throw new ArgumentException("PCM writes must contain complete frames.", nameof(interleavedSamples));
        lock (_gate)
        {
            RequireLive();
            int frames = Math.Min(interleavedSamples.Length / Format.Channels, Math.Max(0, _capacityFrames - Pending()));
            if (frames == 0) return 0;
            int count = checked(frames * Format.Channels);
            short[] buffer = ArrayPool<short>.Shared.Rent(count);
            try
            {
                interleavedSamples[..count].CopyTo(buffer);
                int accepted = _track.Write(buffer, 0, count, WriteMode.NonBlocking);
                if (accepted < 0) throw new IOException("AudioTrack PCM write failed: " + accepted);
                if (accepted % Format.Channels != 0)
                    throw new IOException("AudioTrack returned an incomplete PCM frame.");
                frames = accepted / Format.Channels;
                _counter.RecordWritten(frames);
                return frames;
            }
            finally { ArrayPool<short>.Shared.Return(buffer); }
        }
    }
    public void Start() { lock (_gate) { RequireLive(); _track.Play(); } }
    public void Pause() { lock (_gate) { RequireLive(); _track.Pause(); } }
    public void Stop()
    {
        lock (_gate)
        {
            RequireLive();
            _track.Pause();
            _track.Flush();
            _track.Stop();
            _counter.Reset(unchecked((uint)_track.PlaybackHeadPosition));
        }
    }
    private void RequireLive() => ObjectDisposedException.ThrowIf(_disposed, this);
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            try { _track.Pause(); _track.Flush(); }
            finally { _track.Release(); _track.Dispose(); _disposed = true; }
        }
    }
}
