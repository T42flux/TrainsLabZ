using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Engine controls object member+0x40c owns: the raw +0x1f8 word SecondPost copies
/// into member+0x6b4 and the +0x200 double fuel mass (grams; 6,215,600 on the captured
/// powered cars). Do not confuse +0x200 with the loaded specification's 0x168 field.</summary>
public sealed class NativeEngineControlsState
{
    public uint Word1f8 { get; private set; }        // +0x1f8 (captured 0 or 4)
    public double Fuel { get; private set; }         // +0x200 double (grams)
    public Action<uint> Word1f8Receiver => value => Word1f8=value;
    public Action<double> FuelReceiver => value => Fuel=value;
}

/// <summary>The five embedded DiscreetRampingSound parameter words at member+0x5e0,
/// +0x674, +0x708, +0x79c and +0x830 (stride 0x94; each object's word at +0x40).
/// SecondPost's step 9/12/13 stores are bit stores into channels 0..3; the fifth
/// (+0x870) was not reached by the decoded callback.</summary>
public sealed class NativeMemberSoundChannels
{
    public const int Count = 5;
    private readonly uint[] words = new uint[Count];
    private static int Checked(int channel) => channel>=0&&channel<Count
        ? channel
        : throw new ArgumentOutOfRangeException(nameof(channel));
    public uint GetBits(int channel) => words[Checked(channel)];
    public float GetFloat(int channel) => BitConverter.UInt32BitsToSingle(words[Checked(channel)]);
    public void SetBits(int channel,uint bits) => words[Checked(channel)]=bits;
    public void SetFloat(int channel,float value) => words[Checked(channel)]=BitConverter.SingleToUInt32Bits(value);
}

/// <summary>Member sound voices and their small state flags (member+0xb8c engine sound,
/// +0xb94 announcement, +0xb9c horn, +0xbac, +0xc14 release slot). The decoded callback
/// only releases voices; creating one goes through the sound factory, which the port has
/// not bound, so a non-null slot is a named fail-before-mutate boundary.</summary>
public sealed class NativeMemberVoices
{
    public object? EngineSound { get; set; }         // +0xb8c
    public object? Announcement { get; set; }        // +0xb94
    public object? Horn { get; set; }                // +0xb9c
    public object? Extra { get; set; }               // +0xbac
    public object? ReleaseSlot { get; set; }         // +0xc14
    /// <summary>member+0xbc8: the optional audio receiver whose enable state follows the
    /// horn enter/leave gating (helper 0x288718; captured null on 81/81).</summary>
    public NativeAudioReceiver? Receiver { get; set; } // +0xbc8
    public float? HornValue { get; set; }            // +0xb24 (null = producer unbound)
    public byte HornSounding { get; set; }           // +0xb98
    public byte AnnounceState { get; set; }          // +0xb90
}

/// <summary>Front/rear gap sign state machines (member+0x498 / +0x4c8, values -1/0/+1)
/// against the coupled gap doubles and the 0.08 slack limit (member+0x4ec).</summary>
public sealed class NativeGapSigns
{
    public int Front { get; set; }                   // +0x498
    public int Rear { get; set; }                    // +0x4c8
    public const float SlackLimit = 0.08f;           // +0x4ec, verified by Vehicle reset 0x51df70
    public const float Threshold = 0.01f;            // pool 0x5428c0
}

/// <summary>Member +0xaac..+0xab8: the previous-frame copy of the attitude group
/// +0xc4..+0xd0. The port's source is the body pose's orientation (the same attitude the
/// physics owner publishes).</summary>
public sealed class NativePreviousAttitude
{
    public uint W { get; private set; }
    public uint X { get; private set; }
    public uint Y { get; private set; }
    public uint Z { get; private set; }
    public void CopyFrom(Quaternion orientation)
    {
        W=BitConverter.SingleToUInt32Bits(orientation.W);
        X=BitConverter.SingleToUInt32Bits(orientation.X);
        Y=BitConverter.SingleToUInt32Bits(orientation.Y);
        Z=BitConverter.SingleToUInt32Bits(orientation.Z);
    }
}

/// <summary>member+0xac4: the 3-stage random-walk sway oscillator (native 0x17cb20).
/// Extracted pool constants: the position low-pass is 0.005 / 0.995, the p2 clamp constant
/// is 0.0, and the byte at +0x10 selects clamp [0,1] (0, captured) or wrap [0,1). The
/// oscillator initialises to (1,0,0,rate=0,wrap=0,p5=-0.5) - the captured state on all 81
/// cars - and its random input is rand(-0.5, 0.5) from the engine RNG.</summary>
public sealed class NativeMemberSway
{
    public float P0 { get; private set; } = 1f;
    public float P1 { get; private set; }
    public float P2 { get; private set; }
    public float Rate { get; private set; }
    public byte Wrap { get; private set; }
    public float P5 { get; private set; } = -0.5f;

    /// <summary>0x17cae8: store the target rate at +0xc.</summary>
    public void SetRate(float rate)
    {
        if (!float.IsFinite(rate)) throw new ArgumentOutOfRangeException(nameof(rate));
        Rate = rate;
    }

