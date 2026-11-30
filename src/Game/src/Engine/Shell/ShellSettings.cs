using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

/// <summary>record70 w1-shell prototype: persistent player settings. Every
/// preference is applied by the actual settings consumers (audio, camera, UI,
/// platform swap interval and typed renderer visibility). Unknown serialized
/// owners survive updates; unsupported controls must not accept no-ops.
///
/// SETTINGS-1 adds the original driver-settings units/derailment enums on top
/// of the existing effective values. The original StartupOptions rule keeps
/// <c>m_useMetric</c> as 0 imperial / 1 metric / 2 "same as surveyor"; the
/// original page labels those values Default, Metric and Imperial. MetricUnits
/// stays the effective boolean every consumer already reads, so older settings
/// files and tools that only write MetricUnits keep working.</summary>
public sealed class ShellSettings
{
    public const string UnitsDefault = "Default";
    public const string UnitsMetric = "Metric";
    public const string UnitsImperial = "Imperial";
    public const string DerailNone = "None";
    public const string DerailArcade = "Arcade";
    public const string DerailRealistic = "Realistic";

    public string Schema { get; set; } = "record70-w1-shell-settings/1";
    /// <summary>Effective unit consumer (kept from the earlier schema). Always
    /// true/false; <see cref="UnitMode"/> is the original three-way preference.
    /// Writing the boolean directly (older tools/scenarios) moves the preference
    /// to Metric or Imperial so the two can never disagree.</summary>
    private bool _metricUnits = true;
    public bool MetricUnits
    {
        get => _metricUnits;
        set
        {
            _metricUnits = value;
            if (!value) UnitMode = UnitsImperial;
            else if (UnitMode == UnitsImperial) UnitMode = UnitsMetric;
        }
    }
    /// <summary>Original units preference: Default (same as Surveyor), Metric or
    /// Imperial. Fresh settings start at Default; files written before this
    /// field existed are migrated from <see cref="MetricUnits"/>.</summary>
    public string UnitMode { get; set; } = UnitsDefault;
    /// <summary>Original derailment realism preference: None, Arcade or Realistic.
    /// Stored and shown; the port has no derail-warning producer yet (see
    /// SettingsUi's named producer note).</summary>
    public string DerailMode { get; set; } = DerailNone;
    public float FieldOfView { get; set; } = 60f;
    // Retained verbatim for legacy schema/profile compatibility; Android UI now follows ResolutionScaling.
    public float HudScale { get; set; } = 1f;
    public bool AutoPauseOnFocusLoss { get; set; } = true;
    public bool Shadows { get; set; } = true;

