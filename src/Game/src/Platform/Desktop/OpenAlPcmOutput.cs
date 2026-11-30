using OpenTK.Audio.OpenAL;

namespace TrainzLab.Platform.Desktop;

/// <summary>Bounded PCM16 streaming transport. An existing host context is borrowed
/// without owning its device or changing its authored sources. Without a host,
/// this transport owns a device/context and leases its current-context binding
/// only while playback is started; Pause/Stop/Dispose release that binding.
/// Some OpenAL drivers stop processing a noncurrent context, so a separate
/// background context cannot safely coexist with an authored host context.
/// Dispose a borrowed transport before its host context is destroyed.</summary>
public sealed class OpenAlPcmOutput : IPcmOutput
{
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private ALDevice _device;
    private ALContext _context;
    private int _source;
    private int[] _buffers = Array.Empty<int>();
    private readonly Queue<int> _free = new();
    private readonly Dictionary<int, int> _queuedFrames = new();
    private readonly int _framesPerBuffer;
    private bool _started, _disposed;
    private bool _ownsContext, _playbackContextLease;
    public PcmFormat Format { get; }
    public bool UsesHostContext => !_ownsContext;

    public OpenAlPcmOutput(PcmFormat format, int framesPerBuffer = 1024, int bufferCount = 8)
    {
        format.Validate();
        if (framesPerBuffer is < 64 or > 16384) throw new ArgumentOutOfRangeException(nameof(framesPerBuffer));
        if (bufferCount is < 2 or > 64) throw new ArgumentOutOfRangeException(nameof(bufferCount));
        Format = format;
        _framesPerBuffer = framesPerBuffer;
        ALContext previous = ALC.GetCurrentContext();
        try
        {
            if (previous != ALContext.Null) _context = previous;
            else
            {
                _device = ALC.OpenDevice("");
                if (_device == ALDevice.Null) throw new InvalidOperationException("OpenAL PCM device unavailable.");
                _ownsContext = true;
                _context = ALC.CreateContext(_device, new[] { 0 });
            }
            if (_context == ALContext.Null || !ALC.MakeContextCurrent(_context))
                throw new InvalidOperationException("OpenAL PCM context unavailable.");
            _source = AL.GenSource();
            _buffers = AL.GenBuffers(bufferCount);
            CheckError("allocate PCM transport");
            // Mixed PCM is a 2D signal and must not acquire positional attenuation.
            AL.Source(_source, ALSourceb.SourceRelative, true);
            AL.Source(_source, ALSourcef.RolloffFactor, 0f);
            foreach (int buffer in _buffers) _free.Enqueue(buffer);
            CheckError("configure PCM transport");
        }
        catch
        {
            ReleaseNative();
            throw;
        }
        finally { ALC.MakeContextCurrent(previous); }
    }