    /// <summary>0x17cb20: one integration step. <paramref name="randomUnit"/> returns the
    /// engine RNG sample in [-0.5, 0.5].</summary>
    public void Integrate(float dt, Func<float> randomUnit)
    {
        ArgumentNullException.ThrowIfNull(randomUnit);
        if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
        float a = dt * Rate;
        float delta = randomUnit();
        if (!float.IsFinite(delta)) throw new ArgumentOutOfRangeException(nameof(randomUnit));
        P0 = Math.Clamp(P0 + (delta - P5), -1f, 1f);          // p[0]
        P1 = Math.Clamp(P1 + a * P0, -1f, 1f);               // p[1]
        P2 += a * P1;                                        // p[2]
        if (Wrap != 0)
        {
            while (P2 < 0f) P2 += 1f;
            while (P2 > 1f) P2 -= 1f;
        }
        else P2 = Math.Clamp(P2, 0f, 1f);
        P5 = (P2 - 0.5f) * 0.005f + P5 * 0.995f;             // p[5]
    }
}

/// <summary>SecondPost inputs whose producers are not assembled in the port yet. When a
/// provider is absent the callback names that producer before mutating instead of
/// defaulting a value. Host verification supplies explicit fixtures.</summary>
public sealed class NativeSecondPostInputs
{
    /// <summary>Engine controls (+0x1f8 word, +0x200 fuel double) per car.</summary>
    public Func<TrainVehicle,NativeEngineControlsState>? EngineControls { get; init; }
    /// <summary>member+0xb60 authored EngineSoundSpec.isramping byte. Historical
    /// property name retained for source compatibility; this is not ignition.</summary>
    public Func<TrainVehicle, bool>? HasPreparedEngineTransitions98 { get; init; }
    public Func<TrainVehicle,byte>? EngineStarted { get; init; }
    public Func<TrainVehicle,byte>? EngineFading {get;init;}
    public Func<TrainVehicle,float>? EngineSpeedup {get;init;}
    /// <summary>member+0x420 sound-active byte (0 on all 81 captured cars).</summary>
    public Func<TrainVehicle,byte>? SoundActive { get; init; }
    /// <summary>Source steam spec/direct-drive metadata; live phase is explicitly
    /// adapted from native travel until the original animation owner is ported.</summary>
    public NativeSteamRuntimeCatalog? SteamCatalog {get;init;}
    public NativeProductCatalog? ProductCatalog {get;init;}
    /// <summary>member+0xb24 horn property value (0 on all 81 captured cars).</summary>
    public Func<TrainVehicle,float>? HornValue { get; init; }
    /// <summary>manager+0x198 bell on/off byte (0 on all captured managers).</summary>
    public Func<Train,byte>? BellOn { get; init; }
    /// <summary>Live per-car manager lookup after coupling/splitting. Older
    /// component hosts may retain their explicit Train provider.</summary>
    public Func<TrainVehicle,byte>? MemberBellOn83 { get; init; }
    /// <summary>physics owner byte +0x18 (0 on all 81 captured cars; name Unverified).</summary>
    public Func<TrainVehicle,byte>? PhysicsChannel { get; init; }
    /// <summary>world+0x49c derail-warning severity mode (1 on the captured world).</summary>
    public Func<int>? WorldInteractionMode { get; init; }
    /// <summary>world+0x718 queued-event non-empty byte (0 on the captured world).</summary>
    public Func<byte>? WorldQueueBusy { get; init; }
    /// <summary>The engine RNG sample in [-0.5, 0.5] used by the sway oscillator.</summary>
    public Func<float>? RandomUnit { get; init; }
    /// <summary>Per-manager observed slot (manager+0x94/+0x98/+0x9c) for the deferred action.</summary>
    public Func<Train,NativeManagerDeferredSlot>? DeferredSlot { get; init; }
    /// <summary>The global audio gate byte (rel 0xF118BC; the event plays when zero).</summary>
    public Func<byte>? AudioGate { get; init; }
    /// <summary>The global audio clock in seconds (rel 0xF24450; captured 3063.127197265625).</summary>
    public Func<double>? AudioClock { get; init; }
    /// <summary>The world frame time in seconds, single precision (native 0xF26450; the value
    /// the captured world carries is 3063.127197265625). This is the clock the stepped-level
    /// helpers 0x51dc90/0x51de18 read; SecondPost's force-enabled step 9 requires it. It is a
    /// separate producer from <see cref="AudioClock"/> because the helpers read the frame time
    /// directly, and the captured equality of the two values is a scene fact, not an identity
    /// the port relies on.</summary>
    public Func<float>? Clock { get; init; }
    /// <summary>The engine RNG variant for the slack clip, rand(0,3).</summary>
    public Func<int>? SlackVariant { get; init; }
    /// <summary>member+0xb5c per-member enable byte (captured 1).</summary>
    public Func<TrainVehicle,byte>? SlackEnabled { get; init; }
    /// <summary>Play the decoded slack clip variant for the member (resolves the port's
    /// fx_slack0..2 through the real audio engine).</summary>
    public Action<TrainVehicle,int>? PlaySlack { get; init; }
}