    // build97-fix10: Video "Low-end device mode" (original vehicle LOD + lighter loading); the static flag follows it.
    public bool LowEndDevice97f10 { get; set; }
    // fix6 (user 6 Nov): VSync is always on for phones and its control is hidden there.
    private bool _vsync = true;
    public bool VSync { get => _vsync || MobileDisplayPolicy; set => _vsync = value; }
    private int _mobileFrameRate98;
    public int MobileFrameRate98
    {
        get => _mobileFrameRate98;
        set => _mobileFrameRate98 = value is 30 or 60 ? value : 0;
    }
    [JsonIgnore] internal int MobileFrameTarget98 => MobileFrameRate98 != 0 ? MobileFrameRate98 : LowEndDevice97f10 ? 30 : 60;
    /// <summary>fix6 (user 6 Nov): phones cannot draw the unlimited world. Their draw distance is 500-4000 m in
    /// 500 m steps (default 3000 m; the old unlimited default moves to it) and fog follows it in proportion,
    /// fog = 1000 m / distance: 500 m = 2.0, 1000 m = 1.0, 2000 m = 0.5, 4000 m = 0.25. Desktop is unchanged.</summary>
    // TRAINZLAB_MOBILE_DISPLAY_TEST=1 applies the phone policy on desktop for checks only.
    private static readonly bool MobileDisplayTest927=Environment.GetEnvironmentVariable("TRAINZLAB_MOBILE_DISPLAY_TEST")=="1";
    [JsonIgnore] public static bool MobileDisplayPolicy => OperatingSystem.IsAndroid() || MobileDisplayTest927;
    public const float MobileMinimumDrawDistance = 500f, MobileMaximumDrawDistance = 4000f, MobileDefaultDrawDistance = 3000f;
    public static float MobileDrawDistance(float metres)
    {
        if (!float.IsFinite(metres) || metres <= 0) return MobileDefaultDrawDistance;
        if (metres >= MobileMaximumDrawDistance) return MobileMaximumDrawDistance;
        return Math.Max(MobileMinimumDrawDistance, MathF.Round(metres / 500f) * 500f);
    }
    public static float MobileFogForDistance(float metres) => Math.Clamp(1000f / MobileDrawDistance(metres), .25f, 2f);
    public float SoundVolume { get; set; } = 1f;
    /// <summary>build94 Video detail levels: 0 Low, 1 Medium, 2 High (default, unchanged look).</summary>
    public int SceneryDetail94 { get; set; } = 2;
    public int TrackDetail94 { get; set; } = 2;
    [JsonExtensionData]
    public Dictionary<string,JsonElement>? AdditionalSettings { get; set; }
    [JsonConverter(typeof(ChunkDistanceConverter136))]
    public float RenderChunkDistanceMetres { get; set; } = MobileDisplayPolicy ? MobileDefaultDrawDistance : 0f;
    [JsonConverter(typeof(ChunkCullingConverter136))]
    public bool RenderChunkCullingEnabled { get; set; }
    [JsonConverter(typeof(FogDensityConverter136))]
    public float FogDensityMultiplier { get; set; } = MobileDisplayPolicy ? MobileFogForDistance(MobileDefaultDrawDistance) : 1f;
    public bool Sound3D { get; set; } = true;
    /// <summary>Original Android three-position Video control. The persisted
    /// normalized preference remains compatible: 0=Off (native1), .5=Fast
    /// (native2), 1=Faster (native3). Native1bbf1c publishes (setting-1)*.5
    /// through JNI; original DEX getInitResScale maps it to a framebuffer ratio.
    /// Desktop defaults to Default/native1. Fresh Android settings use Faster/native3;
    /// deserialization preserves every explicit saved ResolutionScaling value.
    /// Explicit saved Fast/Faster preferences remain compatible. Original DEX
    /// getUserResScale returns-1 when absent (a separate automatic area policy).
    /// See artifacts/ui-completion78-20261025/compositor-contract.</summary>
    public float ResolutionScaling { get; set; } = MobilePreset88.InitialResolution(OperatingSystem.IsAndroid());
    [JsonIgnore]
    public int NativeResolutionSetting => NativeSettingsSlider.ResolutionSetting(ResolutionScaling);
    [JsonIgnore]
    public string ResolutionScalingLabel => NativeResolutionSetting switch{1=>"Default",2=>"Fast",_=>"Faster"};
    /// <summary>Original Trainz subclass returns minimum screen height600;
    /// Java getInitResScale's explicit user branch returns this ratio on both
    /// axes. SurfaceHolder.setFixedSize changes world and UI together at startup;
    /// the renderer retains that startup preference until the next launch.</summary>
    public float ResolutionScaleFactor(int screenHeight)
        => ResolutionScaleFactor(screenHeight, NativeResolutionSetting);

    internal int WorldResolutionSetting98(bool launchOwned, int startup, ShellSettings? beforeDialog)
        => launchOwned ? startup : (beforeDialog ?? this).NativeResolutionSetting;

