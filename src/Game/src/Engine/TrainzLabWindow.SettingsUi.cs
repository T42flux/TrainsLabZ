using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>SETTINGS-1/REF-2: the original settings screens.
///
/// Two original surfaces are covered here, kept visually separate:
///  * the "Trainz Settings" dialog. SETTINGS-REF-2 re-measures the user-supplied
///    frames (`Settings\\General\\...13-17-53-358`, `Settings\\Sound\\
///    ...19-36-45-881`, `Settings\\Video\\...19-36-47-836`; the two Driver
///    captures show the same modal) and reproduces their geometry: two recessed
///    wells, 48.4-unit category rows with separate icon plates, the exact four
///    descriptions and selected/even/odd category row colours, the
///    General Planet Auran block with exactly two message lines, the Sound page
///    `Sound Volume:` tick slider ending `max` plus the green `Enable 3D sound
///    effects:` check, and the Video page `Resolution Scaling:` slider ending
///    `Faster` with its restart note. The six port-only display controls that
///    previously sat on the Video page are gone; Surveyor stays a placeholder by
///    instruction.
///  * the driver settings page. InterfaceText.txt's driver strings
///    ($stng_units_lbl/_tt, $drvr_settings_units_*, $stng_drail_lbl/_tt,
///    $drvr_settings_derail_*, $drvr_settings_saved_list_lbl and its
///    Load/Save/Delete labels and delete warning) plus the original
///    StartupOptions rule (0 imperial / 1 metric / 2 same as surveyor,
///    World1.SetDerailLevel 0/1/2) define this page. It stays reachable from the
///    browser's "Driver Settings..." popup entry; the driver's own "Options..."
///    opens the frame-faithful Trainz Settings dialog exactly like the reference
///    (the split is flagged for user confirmation in the receipt).
///
/// The reference frames do not show the driver settings page, so its layout is
/// marked unverified in the receipt; its labels and values are the original
/// string table's. No engine addresses are drawn on either surface.</summary>
public sealed partial class TrainzLabWindow
{
    private static readonly string[] SettingsTabLabels =
    {
        "General Settings", "Surveyor Settings", "Sound Settings", "Video Settings", "Global Consists", "Debug Settings",
    };
    private static readonly string[] SettingsTabIcons =
    {
        "hud_generalsettings.png", "hud_surveyorsettings.png",
        "hud_soundsettings.png", "hud_videosettings.png", "hud_generalsettings.png", "hud_videosettings.png",
    };
    private static readonly string[] SettingsTabDescriptions =
    {
        "General Trainz settings", "Settings for the Surveyor module.",
        "Sound settings for Trainz", "Graphical detail settings.", "Global consist properties", "Debug settings and debug menu",
    };
    private static readonly string SettingsDeleteWarning =
        "Are you sure you want to delete these settings?";
    private static readonly string SettingsAuranLine1 =
        "No Planet Auran login details set.";
    private static readonly string SettingsAuranLine2 =
        "To create an account please visit the Auran website by tapping here.";
    private static readonly string SettingsVideoRestartNote =
        "Please note that changing the resolution scaling will require a " +
        "restart before taking effect.";
    // Original133ce8 generated HTML: selected#5555EECC, otherwise index
    // parity#EEEEBB80/#DDDDDD80. No visit-history predicate exists here.
    private static readonly Vector4 SettingsCategorySelected = new(85/255f,85/255f,238/255f,204/255f);
    private static readonly Vector4 SettingsCategoryEven = new(238/255f,238/255f,187/255f,128/255f);
    private static readonly Vector4 SettingsCategoryOdd = new(221/255f,221/255f,221/255f,128/255f);
    // Separate Driver Settings controls retain their existing opaque colour.
    private static readonly Vector4 SettingsRowSelected = new(.33f,.33f,.91f,1);
    private static readonly Vector4 SettingsValueFill = new(.08f,.18f,.23f,1);
    private static readonly Vector4 SettingsMuted = new(.72f,.79f,.83f,1);
    private static readonly Vector4 SettingsFieldFill = new(.137f,.243f,.298f,1);
    private static readonly Vector4 SettingsFieldEdge = new(.60f,.67f,.72f,1);
    private static readonly Vector4 SettingsFieldShadow = new(.07f,.12f,.15f,1);
    // Original emitted HTML explicitly selects #FFFFFF/#000000; original
    // General/Sound glyph contexts and packed quads independently carry these
    // exact values. ShellInk's blue tint is a separate desktop palette.
    private static readonly Vector4 SettingsWhiteInk = Vector4.One;
    private static readonly Vector4 SettingsRowInk = new(0f,0f,0f,1f);
    /// <summary>Full-screen scrim behind the Trainz Settings dialog. Reference:
    /// same-scene menu-vs-dialog patch multiplier 0.504 (127,143,151 -> 64,72,76).</summary>
    internal static readonly Vector4 SettingsScrim = new(0f,0f,0f,.50f);
    /// <summary>Retained settings-well diagnostic colour. The checkbox itself
    /// uses the original -3:10202/-3:10203 source textures.</summary>
    internal static readonly Vector4 SettingsTickInset = new(36/255f,62/255f,75/255f,1);
    private const float SettingsBody = .72f;
    private const float SettingsLine = 15.2f;
    // Actual parsed source200x20 object: page330,10 + body170,2, client86,111.
    // Native pointer conversion uses16..184; marks use20..180 and the thumb
    //clamps its centre separately. All use the preserved responsive adapter.
    private const float SettingsSliderDensity = 2.4f/2.58f;
    private const float SettingsSliderLeft = (586f*2.4f-SettingsReferenceX)/2.58f;
    private const float SettingsSliderCentreY = (133f*2.4f-SettingsReferenceY)/2.58f;
    private const float SettingsSliderStart = SettingsSliderLeft+16*SettingsSliderDensity;
    private const float SettingsSliderTravel = 168*SettingsSliderDensity;
    // Original CheckboxHandler -> HTMLWindow.CheckBox resolves the core asset
    // -3:10126 table's -3:10202/on and -3:10203/off. Preserve all 32x32 source
    // texels, including the tick extending above the box. These reference
    // anchors/density are measured HTML-parent adapters, not native DPI proof.

