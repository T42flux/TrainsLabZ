namespace TrainzLab.Platform.Android;

/// <summary>Tracks the AudioTrack unsigned wrapping playback-head counter. The
/// transport must sample at least once per full 32-bit wrap (~6.2h at 192kHz).</summary>
public sealed class AndroidPcmQueueCounter
{
    private long _written, _played;
    private uint _lastHead;
    public void Reset(uint playbackHead)
    { _written = _played = 0; _lastHead = playbackHead; }
    public void RecordWritten(int frames)
    {
        if (frames < 0) throw new ArgumentOutOfRangeException(nameof(frames));
        _written = checked(_written + frames);
    }
    public int Pending(uint playbackHead)
    {
        _played += unchecked(playbackHead - _lastHead);
        _lastHead = playbackHead;
        return (int)Math.Clamp(_written - _played, 0L, int.MaxValue);
    }
}
