namespace TrainzLab.Engine;

/// <summary>vehicle +0x9b0: the derail byte the post callbacks gate on.
///
/// The captured cars all read 0 (none derailed), and the first post callback returns early
/// from its coupler-clearing branch when it is zero. The byte's producer is the world's
/// derail owner (the script API's Train::Derail and contact derailment write it); the store
/// keeps the byte and exposes its receiver rather than inventing a derail rule here.</summary>
public sealed class NativeVehicleDerailState
{
    private byte _derailed;
    private readonly Func<byte>? _read;
    private readonly Action<byte>? _write;

    /// <summary>Production binds the same +0x9b0 store read by manager movement
    /// and traversal failure. Standalone component owners retain their own byte.
    /// Supplying only one side would silently fork read and write ownership.</summary>
    public NativeVehicleDerailState(Func<byte>? read = null,Action<byte>? write = null)
    {
        if ((read is null) != (write is null))
            throw new ArgumentException("Derail alias requires both read and write owners.");
        _read=read;_write=write;
    }

    /// <summary>vehicle +0x9b0.</summary>
    public byte Derailed => _read?.Invoke() ?? _derailed;

    public Action<byte> Receiver => value =>
    {
        if (_write is not null) _write(value);
        else _derailed=value;
    };

    public bool Read() => Derailed != 0;
}