    // Original133ce8 table/cell packets cover the complete300-unit TABS
    // width, including the icon column. Three2/48/2 segments form each row;
    // the one-unit separators before Sound and Video create nonuniform pitch.
    internal const float SettingsRowBandX = (96f*2.4f-SettingsReferenceX)/2.58f;
    internal const float SettingsRowBandWidth = 300f*SettingsNativePixelRatio;
    // Actual generated TABS CustomGlyph quads (native707508): full48x48
    // UV0..1, RGBA1. Client86,111 + TABS10,10; no extra image inset.
    // The four original64x64 Bitmap BGRA pixels match these existing PNGs.
    internal const float SettingsIconPlateX = (96f*2.4f-SettingsReferenceX)/2.58f;
    internal const float SettingsIconSize = 48f*SettingsNativePixelRatio;
    internal const float SettingsTextX = (145f*2.4f-SettingsReferenceX)/2.58f;
    internal const float SettingsRowY0 = (121f*2.4f-SettingsReferenceY)/2.58f;
    internal const float SettingsRowHeight = 52f*SettingsNativePixelRatio;
    internal const float SettingsRowPitch = 52f*SettingsNativePixelRatio;
    /// <summary>Trainz Settings design height (800x469 = reference 1.712 aspect;
    /// 641 px frame height at 1600x763). The previous 480 gave 656 px.</summary>
    internal const float SettingsDialogH = 469f;
    // Actual Simulator4Oct SETT remembered window:50,64..917,580. Native
    // lyrWindowFrame66fd88 emits867x516 with91/45/95/45 borders. Retain the
    // existing SettingsBounds responsive origin/scale for every desktop part;
    // convert source pixels through the SAME reference design transform.
    // These are draw bounds, not visible-alpha or whole-raster acceptance.
    internal const float SettingsNativePixelRatio = 2.4f/2.58f;
    internal const float SettingsReferenceX = 126.84f;
    internal const float SettingsReferenceY = 158.4f;
    internal const float SettingsFrameW = 867f*SettingsNativePixelRatio;
    internal const float SettingsFrameH = 516f*SettingsNativePixelRatio;
    internal const float SettingsFrameDX = (50f*2.4f-SettingsReferenceX)/2.58f;
    internal const float SettingsFrameDY = (64f*2.4f-SettingsReferenceY)/2.58f;
    // Actual Settings lyrDialogOverlay66ea3c: native rect789,516 /120x52,
    // caps40/14/20/24. Embedded buttons40,16 /28x28 and78,16 /28x28.
    // Convert once through the existing responsive Settings adapter.
    internal const float SettingsFooterY = (532f*2.4f-SettingsReferenceY)/2.58f;
    internal const float SettingsFooterSize = 28f*SettingsNativePixelRatio;
    internal const float SettingsFooterCancelSize = SettingsFooterSize;
    internal const float SettingsFooterTickX = (829f*2.4f-SettingsReferenceX)/2.58f;
    internal const float SettingsFooterCancelX = (867f*2.4f-SettingsReferenceX)/2.58f;
    internal const float SettingsFooterCancelY = SettingsFooterY;
    internal const float SettingsRaisedFooterX = (789f*2.4f-SettingsReferenceX)/2.58f;
    internal const float SettingsRaisedFooterY = (516f*2.4f-SettingsReferenceY)/2.58f;
    internal const float SettingsRaisedFooterScale = SettingsNativePixelRatio;

    /// <summary>Actual full-width category row, including its2-unit padding.
    /// Source row starts0/52/105/158 include the two one-unit separators.</summary>
    internal static (float X, float Y, float W, float H) SettingsRowBandRect(int row)
    {
        float top=row switch {0=>0f,1=>52f,2=>105f,3=>158f,4=>211f,5=>264f,
            _=>throw new ArgumentOutOfRangeException(nameof(row))};
        return (SettingsRowBandX,SettingsRowY0+top*SettingsNativePixelRatio,
            SettingsRowBandWidth,SettingsRowHeight);
    }
    internal static Vector4 SettingsCategoryRowColor(int row,bool selected)
    {
        if((uint)row>=SettingsTabLabels.Length)throw new ArgumentOutOfRangeException(nameof(row));
        return selected?SettingsCategorySelected:(row&1)==0?SettingsCategoryEven:SettingsCategoryOdd;
    }
    internal readonly record struct SettingsCategoryPaint(int Row,bool Selected,Vector4 Rgba,int Passes);
    private readonly List<SettingsCategoryPaint> _settingsCategoryPaintDrawn = new();
    internal IReadOnlyList<SettingsCategoryPaint> SettingsCategoryPaintDrawn => _settingsCategoryPaintDrawn;
    internal static (float X, float Y, float W, float H) SettingsIconPlateRect(int row)
    {
        // Source rows have52/53/53 pitch, including authored separators.
        float localY=row switch {0=>2f,1=>54f,2=>107f,3=>160f,4=>213f,5=>266f,
            _=>throw new ArgumentOutOfRangeException(nameof(row))};
        return (SettingsIconPlateX,((121f+localY)*2.4f-SettingsReferenceY)/2.58f,
            SettingsIconSize,SettingsIconSize);
    }
    /// <summary>Source frame draw bounds through the preserved responsive
    /// Settings design adapter. Visible alpha/raster bounds remain separate.</summary>
    internal static (float X, float Y, float W, float H) SettingsDialogRect(
        float w, float h)
    {
        float s = MathF.Min(w * .684f / 800f, h * .86f / 480f);
        return (w*.042f+SettingsFrameDX*s,h*.11f+SettingsFrameDY*s,
            SettingsFrameW*s,SettingsFrameH*s);
    }

    /// <summary>Dialog scale for the AVD-3 acceptance battery.</summary>
    internal float SettingsScreenScale(float w, float h) => SettingsBounds(w, h).S;

    private int _settingsTab;
    private string? _settingsSliderDrag;
    private int _settingsSliderArrow;
    private int _settingsSliderPart=-3;
    private bool _settingsAuranNotice;
    private ShellSettings? _settingsBefore;
    private string? _settingsSelectedProfile;
    private string? _settingsDeleteConfirm;
    private List<string> _settingsProfiles = new();
    private const int DriverSettingsProfilePageSize98=5;
    private int _driverSettingsProfilePage98;
    private int DriverSettingsLastProfilePage98=>Math.Max(0,(_settingsProfiles.Count-1)/DriverSettingsProfilePageSize98);
    private static StringComparer ProfileFileNames98=>OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private void RevealDriverSettingsProfile98()
    {
        int at=_settingsProfiles.FindIndex(name=>ProfileFileNames98.Equals(name,_driverSelectedProfile));
        _driverSettingsProfilePage98=Math.Max(0,at)/DriverSettingsProfilePageSize98;
    }
    private string _settingsProfileStatus = "";
    private readonly List<string> _settingsTextDrawn = new();

    private bool _driverSettingsOpen;
    private ShellSettings? _driverSettingsBefore;
    private string? _driverSelectedProfile;
    private string? _driverDeleteConfirm;
    private string _driverProfileStatus = "";
    private readonly List<string> _driverSettingsTextDrawn = new();

    /// <summary>The non-control labels actually drawn on the open Trainz
    /// Settings dialog, in draw order. The shell acceptance scenario reads this
    /// instead of inferring text from pixels.</summary>
    internal IReadOnlyList<string> SettingsTextDrawn => _settingsTextDrawn;

    /// <summary>The non-control labels actually drawn on the open driver settings
    /// page, in draw order.</summary>
    internal IReadOnlyList<string> DriverSettingsTextDrawn => _driverSettingsTextDrawn;

    private (float X,float Y,float S) SettingsBounds(float w,float h)
    {
        // The same original Trainz Settings window retains its mobile anchor
        // over both browser and Driver. Centering just the Driver instance
        // shifted it by over 200 px at the reference aspect.
        if(BrowserPage || _shellSettingsOpen)
        {
            if(!OperatingSystem.IsAndroid())return (w*.042f,h*.11f,MathF.Min(w*.684f/800,h*.86f/480));
            float mobileScale=MobileUiScale87.DialogScale(w,h,MobileLayoutScale98,SettingsFrameW,SettingsFrameH);
            // Grow from the original anchor, but keep every footer within the
            // logical viewport. This is the SAME transform for art/text/hits.
            return (MathF.Min(w*.042f,w-(SettingsFrameDX+SettingsFrameW)*mobileScale-6),
                MathF.Min(h*.11f,h-(SettingsFrameDY+SettingsFrameH)*mobileScale-6),mobileScale);
        }
        float s=MathF.Min(1.3f,MathF.Min((w-28)/800,(h-28)/480));
        return ((w-800*s)/2,(h-480*s)/2,s);
    }

    /// <summary>Actual source frame draw rectangle of the open Settings dialog.
    /// The existing desktop anchor/scale is shared with controls and labels.</summary>
    internal (float X,float Y,float W,float H) SettingsNativeDialogRect(float w,float h)
    {
        var (x,y,s)=SettingsBounds(w,h);
        return (x+SettingsFrameDX*s,y+SettingsFrameDY*s,SettingsFrameW*s,SettingsFrameH*s);
    }

