namespace TrainzLab.Engine;

/// <summary>The audio host seam for the decoded member sound helpers. The native helpers
/// create/release SoundManagerSoundOpenAL voices through the engine's sound factory; the port
/// hosts those voices in its AudioEngine (OpenAL) and, for the horn path, resolves the
/// original hornsound kuid through horn_mapping.json (hornsounds/consist_horn/vehicle_horn).
///
/// Every delegate is supplied by the window that owns the audio engine; a missing seam is a
/// named fail-before-mutate boundary, never an empty callback.</summary>
public sealed class NativeAudioSeam
{
    /// <summary>Resolve the original hornsound logical id for a car (0x82ad58-style
    /// EngineSoundSpec/HornSoundSpec kuid join; null when no mapping exists).</summary>
    public required Func<Train,TrainVehicle,string?> ResolveHorn { get; init; }
    /// <summary>Start the horn voice (vtable +0x10 play; the decoded creation stores the
    /// voice at member+0xb9c and sets member+0xb98).</summary>
    public required Action<string,TrainVehicle> StartHorn { get; init; }
    /// <summary>Release the horn voice (vtable +0x3c(700) = 700 ms fade).</summary>
    public required Action<TrainVehicle> StopHorn { get; init; }
    /// <summary>Clear the horn/loco pulse at manager+0x193 (the link's +0xf3 byte) when the
    /// horn stops.</summary>
    public required Action<Train> ClearHornPulse { get; init; }
    /// <summary>Resolve the announcement clip for a state (-1 piston_stroke4, 0 fast,
    /// 1 med, 2 slow) through the car's EngineSoundSpec folder (0x82AD58 key join).</summary>
    public Func<TrainVehicle,int,string?>? ResolveAnnouncement { get; init; }
    /// <summary>Create/play the looping announcement voice (0x112DD8; pitch 0.5, loop 1,
    /// 22050 Hz, fade-in 2000).</summary>
    public Action<string,TrainVehicle>? StartAnnouncement { get; init; }
    /// <summary>Release the announcement voice with the decoded fade (2000, or 3000 when
    /// speeding away).</summary>
    public Action<TrainVehicle,float>? StopAnnouncement { get; init; }
    /// <summary>Resolve the EngineSoundSpec sample "engine_loop.wav" for the member's engine
    /// sound folder (0x82AD58 key join; the sample is absent from the captured engine folders).</summary>
    public Func<TrainVehicle,string?>? ResolveEngineLoop { get; init; }
    /// <summary>Create/play the engine loop voice (0x112DD8; reference distance 50, max 600,
    /// loop 1, sample rate 22050).</summary>
    public Action<string,TrainVehicle,uint,float>? StartEngineLoop { get; init; }
    /// <summary>Set the engine loop sample rate (vtable+0x34) and pitch (vtable+0x1c).</summary>
    public Action<TrainVehicle,uint,float>? UpdateEngineLoop { get; init; }
    /// <summary>Release the engine loop voice (vtable+0x18 destructor; member+0xb8c slot clear).</summary>
    public Action<TrainVehicle>? ReleaseEngineLoop { get; init; }
    /// <summary>Resolve a steam key (steam_loop.wav, steam_loop_med.wav, smoke_stack_hiss.wav,
    /// piston_stroke1..4.wav) for the car's EngineSoundSpec steam folder.</summary>
    public Func<TrainVehicle,string,string?>? ResolveSteamClip { get; init; }
    /// <summary>Whether the med-loop sample exists for the car (the 0x524a30 presence probe).</summary>
    public Func<TrainVehicle,string,bool>? SteamClipExists { get; init; }
    /// <summary>Opt-in production content repair for the shipped missing-medium
    /// steam set. Exact original updater fixtures leave this false. Clears only
    /// a duplicated one-shot fallback loop alias, without stopping its tail.</summary>
    public bool RepairMissingSteamMediumFallback {get;init;}
    /// <summary>Create a steam voice with the decoded reference distance, loop flag and rate.
    /// Kind is "steam", "piston" or "smoke".</summary>
    public Action<TrainVehicle,string,string,float,bool,uint>? StartSteamVoice { get; init; }
    internal Action<TrainVehicle, string, string, float, float, bool, uint, float>? StartNumberedSteamVoice98 { get; init; }
    /// <summary>Set the decoded vtable+0x34 sample rate on a steam voice kind.</summary>
    public Action<TrainVehicle,string,uint>? SetSteamRate { get; init; }
    /// <summary>Set decoded vtable+0x1c gain on a steam voice kind. The historical
    /// property name is retained; sample rate/pitch uses SetSteamRate.</summary>
    public Action<TrainVehicle,string,float>? SetSteamPitch { get; init; }
    /// <summary>Release a steam voice kind (vtable+0x3c fade ms; -1 = slot clear without a
    /// vtable release, used for the piston slot).</summary>
    public Action<TrainVehicle,string,float>? ReleaseSteamVoice { get; init; }
    /// <summary>Original global audio-disabled gate and source safety voice
    /// factory. Model-ready/secondary callback scheduling is a separate owner.</summary>
    public Func<bool>? AudioDisabled {get;init;}
    public Func<TrainVehicle,NativeSteamSafetySound.IVoice?>? CreateSteamSafetyVoice {get;init;}
}
