using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Mutable control state belongs to one vehicle/interior, never to
/// the shared mesh catalogue. Original base1f842c and setter1f6ff4 stores.</summary>
public sealed class CabControlRuntime
{
    public sealed record SoundEvent(string Control,string Event,bool Loop=false,bool Stop=false,int FadeInMilliseconds=0);
    public event Action<SoundEvent>? SoundRequested;
    public sealed record State(string Name,float Value,float Target,bool Visible,bool Locked,bool Pressed,string Text,bool TransformApplied=false,
        float SteamPistonCycle=0,float FireLife=0,float BurningCoal=0,bool DoorOpen=false,NativeCabFireBox.Snapshot? FireVisual=null);
    public sealed record Snapshot(string Vehicle,string Interior,string SourceSha256,State[] Controls)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public GarrattFiremanSnapshot98? GarrattFireman { get; init; }
    }
    public sealed class Control
    {
        public CabControlSources.Control Source {get;}
        public string Name=>Source.Name;
        public string Kind=>Source.Kind;
        public float Minimum {get;}
        public float Maximum {get;}
        public float AngleMinimum {get;}
        public float AngleMaximum {get;}
        private readonly float? mouseSpeed87;
        /// <summary>Unusable numeric input still refuses; explicit desktop fallbacks retain a separate diagnostic.</summary>
        public string? PointerRefusal87 {get;}
        public string? PointerDiagnostic16 {get;}
        public float MouseSpeed=>mouseSpeed87??throw new InvalidDataException(PointerRefusal87);
        public float[] Notches {get;}
        public float Value {get;private set;}
        public float Target {get;private set;}
        public bool Visible {get;set;}
        public bool Locked {get;set;}
        public bool Pressed {get;set;}
        public bool Hovered {get;private set;}
        private readonly Action<SoundEvent> sound;
        private void Sound(string name)=>sound(new(Name,name));
        // Source1f5d3c/1f68a8/1f65bc. Restoring a held PC flag does not
        // synthesize a new mouse event or restart a recording.
        public void SetHovered(bool value)
        {if(Hovered==value)return;Hovered=value;Sound(value?"mouseenter":"mouseleave");}
        public void BeginPointer()
        {Pressed=true;Sound("mousedown");if(Hovered)Sound("beginselect");}
        public void EndPointer()
        {Pressed=false;Sound("mouseup");if(Hovered)Sound("endselect");}
        /// <summary>PC render continuation: a raw source setter has published a
        /// control delta. Construction alone does not rotate a zero-value gauge.</summary>
        public bool TransformApplied {get;private set;}
        public string Text {get;set;}="";
        public bool PointerInteractive=>PointerRefusal87 is null&&Kind is ("lever" or "pullrope" or "pulllever" or "animated-lever");
        public string? CollisionParent=>Kind=="collision-proxy"&&Source.Configuration.TryGetProperty("collision-parent",out var parent)?parent.GetString():null;
        public bool TestsCollisions=>Number("test-collisions",1)!=0;
        // Actual embedded firebox ctor277ea8 clears these stores. Virtual1f3850
        // accepts exactly these four interned names; it is not a generic map.
        public float SteamPistonCycle {get;private set;}
        public float FireLife {get;private set;}
        public float BurningCoal {get;private set;}
        public bool DoorOpen {get;private set;}
        public NativeCabFireBox? FireVisual {get;}
        public bool SetNamedValue(string name,float value)
        {
            if(Kind!="firebox")return false;
            switch(name)
            {
                case "steam-piston-cycle":SteamPistonCycle=value;break;
                case "amount-burning-coal":BurningCoal=value;break;
                case "door-open":DoorOpen=value>BitConverter.Int32BitsToSingle(0x3f666666);break;
                // ARM BMI/VMOVGT preserves unordered NaN. The decompiler's
                // apparent >=0 conditional does not preserve that behaviour.
                case "fire-life":FireLife=value<0?0:value>1?1:value;break;
                default:return false;
            }
            return true;
        }
        private InvalidDataException NumberError87(string key,JsonElement item)=>new(
            $"Source cab control '{Name}' ({Kind}, mesh '{Source.Mesh}') parameter '{key}' is not a finite invariant number: {item.GetRawText()}");
        private float ReadNumber87(string key,JsonElement item)
        {
            float number;
            bool parsed=item.ValueKind switch
            {
                JsonValueKind.Number=>item.TryGetSingle(out number),
                JsonValueKind.String=>float.TryParse(item.GetString(),System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out number),
                _=>SetInvalid87(out number),
            };
            if(!parsed||!float.IsFinite(number))throw NumberError87(key,item);
            return number;
        }
        private static bool SetInvalid87(out float number) { number=0;return false; }
        private float[] Array(string key)
        {
            if(!Source.Configuration.TryGetProperty(key,out var item))return [];
            if(item.ValueKind!=JsonValueKind.Array)throw NumberError87(key,item);
            return item.EnumerateArray().Select(x=>ReadNumber87(key,x)).ToArray();
        }
        private float Number(string key,float fallback)
        {
            if(!Source.Configuration.TryGetProperty(key,out var item))return fallback;
            if(item.ValueKind==JsonValueKind.Array)
            {
                if(item.GetArrayLength()!=1)throw NumberError87(key,item);
                item=item[0];
            }
            return ReadNumber87(key,item);
        }
        internal Control(CabControlSources.Control source,Action<SoundEvent> sound):this(source,sound,null){}
        internal Control(CabControlSources.Control source,Action<SoundEvent> sound,string? interiorKuid)
        {
            Source=source;this.sound=sound;
            if(Kind=="firebox")FireVisual=new();
            var limits=Array("limits");Minimum=limits.Length==2?limits[0]:0;Maximum=limits.Length==2?limits[1]:1;
            var angles=Array("angles");AngleMinimum=angles.Length==2?angles[0]:0;
            AngleMaximum=angles.Length==2?angles[1]:BitConverter.Int32BitsToSingle(0x4096cbe6);
            Notches=Array("notches");
            // Preserve the authored token and all numeric validation. Only this
            // known port218parking lever gets an explicit normalized fallback.
            if(DesktopCabInteraction16.TryParkingPointerSpeed(interiorKuid,source,Minimum,Maximum,out float desktopSpeed,out string? diagnostic))
            {mouseSpeed87=desktopSpeed;PointerDiagnostic16=diagnostic;}
            else try
            {
                // Native871a80 -> string/float converter855bfc -> checker8525f0
                // rejects the actual authored "ba" token and retains the caller's1.
                // Do not generalize this bounded source proof to other malformed fields.
                float mouseSpeed;
                try { mouseSpeed=Number("mousespeed",1); }
                catch(InvalidDataException) when(source.Configuration.TryGetProperty("mousespeed",out var token)&&
                    token.ValueKind==JsonValueKind.String&&token.GetString()=="ba") { mouseSpeed=1; }
                float speed=mouseSpeed*MathF.Abs(Maximum-Minimum);
                if(!float.IsFinite(speed))throw new InvalidDataException($"Source cab control '{Name}' mousespeed/range product is non-finite.");
                mouseSpeed87=speed;
            }
            catch(InvalidDataException error) { PointerRefusal87=error.Message; }
            Value=Clamp(Number("value",0));Target=0;
            // The source light constructor hides its own model slot regardless
            // of an absent auto-create property. Other slots keep authored admission.
            Visible=Kind!="light"&&source.AutoCreate;
        }
        private float Clamp(float value)
        {
            if(float.IsNaN(value))value=Minimum;
            return value>Maximum?Maximum:value<Minimum?Minimum:value;
        }
        private void SetRaw(float value)
        {
            if(Kind=="light"){Visible=value>=1f;return;}
            Value=Clamp(value);TransformApplied=true;
        }
        /// <summary>Script wrapper1f39f0 calls virtual1c (target/notch setter),
        /// not the raw virtual18. Retain source epsilon and NaN comparison.</summary>
        public bool SetValue(float value)
        {
            if(Notches.Length>1)value=NativeCabControlPose.NearestNotch(value,Minimum,Maximum,Notches);
            if(!(MathF.Abs(Target-value)>BitConverter.Int32BitsToSingle(0x3ba3d70a)))return false;
            SetRaw(value);Target=value;Sound("change-notch");return true;
        }
        /// <summary>Original mouse virtual1f71f8 publishes the continuous raw
        /// control value, then separately snaps its callback target. Unlike the
        /// script setter it has no .005 epsilon. The source per-event accumulator
        /// is consumed/reset before notifying Cabin.UserSetControl.</summary>
        public bool ApplyPointerDelta(float delta)
        {
            if(Kind is not("lever" or "pullrope" or "pulllever" or "animated-lever"))return false;
            if(PointerRefusal87 is not null)throw new InvalidDataException(PointerRefusal87);
            float scaled=delta*BitConverter.Int32BitsToSingle(unchecked((int)0xbb449ba6)); // original -.003f
            SetRaw(Value+scaled*MouseSpeed);
            float target=Notches.Length>1?NativeCabControlPose.NearestNotch(Value,Minimum,Maximum,Notches):Value;
            if(Target==target)return false;
            Target=target;
            Sound(Target==1f?"lever-high":"lever-low");Sound("change-notch");
            // Original virtual40/1f760c is reached by this mouse handler,
            // not by every raw/script setter or every display update.
            sound(Target==1f?new(Name,"looping",Loop:true,FadeInMilliseconds:500):new(Name,"looping",Stop:true));
            return true;
        }
        /// <summary>Original lever update uses .2 per control update, not dt.
        /// Pullrope's release targets zero. Pointer-held controls skip relaxation.</summary>
        public bool Update()
        {
            if(Pressed)return false;
            if(Kind=="pullrope")SetRaw(Value+(0-Value)*.2f);
            else if(Kind is "lever" or "animated-lever")SetRaw(Value+(Target-Value)*.2f);
            else if(Kind=="pulllever")
            {
                // Source1faa70 relaxes towards zero AND immediately reports
                // each changed snapped target to the containing original cab.
                SetRaw(Value+(0-Value)*.2f);
                float target=Notches.Length>1?NativeCabControlPose.NearestNotch(Value,Minimum,Maximum,Notches):Value;
                if(Target!=target){Target=target;return true;}
            }
            return false;
        }
        public NativeCabControlPose Pose=>NativeCabControlPose.Lever(Value,Minimum,Maximum,AngleMinimum,AngleMaximum);
        public Matrix4 Transform
        {
            get
            {
                if(!TransformApplied)return Matrix4.Identity;
                var pose=Pose;
                if(Kind=="pullrope")return Matrix4.CreateTranslation(NativeVehicleRenderPlacement.ToRender(new(0,0,-pose.Angle)));
                // Animated controls/firebox have distinct original consumers;
                // they must not inherit the ordinary lever's rotation.
                return Kind is "needle" or "lever" or "pulllever"?NativeVehicleRenderPlacement.Rotation(pose.Orientation):Matrix4.Identity;
            }
        }
        internal State Capture()=>new(Name,Value,Target,Visible,Locked,Pressed,Text,TransformApplied,SteamPistonCycle,FireLife,BurningCoal,DoorOpen,FireVisual?.Capture());
        internal void Restore(State state)
        {Value=state.Value;Target=state.Target;Visible=state.Visible;Locked=state.Locked;Pressed=state.Pressed;Text=state.Text;TransformApplied=state.TransformApplied;
         SteamPistonCycle=state.SteamPistonCycle;FireLife=state.FireLife;BurningCoal=state.BurningCoal;DoorOpen=state.DoorOpen;
         if(state.FireVisual is {} fire)FireVisual!.Restore(fire);}
    }
    private static readonly HashSet<string> Kinds=new(StringComparer.Ordinal)
    {"needle","digital-dial-spd","digital-dial-prs","lever","pullrope","pulllever","switch","button","light","animated-lever","animated-dial","collision-proxy","firebox"};
    public TrainVehicle Vehicle {get;}
    public CabControlSources.Interior Source {get;}
    public string SourceSha256 {get;}
    public IReadOnlyDictionary<string,Control> Controls {get;}
    internal NativeGarrattFireman98? GarrattFireman98 { get; }
    /// <summary>Actual source model slot order; slot0 and decorative slots remain null.</summary>
    public IReadOnlyList<Control?> Slots {get;}
    public CabControlRuntime(TrainVehicle vehicle,CabControlSources.Interior source,string sha)
    {
        Vehicle=vehicle;Source=source;SourceSha256=sha;
        if (vehicle.Spec.PreparedSteam98 is not null && source.Kuid == PreparedGarrattCab98.InteriorKuid &&
            source.ClassName == PreparedGarrattCab98.ClassName && source.ConfigSha256 == PreparedGarrattCab98.ConfigSha256 &&
            sha == PreparedGarrattCab98.CabSha256)
            GarrattFireman98 = new();
        var controls=new Dictionary<string,Control>(StringComparer.Ordinal);var slots=new List<Control?>{null};
        foreach(var config in source.Controls.Values)
        {
            Control? control=Kinds.Contains(config.Kind)?new(config,e=>SoundRequested?.Invoke(e),source.Kuid):null;
            slots.Add(control);if(control is not null)controls.Add(control.Name,control);
            if(control?.PointerRefusal87 is {} refusal)
                DebugLog.Add(DebugSeverity.Warning,"cab-control-pointer-refused",
                    $"vehicle={vehicle.SourceKey} name='{vehicle.Name}' interior={source.Kuid} control='{control.Name}': {refusal}");
        }
        Controls=controls;Slots=slots;
    }
    public Snapshot Capture()=>new(Vehicle.SourceKey,Source.Kuid,SourceSha256,Controls.Values.Select(c=>c.Capture()).ToArray())
        { GarrattFireman = GarrattFireman98?.Capture() };
    public void Validate(Snapshot saved)
    {
        if(saved.Vehicle!=Vehicle.SourceKey||saved.Interior!=Source.Kuid||saved.SourceSha256!=SourceSha256&&!Source.AcceptsCatalogue922(saved.SourceSha256,SourceSha256)||
            saved.Controls is null||saved.Controls.Length!=Controls.Count||saved.Controls.Select(c=>c.Name).Distinct().Count()!=Controls.Count||
            saved.Controls.Any(c=>!Controls.ContainsKey(c.Name)||!float.IsFinite(c.Value)||!float.IsFinite(c.Target)||c.Text is null||
                !float.IsFinite(c.SteamPistonCycle)||!float.IsFinite(c.FireLife)||!float.IsFinite(c.BurningCoal)))
            throw new InvalidDataException("Saved cab controls differ from their original vehicle/interior source.");
        if ((saved.GarrattFireman is null) != (GarrattFireman98 is null))
            throw new InvalidDataException("Saved fireman state differs from its authored cabin.");
        if (saved.GarrattFireman is { } fireman) NativeGarrattFireman98.Validate(fireman);
        foreach(var c in saved.Controls)
            if(c.FireVisual is {} fire)
            {
                if(Controls[c.Name].FireVisual is null)throw new InvalidDataException("FireBox continuation belongs to a different control kind.");
                NativeCabFireBox.Validate(fire);
            }
    }
    public void Restore(Snapshot saved)
    {
        Validate(saved);
        foreach(var state in saved.Controls)Controls[state.Name].Restore(state);
        if (saved.GarrattFireman is { } fireman) GarrattFireman98!.Restore(fireman);
    }
}