    /// <summary>Actual Settings199458 well paint bounds after source client
    /// layout: client origin86,111; TABS[6,6,314,403], SETS/GSET[326,6,784,403].
    /// Bounds already include the native4px expansion. Child origin and length
    /// use the same responsive desktop adapter as existing Settings controls.</summary>
    internal (float X,float Y,float W,float H) SettingsSourceWellRect(float w,float h,bool tabs)
    {
        var (x,y,s)=SettingsBounds(w,h);
        float left=tabs?92f:412f,width=tabs?308f:458f;
        return (x+(left*2.4f-SettingsReferenceX)/2.58f*s,
            y+(117f*2.4f-SettingsReferenceY)/2.58f*s,
            width*SettingsNativePixelRatio*s,397f*SettingsNativePixelRatio*s);
    }

    /// <summary>Original General edit-box199458 paint bounds: parent client
    /// origin86,111 plus[562,28/52,750,52/76]. The180x16 HTML object emits
    /// an expanded188x24 source9-slice; preserve the same desktop adapter.</summary>
    internal (float X,float Y,float W,float H) SettingsSourceEditRect(float w,float h,bool password)
    {
        var (x,y,s)=SettingsBounds(w,h);
        float sourceTop=password?163f:139f;
        return (x+(648f*2.4f-SettingsReferenceX)/2.58f*s,
            y+(sourceTop*2.4f-SettingsReferenceY)/2.58f*s,
            188f*SettingsNativePixelRatio*s,24f*SettingsNativePixelRatio*s);
    }

    /// <summary>Original client/glyph coordinates through the same responsive
    /// adapter as the source frame, wells and editors. Source coordinates are
    /// absolute logical pixels, before the matched2.4 density.</summary>
    internal (float X,float Y,float Density) SettingsSourceTextPoint(
        float w,float h,float sourceX,float sourceY)
    {
        var (x,y,s)=SettingsBounds(w,h);
        return (x+(sourceX*2.4f-SettingsReferenceX)/2.58f*s,
            y+(sourceY*2.4f-SettingsReferenceY)/2.58f*s,
            SettingsNativePixelRatio*s);
    }

    private void DrawSettingsSourceFrame(float x,float y,float w,float h,float pixelScale)
    {
        // Complete original66fd88 emits this exact title9-slice and native
        // glyph stream. The867-wide remembered window uses integer plate
        // bounds360..506 and first glyphquad385,3; do not recenter by half a
        // pixel or substitute the PC debug font. Actual title flags are0x101.
        NativeBrowserFrame(x,y,w,h,pixelScale);
        const string title="Trainz Settings";
        SkinSlice("hud_standard-dialog.png",x+360*pixelScale,y,146*pixelScale,21*pixelScale,
            93,154,128,21,10,0,10,0,pixelScale);
        _ui!.AndroidText(x+385*pixelScale,y+3*pixelScale,title,SettingsWhiteInk,pixelScale,1,1,0x101u);
    }

    private bool _settingsResumeDriver88;
    private object? _settingsPauseScene88;
    private bool _settingsPortOptions922;
    // build95 (user): the Global consist properties are part of the normal Trainz Settings; Debug Settings stay behind
    // the main menu's "Debug settings..." entry.
    private int VisibleSettingsCategories922=>_settingsPortOptions922?SettingsTabLabels.Length:5;
    private void OpenPortSettings922()
    {
        _browserPopup=false;
        OpenNativeSettings();
        _settingsPortOptions922=true;
        _settingsTab=5;
    }
    private void OpenNativeSettings()
    {
        if(_shellSettingsOpen)return; // Reentry must not replace the original pause lease/snapshot.
        _settingsResumeDriver88=_shellState==ShellStateKind.Driver;
        _settingsPauseScene88=_scene;
        if(_settingsResumeDriver88)PauseShell("options");
        _settingsAdvancedError136="";_settingsCommitError136="";CaptureSettingsCamera136();
        ResetSettingsEditors();
        OpenLocalSettings93();
        _settingsBefore=JsonSerializer.Deserialize<ShellSettings>(JsonSerializer.Serialize(_shellSettings));
        _settingsPortOptions922=false;
        _settingsTab=0;_shellSettingsOpen=true;_driverMenuOpen=_driverCameraOpen=false;
        _settingsDeleteConfirm=null;_settingsProfileStatus="";_settingsAuranNotice=false;
        SettingsProfilesRefresh();
        CursorState=OpenTK.Windowing.Common.CursorState.Normal;
    }

    private void CloseNativeSettings(bool accept)
    {
        if(!_shellSettingsOpen)return;
        string localName93=_settingsUsername.Text;
        if(accept&&!CheckLocalSettingsDraft98(localName93))return;
        CancelSettingsSliderCapture98();
        if(!TryFinishSettingsDialog136(accept,false))return;
        if(accept&&!CommitLocalSettings93(localName93))return;
        bool surveyorSaved93=true;FinishSurveyorSettingsUi93(accept,ref surveyorSaved93);
        if(!surveyorSaved93)return;
        ResetSettingsEditors();
        _settingsBefore=null;_shellSettingsOpen=false;_settingsDeleteConfirm=null;
        _globalConsistDeleteConfirm89=_globalConsistNameFocus89=false;
        bool resume=_settingsResumeDriver88 && ReferenceEquals(_settingsPauseScene88,_scene);
        _settingsResumeDriver88=false;_settingsPauseScene88=null;
        if(resume && _shellState==ShellStateKind.Paused && _scene is not null && _shellFocus &&
            !DriverConfirmOpen && !_driverSaveNameOpen)ResumeShell("options-close");
    }

    private int? _driverDerailBefore118;
    private TrainSim? DriverSettingsWorld118=>_shellState is ShellStateKind.Driver or ShellStateKind.Paused?_sim:null;
    private string DriverDerailMode118=>DriverSettingsWorld118 is{}world?world.WorldSettings.DerailLevel switch
    {
        0=>ShellSettings.DerailNone,1=>ShellSettings.DerailArcade,2=>ShellSettings.DerailRealistic,
        _=>throw new InvalidDataException("Unknown current native derailment level."),
    }:_shellSettings.DerailMode;
    private void ApplyDriverDerailPreference118()
    {
        if(DriverSettingsWorld118 is not{}world||_compiledDerailModeLocked83)return;
        world.WorldSettings.DerailLevel=_shellSettings.DerailMode switch
        {ShellSettings.DerailArcade=>1,ShellSettings.DerailRealistic=>2,_=>0};
    }

    private void OpenDriverSettings()
    {
        CaptureSettingsCamera136();
        _driverSettingsBefore=JsonSerializer.Deserialize<ShellSettings>(JsonSerializer.Serialize(_shellSettings));
        _driverDerailBefore118=DriverSettingsWorld118?.WorldSettings.DerailLevel;
        // The authored or restored world level is displayed independently of the
        // global setting. Opening the dialog must not copy it into the draft.
        _driverSettingsOpen=true;_browserPopup=false;_driverMenuOpen=_driverCameraOpen=false;
        _driverDeleteConfirm=null;_driverProfileStatus="";
        SettingsProfilesRefresh();RevealDriverSettingsProfile98();
        CursorState=OpenTK.Windowing.Common.CursorState.Normal;
    }

