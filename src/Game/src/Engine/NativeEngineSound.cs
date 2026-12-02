namespace TrainzLab.Engine;

/// <summary>The decoded engine sound creator/updater (native 0x524640).
///
/// Signature 0x524640(member, dt, |speed|); dt is unused. Gate: member+0xb60 == 0 and the
/// 15EngineSoundSpec frame is present. A null voice slot (+0xb8c) is created first: the key is
/// the literal "engine_loop.wav" joined to the frame's +0x20/+0x24 folder, resolved through the
/// resource DB, created by 0x112DD8 and refcount-assigned with 0x51F588; the voice then gets
/// reference distance 50 / max 600, priority 9, loop 1, the member+0xba8 sample rate 22050 and
/// play. Always updated afterwards:
///   rate  = (uint)(((|v| / EngineSpec+0x174) * (member+0xbb4 - 1) + 1) * member+0xba8)
///   b61==0: pitch = clamp(|v| * 0.1, 0, 0.5)
///   b61!=0: pitch = clamp((|v| * 0.5) / EngineSpec+0x174, 0, 0.5)
/// EngineSpec+0x174 is the engine's authored max speed (the port's EngineData.MaxSpeedMps).
/// Captured: +0xb60 = 1 on the 8 powered cars (helper unreached), +0xbb4 = +0xba8 = 0 on 81/81.
/// </summary>
public sealed class NativeEngineSound
{
    public const uint BaseSampleRate = 22050;
    public const float ReferenceDistance = 50f;
    public const float MaximumDistance = 600f;
    public const byte Priority = 9;

    /// <summary>member+0xb8c slot (null = no voice).</summary>
    public string? VoiceKey { get; private set; }
    public uint SampleRate { get; private set; } = BaseSampleRate;
    public float Pitch { get; private set; }
    public uint Rate { get; private set; }
    public int Created { get; private set; }
    public bool Active => VoiceKey is not null;

    public void Update(float speedAbs,float maxSpeed,float bb4,byte b61,
        NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        // ANG1 0x524640 returns before creating a voice when the authored sound lookup is empty.
        if(car.Spec?.VerifiedNoEngineSoundSpec98 == true)return;
        if(!float.IsFinite(speedAbs)||speedAbs<0||!float.IsFinite(maxSpeed)||maxSpeed<=0)
            throw new ArgumentOutOfRangeException(nameof(speedAbs),
                "The engine-sound updater needs a finite |speed| and the authored max speed.");
        if(seam?.StartEngineLoop is null||seam.ResolveEngineLoop is null||
            seam.UpdateEngineLoop is null)
            throw new NotSupportedException(
                "No producer bound for the engine-sound seam (0x524640): the EngineSoundSpec "+
                "resource database / engine_loop.wav sample and the voice host are missing.");
        if(VoiceKey is null)
        {
            string clip=seam.ResolveEngineLoop(car)
                ?? throw new NotSupportedException(
                    "No producer bound for the EngineSoundSpec sample engine_loop.wav for "+
                    "car '"+car.SourceKey+"'; the captured engine folders contain no such sample.");
            seam.StartEngineLoop(clip,car,BaseSampleRate,0f);
            VoiceKey=clip;SampleRate=BaseSampleRate;Created++;
        }
        Rate=(uint)(((speedAbs/maxSpeed)*(bb4-1f)+1f)*SampleRate);
        Pitch=b61==0
            ? Math.Clamp(speedAbs*0.1f,0f,0.5f)
            : Math.Clamp(speedAbs*0.5f/maxSpeed,0f,0.5f);
        seam.UpdateEngineLoop(car,Rate,Pitch);
    }

    /// <summary>Release the +0xb8c voice through the decoded vtable+0x18 destructor.</summary>
    public void Release(NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if(VoiceKey is null)return;
        if(seam?.ReleaseEngineLoop is null)
            throw new NotSupportedException(
                "No producer bound for the engine voice release (member+0xb8c, vtable+0x18).");
        seam.ReleaseEngineLoop(car);
        VoiceKey=null;
        Released++;
    }

    public int Released { get; private set; }
}