    public static float ResolutionScaleFactor(int screenHeight, int nativeSetting)
    {
        const int minimumHeight=600;
        if(screenHeight<=minimumHeight)return 1;
        float normalized=(Math.Clamp(nativeSetting,1,3)-1)*.5f;
        float reduction=normalized*(screenHeight-minimumHeight);
        float fraction=reduction/screenHeight;
        return 1-fraction;
    }
    public bool SwapFreeCameraMouseButtons { get; set; }
    /// <summary>Optional PC fly controls. The default uses the original held
    /// terrain destination; Rotate always turns without translating.</summary>
    public bool FreeCameraKeyboardFly { get; set; }
    /// <summary>Original driver-minimap categories, keyed by their visible
    /// source labels. Missing keys retain the original default (Gradients and
    /// Triggers off; the remaining categories on).</summary>
    public Dictionary<string,bool> MapDisplayOptions { get; set; } = new();
    /// <summary>Last menu position, mirroring the original
    /// RoutesMenuSettingsLibrary SaveSettings/LoadSettings semantics.</summary>
    public string? LastRouteId { get; set; }
    public string? LastSessionId { get; set; }

    public static string PathFor(string? stateDir) => Path.Combine(PlayerDataLayout98.Settings(stateDir), "settings.json");

    /// <summary>The original units preference. A Default preference resolves to
    /// the port's application default (metric) because Surveyor, the original
    /// provider of the "same as surveyor" value, is not implemented.</summary>
    public string EffectiveUnitMode => UnitMode ?? (MetricUnits ? UnitsMetric : UnitsImperial);

    public static string NormaliseUnitMode(string? mode) => mode switch
    {
        UnitsMetric => UnitsMetric,
        UnitsImperial => UnitsImperial,
        _ => UnitsDefault,
    };

    public static string NormaliseDerailMode(string? mode) => mode switch
    {
        DerailArcade => DerailArcade,
        DerailRealistic => DerailRealistic,
        _ => DerailNone,
    };

    /// <summary>Selects one of the original three unit values and keeps the
    /// effective boolean in step. Default follows the port default (metric).</summary>
    public void SetUnitMode(string mode)
    {
        UnitMode = NormaliseUnitMode(mode);
        MetricUnits = UnitMode != UnitsImperial;
    }

    /// <summary>Cycles Default -> Metric -> Imperial -> Default, the original
    /// order of <c>m_useMetric</c> (2 -> 1 -> 0 -> 2 is the reverse listing
    /// order; the page lists Default/Metric/Imperial).</summary>
    public string CycleUnitMode()
    {
        string next = EffectiveUnitMode switch
        {
            UnitsDefault => UnitsMetric,
            UnitsMetric => UnitsImperial,
            _ => UnitsDefault,
        };
        SetUnitMode(next);
        return next;
    }

    public void SetDerailMode(string mode) => DerailMode = NormaliseDerailMode(mode);

    /// <summary>Copies the preference fields of a saved settings profile onto
    /// this instance without touching the last menu position.</summary>
    public void CopyPreferencesFrom(ShellSettings other)
    {
        UnitMode = NormaliseUnitMode(other.UnitMode);
        MetricUnits = UnitMode != UnitsImperial;
        DerailMode = NormaliseDerailMode(other.DerailMode);
        FieldOfView = other.FieldOfView;
        HudScale = other.HudScale;
        AutoPauseOnFocusLoss = other.AutoPauseOnFocusLoss;
        Shadows = other.Shadows;
        LowEndDevice97f10 = other.LowEndDevice97f10; // build97-fix10
        VSync = other.VSync;
        MobileFrameRate98 = other.MobileFrameRate98;
        SoundVolume = other.SoundVolume;
        Sound3D = other.Sound3D;
        ResolutionScaling = other.ResolutionScaling;
        SwapFreeCameraMouseButtons = other.SwapFreeCameraMouseButtons;
        FreeCameraKeyboardFly = other.FreeCameraKeyboardFly;
        MapDisplayOptions = new(other.MapDisplayOptions);
        RenderChunkDistanceMetres = other.RenderChunkDistanceMetres;
        SceneryDetail94 = other.SceneryDetail94;
        TrackDetail94 = other.TrackDetail94;
        RenderChunkCullingEnabled = other.RenderChunkCullingEnabled;
        FogDensityMultiplier = other.FogDensityMultiplier;
        if(other.AdditionalSettings is not null)
        {
            AdditionalSettings ??= new(StringComparer.Ordinal);
            foreach(var pair in other.AdditionalSettings)AdditionalSettings[pair.Key]=pair.Value.Clone();
        }
    }