    private void CloseDriverSettings(bool accept)
    {
        if(!accept&&_driverDerailBefore118 is{}level&&DriverSettingsWorld118 is{}world)
            world.WorldSettings.DerailLevel=level;
        if(!TryFinishSettingsDialog136(accept,true))return;
        _driverDerailBefore118=null;
        _driverSettingsBefore=null;_driverSettingsOpen=false;_driverDeleteConfirm=null;
    }

    private void SettingsProfilesRefresh()
    {
        try { _settingsProfiles=ShellSettingsLibrary.List(_options.StateDir).ToList(); }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException)
        {
            _settingsProfiles.Clear();
            _settingsProfileStatus=_driverProfileStatus="Saved settings could not be listed.";
            DebugLog.Add(DebugSeverity.Warning,"settings",error.Message);
        }
        if(_settingsSelectedProfile is not null &&
            !_settingsProfiles.Contains(_settingsSelectedProfile,ProfileFileNames98))
            _settingsSelectedProfile=null;
        if(_driverSelectedProfile is not null &&
            !_settingsProfiles.Contains(_driverSelectedProfile,ProfileFileNames98))
            _driverSelectedProfile=null;
    }

    private void SettingsChooseUnits(string mode)
    {
        _shellSettings.SetUnitMode(mode);
        _settingsProfileStatus="";_driverProfileStatus="";
        ApplyShellSettings();
        PersistSettingsPreview136();
        _shellConsumerLog.Add($"settings units -> {_shellSettings.EffectiveUnitMode} " +
            $"(effective {(_shellSettings.MetricUnits ? "metric" : "imperial")})");
    }

    private void SettingsChooseDerail(string mode)
    {
        if(DriverSettingsWorld118 is not null&&_compiledDerailModeLocked83)return;
        _shellSettings.SetDerailMode(mode);
        ApplyDriverDerailPreference118();
        _settingsProfileStatus="";_driverProfileStatus="";
        PersistSettingsPreview136();
        _shellConsumerLog.Add($"settings de-rail level -> {_shellSettings.DerailMode} " +
            $"(native level {DriverSettingsWorld118?.WorldSettings.DerailLevel.ToString()??"next session preference"})");
    }

    private void SettingsAuranUnavailable(string source)
    {
        _settingsAuranNotice=true;
        _shellConsumerLog.Add(
            $"settings Planet Auran {source} -> account services unavailable");
    }

    private void SettingsSaveProfile(bool driver)
    {
        string? selected=driver?_driverSelectedProfile:_settingsSelectedProfile;
        if (selected is not null && _settingsProfiles.Contains(selected,ProfileFileNames98) &&
            !ShellSettingsLibrary.IsValidName(selected))
        {
            const string invalid="Invalid settings name.";
            if(driver)_driverProfileStatus=invalid;else _settingsProfileStatus=invalid;
            return;
        }
        try
        {
            string name=selected is not null&&_settingsProfiles.Contains(selected,ProfileFileNames98)
                ?selected:ShellSettingsLibrary.NextName(_options.StateDir);
            ShellSettingsLibrary.Save(_options.StateDir,name,_shellSettings);
            if(driver)_driverSelectedProfile=name;else _settingsSelectedProfile=name;
            string status=$"Saved '{name}'.";
            if(driver)_driverProfileStatus=status;else _settingsProfileStatus=status;
        }
        catch(Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            string status="Could not save the settings file.";
            if(driver)_driverProfileStatus=status;else _settingsProfileStatus=status;
        }
        SettingsProfilesRefresh();
        if(driver)RevealDriverSettingsProfile98();
    }

    private void SettingsLoadProfile(bool driver)
    {
        string? selected=driver?_driverSelectedProfile:_settingsSelectedProfile;
        if(selected is not { } name)
        {
            if(driver)_driverProfileStatus="Select a saved settings file.";
            else _settingsProfileStatus="Select a saved settings file.";
            return;
        }
        var loaded=ShellSettingsLibrary.Load(_options.StateDir,name,out string? error);
        if(loaded is null)
        {
            string status=error??"Settings file is unreadable.";
            if(driver)_driverProfileStatus=status;else _settingsProfileStatus=status;
            SettingsProfilesRefresh();
            return;
        }
        _shellSettings.CopyPreferencesFrom(loaded);
        _settingsFovApplied136=null; // explicit profile Load reapplies its camera preference
        if(driver)ApplyDriverDerailPreference118();
        ApplyShellSettings();
        PersistSettingsPreview136();
        string loadedStatus=$"Loaded '{name}'.";
        if(driver)_driverProfileStatus=loadedStatus;else _settingsProfileStatus=loadedStatus;
        _shellConsumerLog.Add($"settings load '{name}' -> units " +
            $"{_shellSettings.EffectiveUnitMode}, de-rail {_shellSettings.DerailMode}");
    }

    private void SettingsRequestDelete(bool driver)
    {
        string? selected=driver?_driverSelectedProfile:_settingsSelectedProfile;
        if(selected is not { } name)
        {
            if(driver)_driverProfileStatus="Select a saved settings file.";
            else _settingsProfileStatus="Select a saved settings file.";
            return;
        }
        if(driver)_driverDeleteConfirm=name;else _settingsDeleteConfirm=name;
    }

    private void SettingsConfirmDelete(bool driver)
    {
        string? pending=driver?_driverDeleteConfirm:_settingsDeleteConfirm;
        bool refresh=true;
        if(pending is { } name)
        {
            bool deleted=false;
            string status;
            try
            {
                deleted=ShellSettingsLibrary.Delete(_options.StateDir,name);
                status=deleted?$"Deleted '{name}'.":"Settings file is missing.";
            }
            catch(Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                refresh=false;
                status="Settings file could not be deleted: "+error.Message;
            }
            if(driver)
            {
                _driverProfileStatus=status;
                if(deleted && ProfileFileNames98.Equals(_driverSelectedProfile,name))
                    _driverSelectedProfile=null;
            }
            else
            {
                _settingsProfileStatus=status;
                if(deleted && ProfileFileNames98.Equals(_settingsSelectedProfile,name))
                    _settingsSelectedProfile=null;
            }
            _shellConsumerLog.Add($"settings delete '{name}' -> {deleted}");
        }
        if(driver)_driverDeleteConfirm=null;else _settingsDeleteConfirm=null;
        if(refresh)SettingsProfilesRefresh();
    }

    // ------------------------------------------------- Trainz Settings dialog
    private void SetSettingsSliderValue(string id,float pointerX,bool save)
    {
        var rect=SettingsSliderRect87(id,ShellUiW,ShellUiH);
        float value=SettingsSourceSliderCoordinate(SettingsSliderPointer87(pointerX,rect)*200);
        if(save)_settingsSliderDrawable87=null;
        ApplySettingsSliderValue(id,value,save);
    }
    private void ApplySettingsSliderValue(string id,float value,bool save)
    {
        ShellSettings? previous=null;
        try
        {
            if(id=="set-volume")
            {
                value=NativeSettingsSlider.SoundVolume(value);
                if(value==_shellSettings.SoundVolume)
                {
                    if(save)PersistSettingsPreview136();
                    return;
                }
            }
            else if(id=="set-res-scaling")
            {
                value=(NativeSettingsSlider.ResolutionSetting(value)-1)*.5f;
                if(value==_shellSettings.ResolutionScaling)
                {
                    if(save)PersistSettingsPreview136();
                    return;
                }
            }
            previous=JsonSerializer.Deserialize<ShellSettings>(JsonSerializer.Serialize(_shellSettings))!;
            if(id=="set-volume")
            {
                _shellSettings.SoundVolume=value;
                ApplyShellSettings();
            }
            else if(id=="set-res-scaling")
            {
                _shellSettings.ResolutionScaling=value;
                ApplyShellSettings(); // Desktop scene resolution updates when the Settings draft commits.
            }
            else if(!ApplyAdvancedSlider87(id,value))return;
            if(save)PersistSettingsPreview136();
        }
        catch(Exception failure)
        {
            if(previous is not null)
            {
                _shellSettings.CopyPreferencesFrom(previous);
                try{ApplyShellSettings();}catch(Exception rollback){DebugLog.Add(DebugSeverity.Warning,"settings",rollback.ToString());}
            }
            _settingsAdvancedError136="Could not apply setting; previous values restored.";
            DebugLog.Add(DebugSeverity.Warning,"settings",failure.ToString());
        }
    }

    private bool SettingsSliderCaptured98=>_settingsSliderDrag is not null
