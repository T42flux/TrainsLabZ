namespace TrainzLab.Engine;

/// <summary>The member's actor +0x8d0 audio-admission flag.
///
/// The decoded nearest-member audio selection (0x5804e0..0x580888) skips any member whose
/// flag is nonzero - it is not a derailment byte (+0x9b0 is separate) and it gates the wheel
/// audio loop too. The chain's per-vehicle <c>AudioSelectionFlag</c> member is this store: a
/// byte owned by the car, with a receiver for the owner that sets the admission policy.
///
/// The captured/native initial state is 0 (admitted); the store starts there and the
/// application's audio policy may exclude a car by writing a nonzero flag. The store does
/// not compute the policy any more than the stop-request store computes its gate.</summary>
public sealed class NativeActorAudioAdmission
{
    /// <summary>The +0x8d0 flag: 0 admits the member to nearest-member audio selection.</summary>
    public byte Flag { get; private set; }

    /// <summary>The receiver for the owning audio policy.</summary>
    public Action<byte> Receiver {get;}
    public NativeActorAudioAdmission()=>Receiver=Publish;
    private void Publish(byte value)=>Flag=value;

    /// <summary>Read the current flag (the chain's AudioSelectionFlag surface).</summary>
    public byte Read() => Flag;
}