    /// <summary>Repairs values loaded from disk: unknown unit/derail strings fall
    /// back to the original defaults and the effective boolean follows the
    /// preference.</summary>
    public void Normalise()
    {
        UnitMode = NormaliseUnitMode(UnitMode);
        DerailMode = NormaliseDerailMode(DerailMode);
        MetricUnits = UnitMode != UnitsImperial;
        SoundVolume = float.IsFinite(SoundVolume)
            ? Math.Clamp(SoundVolume, 0f, 1f) : 1f;
        if (!float.IsFinite(FieldOfView)) FieldOfView = 60f;
        if (!float.IsFinite(HudScale)) HudScale = 1f;
        MapDisplayOptions ??= new();
        if(!float.IsFinite(RenderChunkDistanceMetres)||RenderChunkDistanceMetres<0)RenderChunkDistanceMetres=0;
        SceneryDetail94=Math.Clamp(SceneryDetail94,0,2);TrackDetail94=Math.Clamp(TrackDetail94,0,2);
        FogDensityMultiplier=float.IsFinite(FogDensityMultiplier)?Math.Clamp(FogDensityMultiplier,0,2):1;
        if(MobileDisplayPolicy)
        {
            RenderChunkDistanceMetres=MobileDrawDistance(RenderChunkDistanceMetres);
            FogDensityMultiplier=MobileFogForDistance(RenderChunkDistanceMetres);
            _vsync=true;
        }
        ResolutionScaling = float.IsFinite(ResolutionScaling)
            ? (NativeSettingsSlider.ResolutionSetting(ResolutionScaling)-1)*.5f : 0f;
    }

    public static ShellSettings Load(string? stateDir)
    {
        try
        {
            string path = PathFor(stateDir);
            if (!File.Exists(path))
                return new ShellSettings();
            return ReadSettingsDocument98(File.ReadAllText(path)) ?? new ShellSettings();
        }
        catch
        {
            return new ShellSettings();
        }
    }

    internal static ShellSettings? ReadSettingsDocument98(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var loaded = JsonSerializer.Deserialize<ShellSettings>(json);
        if (loaded is null)
            return null;
        // The explicit mode wins regardless of JSON property order. Fall
        // back to the old effective flag only when the document contains it.
        if (root.TryGetProperty(nameof(UnitMode), out var units) && units.ValueKind == JsonValueKind.String)
            loaded.UnitMode = NormaliseUnitMode(units.GetString());
        else if (root.TryGetProperty(nameof(MetricUnits), out _))
            loaded.UnitMode = loaded.MetricUnits ? UnitsMetric : UnitsImperial;
        else
            loaded.UnitMode = UnitsDefault;
        loaded.Normalise();
        return loaded;
    }

    public void Save(string? stateDir)
    {
        string path = PathFor(stateDir);
        ReplaceSettingsDocument98(path, JsonSerializer.Serialize(this,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    internal static void ReplaceSettingsDocument98(string path, string document)
    {
        string stage = Path.Combine(Path.GetDirectoryName(path)!, $".settings-{Guid.NewGuid():N}.tmp");
        bool ownsStage = false;
        try
        {
            using (var file = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsStage = true;
                using var writer = new StreamWriter(file);
                writer.Write(document);
            }
            File.Move(stage, path, true);
            ownsStage = false;
        }
        finally
        {
            if (ownsStage)
                try { File.Delete(stage); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                { DebugLog.Add(DebugSeverity.Warning, "settings", error.Message); }
        }
    }
}