#if TRAINZLAB_SURVEYOR_90S1
        ||_surveyorSettingsSlider98 is not null
#endif
        ;
    private void CancelSettingsSliderCapture98()
    {
        _settingsSliderDrag=null;_settingsSliderArrow=0;_settingsSliderPart=-3;_settingsSliderDrawable87=null;
#if TRAINZLAB_SURVEYOR_90S1
        _surveyorSettingsSlider98=null;
#endif
    }
    private bool HandleSettingsSliderPointer(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if(HandleSurveyorSettingsSliderPointer98(point,hit,pressed,down))return true;
#endif
        if(HandleSettingsEditorPointer(point,hit,pressed,down))return true;
        if(!_shellSettingsOpen){_settingsSliderDrag=null;_settingsSliderArrow=0;_settingsSliderPart=-3;return false;}
        if(pressed && hit is {Enabled:true} && hit.Id is "set-volume" or "set-res-scaling" or "set-fov87" or "set-fog87" or "set-distance87")
        {
            _settingsSliderDrag=hit.Id;_uiPressedControl=null;
            var rect=SettingsSliderRect87(hit.Id,ShellUiW,ShellUiH);
            _settingsSliderDrawable87=(rect.X*_ui!.Scale,rect.W*_ui.Scale);
            float value=SettingsSliderValue87(hit.Id);
            _settingsSliderPart=SettingsSourceSliderPart((point.X-rect.X)/(rect.W/200f),value);
            _settingsSliderArrow=_settingsSliderPart==-2?-1:_settingsSliderPart==1?1:0;
            if(_settingsSliderArrow!=0)
            {
                // Original6fb0ac/6fb030 snap branch changes one page-size per
                // arrow press. It does not map the arrow to min/max as a drag.
                float current=SettingsSliderValue87(hit.Id),
                    step=SettingsSliderStep87(hit.Id);
                ApplySettingsSliderValue(hit.Id,current+step*_settingsSliderArrow,false);
            }
        }
        if(_settingsSliderDrag is not {} id)return false;
        if(_settingsSliderArrow==0)SetSettingsSliderValue(id,point.X,!down);
        else if(!down)PersistSettingsPreview136();
        if(!down){_settingsSliderDrag=null;_settingsSliderArrow=0;_settingsSliderPart=-3;}
        _shellClickConsumed=true;return true;
    }

    private void LayoutNativeSettings(float w,float h)
    {
        var (x,y,s)=SettingsBounds(w,h);
        if(_settingsDeleteConfirm is not null)
        {
            float dx=x+(800-520)/2*s,dy=y+(480-220)/2*s;
            DriverButton("settings-delete-cancel","Cancel",dx+70*s,dy+160*s,150*s,40*s,
                ()=>{_settingsDeleteConfirm=null;});
            DriverButton("settings-delete-confirm","Delete",dx+300*s,dy+160*s,150*s,40*s,
                ()=>SettingsConfirmDelete(false));
            ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(dx,dy,520*s,220*s),s,true),"settings-delete-confirm","settings-delete-cancel");
            return;
        }
        void Control(string id,string text,float px,float py,float pw,float ph,Action? action)
            =>DriverButton(id,text,x+px*s,y+py*s,pw*s,ph*s,action);
        void SourceControl(string id,string text,float sx,float sy,float sw,float sh,Action? action)
        {
            var p=SettingsSourceTextPoint(w,h,sx,sy);
            DriverButton(id,text,p.X,p.Y,sw*p.Density,sh*p.Density,action);
        }
        void SliderControl(string id,Action action)
        {
            var rect=SettingsSliderRect87(id,w,h);
            DriverButton(id,"",rect.X,rect.Y,rect.W,rect.H,action);
        }
        for(int i=0;i<VisibleSettingsCategories922;i++)
        {
            int tab=i;
            var row=SettingsRowBandRect(i);
            Control("settings-tab-"+i,SettingsTabLabels[i],row.X,row.Y,row.W,row.H,()=>
            {
                BlurSettingsEditor();
                if(tab!=_settingsTab)
                {
                    CancelSettingsSliderCapture98();
                    _globalConsistDeleteConfirm89=_globalConsistNameFocus89=false;
                }
                _settingsTab=tab;
                if(tab==0)SettingsProfilesRefresh();
            });
        }
        switch(_settingsTab)
        {
            case 4:
                LayoutGlobalConsists89(w,h);
                break;
            case 5:
                _settingsDistanceMax87=MathF.Max(10000,_shellSettings.RenderChunkDistanceMetres);
                LayoutNativeAdvanced87(w,h);
                break;
            case 0:
                SourceControl("settings-username","",652,143,180,16,
                    ()=>ActivateSettingsEditor("settings-username"));
                SourceControl("settings-scan93","Scan installed content interval",652,175,180,20,CycleLocalScan93);
                SourceControl("settings-rebuild93","Rebuild database",418,223,210,20,RequestDatabaseRebuild93);
                _shellControls[^1].Enabled=_rebuildDatabase93 is not null&&!_localMaintenanceBusy93;
                _shellControls[^1].DisabledReason="The database maintenance owner is not available.";
                SourceControl("settings-cache93","Clear cache (requires restart)",418,255,340,20,RequestCacheRestart93);
                _shellControls[^1].Enabled=_requestCacheRestart93 is not null&&!_localMaintenanceBusy93;
                _shellControls[^1].DisabledReason="The safe cache/restart owner is not available.";
                break;
            case 1:
                bool surveyorLayout93=false;LayoutSurveyorSettingsUi93(w,h,ref surveyorLayout93);
                break;
            case 2:
                SliderControl("set-volume",()=>
                {
                    SetSettingsSliderValue("set-volume",_shellActionPointer.X,true);
                    _shellConsumerLog.Add($"settings sound volume -> {_shellSettings.SoundVolume:F2}");
                });
                var checkbox=SettingsSourceCheckboxRect(w,h);
                DriverButton("set-3d","Enable 3D sound effects:",checkbox.X,checkbox.Y,checkbox.W,checkbox.H,()=>
                {
                    _shellSettings.Sound3D=!_shellSettings.Sound3D;
                    ApplyShellSettings();PersistSettingsPreview136();
                    _shellConsumerLog.Add("settings 3D sound -> "+_shellSettings.Sound3D);
                });
                break;
            case 3:
                SliderControl("set-res-scaling",()=>
                {
                    SetSettingsSliderValue("set-res-scaling",_shellActionPointer.X,true);
                    _shellConsumerLog.Add(
                        $"settings resolution scaling -> {_shellSettings.ResolutionScaling:F2} " +
                        (SurfaceRasterRequiresRestart98 ? "(restart)" : "(on apply)"));
                });
                // User6Nov: restore the useful port Video controls directly
                // on Video, keeping the existing settings/renderer owners.
                _settingsDistanceMax87=MathF.Max(10000,_shellSettings.RenderChunkDistanceMetres);
                LayoutNativeAdvanced87(w,h);
                break;
        }
        Control("settings-close","Apply settings",SettingsFooterTickX,SettingsFooterY,
            SettingsFooterSize,SettingsFooterSize,()=>CloseNativeSettings(true));
        Control("settings-cancel","Cancel settings",SettingsFooterCancelX,SettingsFooterCancelY,
            SettingsFooterCancelSize,SettingsFooterCancelSize,()=>CloseNativeSettings(false));
    }

    private void DrawNativeSettings(float w,float h)
    {
        var (x,y,s)=SettingsBounds(w,h);
        _settingsTextDrawn.Clear();
        _settingsCategoryPaintDrawn.Clear();
        _ui!.Rect(0,0,w,h,SettingsScrim);
        void Rect(float px,float py,float pw,float ph,Vector4 color)
            =>_ui.Rect(x+px*s,y+py*s,pw*s,ph*s,color);
        void Text(float px,float py,string text,Vector4 color,float scale=SettingsBody)
        {
            _settingsTextDrawn.Add(text);
            // The original guest's Skia14 raster is already imported. The old
            // debug atlas changed the Sound/category string widths. At the
            // native3020 viewport this density is2.4, with the measured24px
            // cap height; it scales with the same dialog geometry.
            _ui.AndroidText(x+px*s,y+py*s,text,color,scale*s*(2.4f/(.72f*2.58f)));
        }
        void SourceText(float sx,float sy,string text,Vector4 color,uint flags=0x80u,bool record=true)
        {
            if(record)_settingsTextDrawn.Add(text);
            var p=SettingsSourceTextPoint(w,h,sx,sy);
            _ui.AndroidText(p.X,p.Y,text,color,p.Density,1,1,flags);
        }
        // The original wraps a sentence-shaped label inside the page well. The
        // logical string is recorded once (the frame's two lines are one
        // sentence), and the visual rows are broken at the frame's word.
        void Wrapped(float px,float py,float maxWidth,string text,Vector4 color)
        {
            _settingsTextDrawn.Add(text);
            string line="";
            float cursor=py;
            foreach(string word in text.Split(' '))
            {
                string candidate=line.Length==0?word:line+" "+word;
                if(line.Length>0 &&
                    _ui.AndroidTextWidth(candidate,SettingsBody*s*(2.4f/(.72f*2.58f)))/s>maxWidth)
                {
                    _ui.AndroidText(x+px*s,y+cursor*s,line,color,SettingsBody*s*(2.4f/(.72f*2.58f)));
                    cursor+=SettingsLine;line=word;
                }
                else line=candidate;
            }
            if(line.Length>0)_ui.AndroidText(x+px*s,y+cursor*s,line,color,SettingsBody*s*(2.4f/(.72f*2.58f)));
        }
        void Field(bool password)
        {
            // Actual General client emits the same source background-well
            // Bitmap/UVs as the Settings wells:16x16,8px rigid borders,RGBA1.
            // Native Bitmap BGRA and CPU upload pixels equal this original PNG.
            var (fx,fy,fw,fh)=SettingsSourceEditRect(w,h,password);
            SkinSlice("hud_background-well.png",fx,fy,fw,fh,
                0,0,16,16,8,8,8,8,SettingsNativePixelRatio*s);
            DrawSettingsEditorContents(w,h,password);
        }
        void GreenTick()
        {
            var rect=SettingsSourceCheckboxRect(w,h);
            DriverImage(_shellSettings.Sound3D?"hud_settings_checkbox_on.png":"hud_settings_checkbox_off.png",
                rect.X,rect.Y,rect.W,rect.H);
        }
        void Slider(float value,int ticks,string? sliderId=null,float sourceOffsetY=0)
        {
            float d=SettingsSliderDensity*s,left=x+SettingsSliderLeft*s,
                cy=y+SettingsSliderCentreY*s+sourceOffsetY*SettingsNativePixelRatio*s;
            // Original0x6fb3b4: lineRGBA(.2,.2,.2,.65); marks1x4 atY-8..-4.
            // Internal resource-1:6255 registers the exact Data.ja Surveyor/GUI
            // sphere and up/down arrow artwork, not a cell in the HUD atlases.
            _ui.Rect(left+4*d,cy-8*d,192*d,16*d,new(.2f,.2f,.2f,.65f));
            for(int i=0;i<=ticks;i++)
            {
                float t=(float)i/ticks,grey=t<value?1:.4f;
                _ui.Rect(left+(20+160*t)*d,cy-8*d,d,4*d,new(grey,grey,grey,1));
            }
            string id=sliderId??(_settingsTab==2?"set-volume":"set-res-scaling");
            UiControl? control=_shellControls.FirstOrDefault(c=>c.Id==id);
            bool captured=_settingsSliderDrag==id;
            int part=captured?_settingsSliderPart:control is not null&&ReferenceEquals(UiControlAt(UiPointer),control)
                ?SettingsSourceSliderPart((UiPointer.X-left)/d,value):-3;
            var feedback=SettingsSourceSliderFeedback(part,captured&&UiPointerDown);
            _settingsSliderPaint=new(value,SettingsSourceSliderThumbCentre(value),part,captured&&UiPointerDown,feedback.Less,feedback.More);
            DriverImage(feedback.Less?"hud_settings_slider_arrowup_on_horizontal.png":"hud_settings_slider_arrowup_off_horizontal.png",left-4*d,cy-8*d,16*d,16*d);
            DriverImage(feedback.More?"hud_settings_slider_arrowdown_on_horizontal.png":"hud_settings_slider_arrowdown_off_horizontal.png",left+188*d,cy-8*d,16*d,16*d);
            DriverImage("hud_settings_slider_scrollbar.png",left+(SettingsSourceSliderThumbCentre(value)-8)*d,cy-8*d,16*d,16*d);
        }
        DrawSettingsSourceFrame(x+SettingsFrameDX*s,y+SettingsFrameDY*s,
            SettingsFrameW*s,SettingsFrameH*s,SettingsNativePixelRatio*s);
        float footerDensity=SettingsRaisedFooterScale*s;
        DrawNativeDialogFooterPlate926(x+SettingsRaisedFooterX*s,y+SettingsRaisedFooterY*s,
            120*footerDensity,footerDensity);
        _settingsTextDrawn.Add("Trainz Settings");
        // Actual Settings TABS/SETS/GSET IBrowser6205 consumers emit the same
        // source background-well descriptor:16x16, rigid8/8/8/8, white alpha1.
        // The bounds above are expanded native paint bounds; do not expand again.
        void SettingsWell(bool tabs)
        {
            var (wx,wy,ww,wh)=SettingsSourceWellRect(w,h,tabs);
            SkinSlice("hud_background-well.png",wx,wy,ww,wh,
                0,0,16,16,8,8,8,8,SettingsNativePixelRatio*s);
        }
        SettingsWell(true);SettingsWell(false);
        for(int i=0;i<VisibleSettingsCategories922;i++)
        {
            bool selected=i==_settingsTab;
            var row=SettingsRowBandRect(i);
            float ry=row.Y;
            Vector4 band=SettingsCategoryRowColor(i,selected);
            // Original table row and inherited cell each emit this same RGBA
            // quad for each padding/body segment. Preserve the actual source
            // segment edges and both alpha passes through the shared adapter.
            int passes=0;
            for(int pass=0;pass<2;pass++)
            {
                Rect(row.X,ry,row.W,2*SettingsNativePixelRatio,band);
                Rect(row.X,ry+2*SettingsNativePixelRatio,row.W,48*SettingsNativePixelRatio,band);
                Rect(row.X,ry+50*SettingsNativePixelRatio,row.W,2*SettingsNativePixelRatio,band);
                passes++;
            }
            _settingsCategoryPaintDrawn.Add(new(i,selected,band,passes));
            UiControl? tabControl=_shellControls.FirstOrDefault(c=>c.Id=="settings-tab-"+i);
            var feedback=tabControl is null?new NativeUiButtonFeedback(true,0,selected):UiButtonFeedback(tabControl,selected);
            // The actual IBrowser emits identical row/font packets after its
            // original692718 API sets scalar idle/hover/held masks0/1/3.
            // Selection changes the authored HTML; no IButton fill is added.
            RecordUiButtonPaint(tabControl,feedback,selected?"settings-selected":(i&1)==0?"settings-even":"settings-odd");
            var icon=SettingsIconPlateRect(i);
            DriverImage(SettingsTabIcons[i],x+icon.X*s,y+icon.Y*s,icon.W*s,icon.H*s);
            Vector4 ink=selected?SettingsWhiteInk:SettingsRowInk;
            float sourceY=i switch {0=>123f,1=>175f,2=>228f,3=>281f,4=>334f,_=>387f};
            SourceText(145,sourceY,SettingsTabLabels[i],ink,selected?0x81u:0x80u);
            SourceText(145,sourceY+16,SettingsTabDescriptions[i],ink);
            if(i is 1 or 2)
            {
                float separator=i==1?225f:278f;
                var p=SettingsSourceTextPoint(w,h,96,separator);
                _ui.Rect(p.X,p.Y,300*p.Density,p.Density,new Vector4(238/255f,238/255f,238/255f,1));
            }
        }
        switch(_settingsTab)
        {
            case 4:
                DrawGlobalConsists89(w,h);
                break;
            case 5:
                DrawNativeAdvanced87(w,h);
                break;
            case 0:
                SourceText(418,123,"Local settings",SettingsWhiteInk);
                Field(false);
                SourceText(418,143,"train-name",SettingsWhiteInk);
                SourceText(418,175,"Scan installed content every",SettingsWhiteInk);
                SourceText(652,175,LocalScanLabel93,SettingsWhiteInk);
                SourceText(418,223,"Rebuild database",SettingsWhiteInk,0x82u);
                SourceText(418,255,"Clear cache (requires restart)",SettingsWhiteInk,0x82u);
                DrawLocalMaintenanceStatus93(w,h);
                break;
            case 1:
                bool surveyorPaint93=false;DrawSurveyorSettingsUi93(w,h,ref surveyorPaint93);
                if(!surveyorPaint93)Wrapped(341,78.5f,400,"Surveyor settings are unavailable in this source composition.",SettingsMuted);
                break;
            case 2:
                Text(339.7f,53f,"Sound Volume:",SettingsWhiteInk);
                Slider(_shellSettings.SoundVolume,10);
                Text(682,56.5f,"max",SettingsWhiteInk);
                Text(339.7f,75.1f,"Enable 3D sound effects:",SettingsWhiteInk);
                GreenTick();
                break;
            case 3:
                Text(339.7f,53f,"Resolution Scaling:",SettingsWhiteInk);
                Slider(_shellSettings.ResolutionScaling,2);
                Text(682,56.5f,_shellSettings.ResolutionScalingLabel,SettingsWhiteInk);
                Wrapped(339.7f,75.1f,380,SurfaceRasterRequiresRestart98 ? SettingsVideoRestartNote :
                    "Resolution scaling applies when you close Settings with the checkmark.",SettingsWhiteInk);
                DrawNativeAdvanced87(w,h);
                break;
        }
        if(_settingsCommitError136.Length>0)SourceText(418,493,_settingsCommitError136,SettingsWhiteInk);
        NativeStandardDialogButton("settings-close",
            x+SettingsFooterTickX*s,y+SettingsFooterY*s,SettingsFooterSize*s,64);
        NativeStandardDialogButton("settings-cancel",
            x+SettingsFooterCancelX*s,y+SettingsFooterCancelY*s,SettingsFooterCancelSize*s,96);
        if(_settingsDeleteConfirm is not null)
        {
            Rect(0,0,800,480,new Vector4(0,0,0,.45f));
            float dx=(800-520)/2,dy=(480-220)/2;
            NativeDialog(x+dx*s,y+dy*s,520*s,220*s,"Delete Settings",s);
            Text(dx+40,dy+76,SettingsDeleteWarning,ShellInk,.86f);
            Text(dx+40,dy+102,$"'{_settingsDeleteConfirm}'",SettingsMuted,.8f);
            DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x+dx*s,y+dy*s,520*s,220*s),s,true),"settings-delete-confirm","settings-delete-cancel");
        }
    }

    // --------------------------------------------------- driver settings page
    private void LayoutDriverSettings(float w,float h)
    {
        var (x,y,s)=SettingsBounds(w,h);
        if(_driverDeleteConfirm is not null)
        {
            float dx=x+(800-520)/2*s,dy=y+(480-220)/2*s;
            DriverButton("driver-settings-delete-cancel","Cancel",dx+70*s,dy+160*s,150*s,40*s,
                ()=>{_driverDeleteConfirm=null;});
            DriverButton("driver-settings-delete-confirm","Delete",dx+300*s,dy+160*s,150*s,40*s,
                ()=>SettingsConfirmDelete(true));
            ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(dx,dy,520*s,220*s),s,true),"driver-settings-delete-confirm","driver-settings-delete-cancel");
            return;
        }
        void Control(string id,string text,float px,float py,float pw,float ph,Action? action)
            =>DriverButton(id,text,x+px*s,y+py*s,pw*s,ph*s,action);
        void Value(string id,string text,float px,float py,float pw,float ph,bool selected,Action action)
        {
            Control(id,text,px,py,pw,ph,action);
            _shellControls[^1].Selected=selected;
            if(id.StartsWith("driver-set-derail-",StringComparison.Ordinal)&&
                DriverSettingsWorld118 is not null&&_compiledDerailModeLocked83)
            {_shellControls[^1].Enabled=false;_shellControls[^1].DisabledReason="Locked by this session.";}
        }
        Value("driver-set-units-default","Default",64,104,96,28,
            _shellSettings.EffectiveUnitMode==ShellSettings.UnitsDefault,
            ()=>SettingsChooseUnits(ShellSettings.UnitsDefault));
        Value("driver-set-units-metric","Metric",168,104,96,28,
            _shellSettings.EffectiveUnitMode==ShellSettings.UnitsMetric,
            ()=>SettingsChooseUnits(ShellSettings.UnitsMetric));
        Value("driver-set-units-imperial","Imperial",272,104,96,28,
            _shellSettings.EffectiveUnitMode==ShellSettings.UnitsImperial,
            ()=>SettingsChooseUnits(ShellSettings.UnitsImperial));
        Value("driver-set-derail-none","None",64,224,96,28,
            DriverDerailMode118==ShellSettings.DerailNone,
            ()=>SettingsChooseDerail(ShellSettings.DerailNone));
        Value("driver-set-derail-arcade","Arcade",168,224,96,28,
            DriverDerailMode118==ShellSettings.DerailArcade,
            ()=>SettingsChooseDerail(ShellSettings.DerailArcade));
        Value("driver-set-derail-realistic","Realistic",272,224,96,28,
            DriverDerailMode118==ShellSettings.DerailRealistic,
            ()=>SettingsChooseDerail(ShellSettings.DerailRealistic));
        int last=DriverSettingsLastProfilePage98;
        _driverSettingsProfilePage98=Math.Clamp(_driverSettingsProfilePage98,0,last);
        int first=_driverSettingsProfilePage98*DriverSettingsProfilePageSize98;
        for(int i=0;i<DriverSettingsProfilePageSize98&&first+i<_settingsProfiles.Count;i++)
        {
            int at=first+i;
            string name=_settingsProfiles[at];
            Control("driver-profile-"+at,name,430,110+i*26,310,22,
                ()=>_driverSelectedProfile=name);
            _shellControls[^1].Selected=
                ProfileFileNames98.Equals(_driverSelectedProfile,name);
        }
        if(last>0)
        {
            Control("driver-settings-profile-prev98","Previous",430,344,150,26,
                ()=>_driverSettingsProfilePage98=Math.Max(0,_driverSettingsProfilePage98-1));
            _shellControls[^1].Enabled=_driverSettingsProfilePage98>0;
            Control("driver-settings-profile-next98","Next",590,344,150,26,
                ()=>_driverSettingsProfilePage98=Math.Min(last,_driverSettingsProfilePage98+1));
            _shellControls[^1].Enabled=_driverSettingsProfilePage98<last;
        }
        Control("driver-settings-load","Load",430,246,96,26,()=>SettingsLoadProfile(true));
        Control("driver-settings-save","Save",537,246,96,26,()=>SettingsSaveProfile(true));
        Control("driver-settings-delete","Delete",644,246,96,26,()=>SettingsRequestDelete(true));
        Control("driver-settings-close","Apply settings",708,431,32,32,()=>CloseDriverSettings(true));
        Control("driver-settings-cancel","Cancel settings",747,431,32,32,()=>CloseDriverSettings(false));
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(x,y,800*s,480*s),s,true),"driver-settings-close","driver-settings-cancel");
    }

    private void DrawDriverSettings(float w,float h)
    {
        var (x,y,s)=SettingsBounds(w,h);
        _driverSettingsTextDrawn.Clear();
        _ui!.Rect(0,0,w,h,new Vector4(0,0,0,.46f));
        void Rect(float px,float py,float pw,float ph,Vector4 color)=>_ui.Rect(x+px*s,y+py*s,pw*s,ph*s,color);
        void Text(float px,float py,string text,Vector4 color,float scale=1)
        {
            _driverSettingsTextDrawn.Add(text);
            _ui.Text(x+px*s,y+py*s,text,color,scale*s);
        }
        void RowLabel(UiControl c,bool centered=false)
        {
            _ui.Rect(c.X,c.Y,c.W,c.H,c.Selected?SettingsRowSelected:SettingsValueFill);
            DrawUiRowState(c);
            const float glyphScale=.8f;
            float glyphHeight=24f*glyphScale*s;
            float textX=centered
                ?c.X+(c.W-_ui.TextWidth(c.Text,glyphScale*s))/2f
                :c.X+8*s;
            _ui.Text(textX,c.Y+MathF.Max(0f,(c.H-glyphHeight)/2f),c.Text,ShellInk,glyphScale*s);
        }
        NativeDialog(x,y,800*s,480*s,"SETTINGS",s);
        _driverSettingsTextDrawn.Add("SETTINGS");
        NativeWell(x+26*s,y+44*s,752*s,370*s,s);
        NativeWell(x+42*s,y+58*s,360*s,330*s,s);
        NativeWell(x+416*s,y+58*s,340*s,330*s,s);
        Text(64,66,"units",ShellInk,.95f);
        Text(64,84,"Set the measurement of speed",SettingsMuted,.66f);
        string[] unitsEffect=UnitsEffectLines();
        for(int line=0;line<unitsEffect.Length;line++)
            Text(64,142+line*13,unitsEffect[line],ShellInk,.68f);
        Text(64,190,"de-rail level",ShellInk,.95f);
        Text(64,206,"Defines the realism of a derailment",SettingsMuted,.66f);
        Text(430,66,"Saved Settings",ShellInk,.9f);
        Text(430,84,"Load a selected settings file; Save stores the current values.",SettingsMuted,.6f);
        if(_settingsProfiles.Count==0)
            Text(430,116,"No saved settings.",SettingsMuted,.76f);
        Text(430,286,_driverProfileStatus.Length>0
            ?_driverProfileStatus
            :"Port: Save creates the next free 'Settings N' file.",SettingsMuted,.6f);
        Text(430,304,"Driver settings are the original driver strings;",SettingsMuted,.6f);
        Text(430,318,"the original page layout was not recovered.",SettingsMuted,.6f);
        foreach(var c in _shellControls.Where(c=>c.Id.StartsWith("driver-set-")))
            RowLabel(c,c.Id.StartsWith("driver-set-units-",StringComparison.Ordinal)||
                c.Id.StartsWith("driver-set-derail-",StringComparison.Ordinal));
        foreach(var c in _shellControls.Where(c=>c.Id.StartsWith("driver-profile-")))
            RowLabel(c);
        foreach(var c in _shellControls.Where(c=>c.Id is "driver-settings-load" or
            "driver-settings-save" or "driver-settings-delete" or "driver-settings-profile-prev98" or "driver-settings-profile-next98"))
            RowLabel(c,true);
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x,y,800*s,480*s),s,true),"driver-settings-close","driver-settings-cancel");
        if(_driverDeleteConfirm is not null)
        {
            Rect(0,0,800,480,new Vector4(0,0,0,.45f));
            float dx=(800-520)/2,dy=(480-220)/2;
            NativeDialog(x+dx*s,y+dy*s,520*s,220*s,"Delete Settings",s);
            Text(dx+40,dy+76,SettingsDeleteWarning,ShellInk,.86f);
            Text(dx+40,dy+102,$"'{_driverDeleteConfirm}'",SettingsMuted,.8f);
            DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x+dx*s,y+dy*s,520*s,220*s),s,true),"driver-settings-delete-confirm","driver-settings-delete-cancel");
        }
    }

    private string[] UnitsEffectLines()
    {
        if(_shellSettings.EffectiveUnitMode==ShellSettings.UnitsDefault)
            return new[]
            {
                "Default = same as Surveyor. Surveyor is deferred,",
                "so the app default (metric) applies.",
            };
        return new[]
        {
            _shellSettings.EffectiveUnitMode==ShellSettings.UnitsImperial
                ? "Driver speed and distance use mph and miles."
                : "Driver speed and distance use km/h and km.",
        };
    }

    /// <summary>Draws the live driver HUD under the settings modal without
    /// letting the frozen pass replace the modal's own controls.</summary>
    private void DrawFrozenDriverHud(float w,float h)
    {
        var modalControls=_shellControls.ToArray();
        bool menu=_driverMenuOpen,cam=_driverCameraOpen,find=_driverFindOpen,tools=_driverToolsOpen,quick=_quickDriveOpen,help=_driverHelpOpen;
        string? aux=_driverAuxWindow;
        _driverMenuOpen=_driverCameraOpen=_driverFindOpen=_driverToolsOpen=_quickDriveOpen=_driverHelpOpen=false;_driverAuxWindow=null;
        _shellControls.Clear();LayoutNativeDriver(w,h);DrawNativeDriverHud(w,h,false);
        _shellControls.Clear();_shellControls.AddRange(modalControls);
        _driverMenuOpen=menu;_driverCameraOpen=cam;_driverFindOpen=find;
        _driverToolsOpen=tools;_quickDriveOpen=quick;_driverHelpOpen=help;_driverAuxWindow=aux;
    }

    private void DrawNativePause(float w,float h)
    {
        _ui!.Rect(0,0,w,h,new(0,0,0,.3f));
        DrawNativeDriverHud(w,h);
        _ui.Text((w-_ui.TextWidth("Paused"))/2,h/2,"Paused",ShellInk);
    }
}