    public int PendingFrames
    {
        get
        {
            using var context = Enter();
            Reclaim();
            AL.GetSource(_source, ALGetSourcei.SampleOffset, out int offset);
            CheckError("query PCM queue");
            return Math.Max(0, _queuedFrames.Values.Sum() - offset);
        }
    }
    public int WriteFrames(ReadOnlySpan<short> interleavedSamples)
    {
        if (interleavedSamples.Length % Format.Channels != 0)
            throw new ArgumentException("PCM samples must contain complete interleaved frames.", nameof(interleavedSamples));
        using var context = Enter();
        Reclaim();
        int accepted = 0;
        int frames = interleavedSamples.Length / Format.Channels;
        while (accepted < frames && _free.TryPeek(out int buffer))
        {
            int count = Math.Min(_framesPerBuffer, frames - accepted);
            AL.BufferData<short>(buffer, Format.Channels == 1 ? ALFormat.Mono16 : ALFormat.Stereo16,
                interleavedSamples.Slice(accepted * Format.Channels, count * Format.Channels), Format.SampleRate);
            CheckError("upload PCM buffer");
            AL.SourceQueueBuffer(_source, buffer);
            CheckError("queue PCM buffer");
            _free.Dequeue();
            _queuedFrames.Add(buffer, count);
            accepted += count;
        }
        PlayIfNeeded();
        return accepted;
    }
    public void Start()
    {
        EnsureOwner();
        try
        {
            using var context = Enter(holdForPlayback: true);
            _started = true;
            Reclaim();
            PlayIfNeeded();
        }
        catch
        {
            _started = false;
            ReleasePlaybackContext();
            throw;
        }
    }
    public void Pause()
    {
        EnsureOwner();
        try
        {
            using var context = Enter(allowForeignContext: true);
            _started = false;
            AL.SourcePause(_source);
            CheckError("pause PCM");
        }
        finally { ReleasePlaybackContext(); }
    }
    public void Stop()
    {
        EnsureOwner();
        try
        {
            using var context = Enter(allowForeignContext: true);
            _started = false;
            AL.SourceStop(_source);
            CheckError("stop PCM");
            AL.Source(_source, ALSourcei.Buffer, 0);
            CheckError("discard PCM queue");
            _queuedFrames.Clear();
            _free.Clear();
            foreach (int buffer in _buffers) _free.Enqueue(buffer);
        }
        finally { ReleasePlaybackContext(); }
    }
    private void PlayIfNeeded()
    {
        if (!_started || _queuedFrames.Count == 0) return;
        AL.GetSource(_source, ALGetSourcei.SourceState, out int state);
        if (state != (int)ALSourceState.Playing) AL.SourcePlay(_source);
        CheckError("start PCM");
    }
    private void Reclaim()
    {
        AL.GetSource(_source, ALGetSourcei.BuffersProcessed, out int processed);
        for (int i = 0; i < processed; i++)
        {
            int buffer = AL.SourceUnqueueBuffer(_source);
            CheckError("unqueue PCM buffer");
            _queuedFrames.Remove(buffer);
            _free.Enqueue(buffer);
        }
        CheckError("query processed PCM");
    }
    private void EnsureOwner()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_threadId != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("PCM output used outside its owner thread.");
    }
    private ContextLease Enter(bool holdForPlayback = false, bool allowForeignContext = false)
    {
        EnsureOwner();
        var previous = ALC.GetCurrentContext();
        bool playback = holdForPlayback || _started;
        if (playback && !allowForeignContext &&
            (_ownsContext ? previous != ALContext.Null && previous != _context : previous != _context))
            throw new InvalidOperationException("PCM host context changed; stop and rebind the transport before playback.");
        bool changed = previous != _context;
        if (changed && !ALC.MakeContextCurrent(_context)) throw new InvalidOperationException("PCM context activation failed.");
        bool hold = _ownsContext && playback && previous == ALContext.Null && !allowForeignContext;
        if (hold) _playbackContextLease = true;
        return new(previous, changed && !hold);
    }
    private void ReleasePlaybackContext()
    {
        if (!_playbackContextLease) return;
        if (ALC.GetCurrentContext() == _context) ALC.MakeContextCurrent(ALContext.Null);
        _playbackContextLease = false;
    }
    private readonly struct ContextLease(ALContext previous, bool restore) : IDisposable
    {
        public void Dispose() { if (restore) ALC.MakeContextCurrent(previous); }
    }
    private static void CheckError(string operation)
    {
        ALError error = AL.GetError();
        if (error != ALError.NoError) throw new InvalidOperationException(operation + ": " + error);
    }
    private void ReleaseNative()
    {
        if (_context != ALContext.Null)
        {
            if (ALC.GetCurrentContext() != _context && !ALC.MakeContextCurrent(_context))
                throw new InvalidOperationException("PCM context unavailable during disposal.");
            if (_source != 0) { AL.SourceStop(_source); AL.DeleteSource(_source); _source = 0; }
            if (_buffers.Length > 0) { AL.DeleteBuffers(_buffers); _buffers = Array.Empty<int>(); }
            if (_ownsContext)
            {
                ALC.MakeContextCurrent(ALContext.Null);
                ALC.DestroyContext(_context);
            }
            _context = ALContext.Null;
        }
        if (_device != ALDevice.Null) { ALC.CloseDevice(_device); _device = ALDevice.Null; }
    }
    public void Dispose()
    {
        if (_disposed) return;
        EnsureOwner();
        var previous = ALC.GetCurrentContext();
        bool releasingCurrent = _ownsContext && previous == _context;
        try { ReleaseNative(); }
        finally { ALC.MakeContextCurrent(releasingCurrent ? ALContext.Null : previous); }
        _playbackContextLease = false;
        _free.Clear();
        _queuedFrames.Clear();
        _disposed = true;
    }
}
