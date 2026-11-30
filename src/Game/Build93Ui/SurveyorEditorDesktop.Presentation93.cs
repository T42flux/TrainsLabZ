#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

// UI-only addition over the Surveyor lane's typed, identity-checked backend.
public sealed partial class SurveyorEditorDesktop
{
    public Action? NavigationHelpRequested93 {get;set;}
    // Read the SAME right boundary used by the actual editor's PointerDown.
    // LayoutCoreEditor90 updates it, including expanded authoring panels. Do not
    // run Layout again from an input/paint reader or invent a whole-window view.
    public (float X,float Y,float W,float H) NavigationSceneBounds93(float width,float height)
    {
        if(!float.IsFinite(width)||!float.IsFinite(height)||!float.IsFinite(_panelLeft)||width<=0||height<=0||_panelLeft<=0||_panelLeft>width)return default;
        return(0,0,_panelLeft,height);
    }
    private bool _authoringOpen93,_navigationPlaceArmed93;
    private int _authoringPage93,_authoringRule93,_authoringProperty93,_authoringMarker93;
    private int _navigationTarget93;
    private SurveyorNavigationIcon93 _navigationIcon93;
    private SurveyorAuthoringDocument93? _authoringSnapshot93;
    private long _authoringRevision93=-1;
    private long _authoringFieldsRevision93=-1;
    private bool? _authoringContextSession93;
    private void CancelAuthoringPresentation93()=>_navigationPlaceArmed93=false;

    private SurveyorAuthoringDocument93 AuthoringSnapshot93()
    {
        if(_authoringSnapshot93 is null||_authoringRevision93!=Authoring93.Revision)
        {_authoringSnapshot93=Authoring93.Snapshot();_authoringRevision93=Authoring93.Revision;}
        if(_authoringFieldsRevision93!=Authoring93.Revision&&_textFocus90?.StartsWith("authoring93-",StringComparison.Ordinal)!=true)
        {
            foreach(var key in _text90.Keys.Where(k=>k.StartsWith("authoring93-",StringComparison.Ordinal)).ToArray())_text90.Remove(key);
            _authoringFieldsRevision93=Authoring93.Revision;
        }
        return _authoringSnapshot93;
    }
    private void SetAuthoringField93(string key,string value,int limit=32768)
    {
        key="authoring93-"+key;var editor=new NativeSettingsEditor(false,checked((uint)limit));
        editor.InsertText(value);_text90[key]=editor;
    }
    private string AuthoringField93(string key)=>Text90("authoring93-"+key).Text;
    private void SelectAuthoringPage93(int page)
    {
        EndTextEntry90();Cancel();_navigationPlaceArmed93=false;_authoringPage93=page;
        if(page==2)_authoringMarker93=-1;
        foreach(var key in _text90.Keys.Where(k=>k.StartsWith("authoring93-",StringComparison.Ordinal)).ToArray())_text90.Remove(key);
    }
    private bool DispatchAuthoringPointer93(SurveyorWorldRay actualRay,out bool handled)
    {
        handled=_authoringOpen93&&_navigationPlaceArmed93;
        if(!handled)return false;
        var snapshot=AuthoringSnapshot93();
        if(snapshot.Rules.Length==0)throw new InvalidOperationException("Select an actual source objective rule first.");
        string rule=snapshot.Rules[Math.Clamp(_authoringRule93,0,snapshot.Rules.Length-1)].SourceKey;
        string objective=Authoring93.ObjectiveIdForRule93(rule);
        bool placed=PlaceNavigationMarker93(actualRay,AuthoringField93("marker-id"),objective,rule,
            _navigationIcon93,AuthoringField93("target"),objective);
        if(placed){_navigationPlaceArmed93=false;Status="Marker editing anchor placed. Guidance follows the selected canonical target; save the session.";}
        return placed;
    }

    // Owner calls immediately BEFORE returning LayoutCoreEditor90's controls.
    // This never replaces a mixed editor supplier or duplicates its event loop.
    private void AppendAuthoringPresentation93(List<SurveyorS1Control> controls,float width,float height)
    {
        float s=MathF.Min(width/1258,height/720),left=width-330*s;
        void Button(string id,string label,float y,Action action,bool enabled=true,float x=0,float ww=310)
        {
            controls.Add(new(id,label,left+(8+x)*s,y*s,ww*s,30*s,enabled&&!_modal,false));
            if(enabled&&!_modal)_actions[id]=()=>{EndTextEntry90();action();};
        }
        Button("editor-authoring93-toggle",_authoringOpen93?"Close session/route properties":"Session / route properties",92,()=>
        {_authoringOpen93=!_authoringOpen93;_navigationPlaceArmed93=false;Cancel();});
        if(!_authoringOpen93||_editor.HasFault)return;
        if(_authoringContextSession93!=SessionScope)
        {_authoringContextSession93=SessionScope;SelectAuthoringPage93(_authoringPage93);}
        // Preserve scope, top toolbar and modal ownership; replace only the
        // active sidebar, not underlying tools/terrain/history implementations.
        controls.RemoveAll(c=>c.X>=left&&c.Y>=130*s);
        var snapshot=AuthoringSnapshot93();
        if(Authoring93.PreviewActive)
        {
            foreach(string id in new[]{"editor-route-scope","editor-session-scope"})
            {
                int at=controls.FindIndex(c=>c.Id==id);
                if(at>=0)controls[at]=controls[at] with{Enabled=false};_actions.Remove(id);
            }
        }
        void Field(string key,string label,float y,string initial="",int limit=32768)
        {
            string full="authoring93-"+key;
            if(!_text90.ContainsKey(full))SetAuthoringField93(key,initial,limit);
            var text=Text90(full);Button("editor-field:"+full,label+": "+text.DisplayText,y,()=>_textFocus90=full);
        }
        // Named choices instead of raw numbers (build93 Surveyor UI pass).
        void Cycle(string key,string label,float y,string initial,string[] names,int offset=0)
        {
            string full="authoring93-"+key;if(!_text90.ContainsKey(full))SetAuthoringField93(key,initial,16);
            int current=int.TryParse(AuthoringField93(key),NumberStyles.Integer,CultureInfo.InvariantCulture,out int parsed)?parsed:-offset;
            int index=Math.Clamp(current+offset,0,names.Length-1);
            Button("editor-authoring93-cycle-"+key,label+": "+names[index],y,()=>SetAuthoringField93(key,((index+1)%names.Length-offset).ToString(CultureInfo.InvariantCulture),16));
        }
        string[] pages=["Properties","Rules","Markers","Environment"];
        for(int i=0;i<pages.Length;i++){int page=i;Button("editor-authoring93-page-"+i,pages[i],134+i*32,()=>SelectAuthoringPage93(page));}
        switch(_authoringPage93)
        {
            case 0:
                var properties=SessionScope?snapshot.SessionProperties:snapshot.RouteProperties;
                Field("name",SessionScope?"Session name":"Route name",276,properties.Name,1024);
                Field("description","Description",310,properties.Description);
                Button("editor-authoring93-properties-apply","Apply properties",350,()=>
                    Authoring93.SetProperties(SessionScope?SurveyorScope93.Session:SurveyorScope93.Route,
                        new(AuthoringField93("name"),AuthoringField93("description"))));
                break;
            case 1:
                if(snapshot.Rules.Length==0){Button("editor-authoring93-no-rules","No source rules in this session",276,()=>{},false);break;}
                _authoringRule93=Math.Clamp(_authoringRule93,0,snapshot.Rules.Length-1);
                var rule=snapshot.Rules[_authoringRule93];
                Button("editor-authoring93-rule",rule.SourceKey+" "+rule.Script,276,()=>
                {_authoringRule93=(_authoringRule93+1)%snapshot.Rules.Length;_authoringProperty93=0;SelectAuthoringPage93(1);},SessionScope);
                var properties93=rule.Instance.EnumerateObject().Where(p=>!p.Name.StartsWith("__",StringComparison.Ordinal)).ToArray();
                if(properties93.Length>0)
                {
                    _authoringProperty93=Math.Clamp(_authoringProperty93,0,properties93.Length-1);var property=properties93[_authoringProperty93];
                    Button("editor-authoring93-property",property.Name,310,()=>{_authoringProperty93=(_authoringProperty93+1)%properties93.Length;_text90.Remove("authoring93-value");},SessionScope);
                    Field("value","Typed JSON value",344,property.Value.GetRawText());
                    Button("editor-authoring93-rule-apply","Apply source property",382,()=>
                    {using var json=JsonDocument.Parse(AuthoringField93("value"));Authoring93.SetRuleProperty(rule.SourceKey,property.Name,json.RootElement.Clone());},SessionScope);
                }
                Button("editor-authoring93-rule-clone","Add from selected source template",420,()=>Authoring93.AddRuleFromAdmittedTemplate93(rule.SourceKey),SessionScope&&snapshot.RuleGraph is not null);
                Field("parent","Parent source key (blank = root)",454,"",256);
                Field("position","Child position",488,"0",16);
                Button("editor-authoring93-rule-reparent","Move rule in hierarchy",522,()=>Authoring93.ReparentRule93(rule.SourceKey,
                    string.IsNullOrWhiteSpace(AuthoringField93("parent"))?null:AuthoringField93("parent"),int.Parse(AuthoringField93("position"),CultureInfo.InvariantCulture)),SessionScope&&snapshot.RuleGraph is not null);
                Button("editor-authoring93-rule-remove","Delete added rule",556,()=>Authoring93.DeleteUserRule93(rule.SourceKey),SessionScope&&rule.SourceKey.StartsWith("user-rules/",StringComparison.Ordinal));
                break;
            case 2:
                var targets=Authoring93.CanonicalNavigationTargets93;
                Button("editor-authoring93-marker-rule",snapshot.Rules.Length==0?"No source objective rules":"Rule: "+snapshot.Rules[Math.Clamp(_authoringRule93,0,snapshot.Rules.Length-1)].SourceKey,276,
                    ()=>_authoringRule93=(_authoringRule93+1)%snapshot.Rules.Length,SessionScope&&snapshot.Rules.Length>0);
                Button("editor-authoring93-marker-kind","Icon: "+_navigationIcon93,310,()=>_navigationIcon93=(SurveyorNavigationIcon93)(((int)_navigationIcon93+1)%9),SessionScope);
                Field("marker-id","Marker ID (blank = new)",344,"",256);
                string objective=snapshot.RuleGraph is not null&&snapshot.Rules.Length>0?Authoring93.ObjectiveIdForRule93(snapshot.Rules[Math.Clamp(_authoringRule93,0,snapshot.Rules.Length-1)].SourceKey):"No admitted objective metadata";
                Button("editor-authoring93-marker-objective",objective,378,()=>{},false);
                if(!_text90.ContainsKey("authoring93-target"))SetAuthoringField93("target",targets.FirstOrDefault()??"");
                Button("editor-authoring93-marker-target","Target: "+(targets.Count==0?"No canonical targets":AuthoringField93("target")),412,()=>
                {_navigationTarget93=(_navigationTarget93+1)%targets.Count;SetAuthoringField93("target",targets[_navigationTarget93]);},SessionScope&&targets.Count>0);
                Button("editor-authoring93-marker-completion","Completion: actual selected rule state",446,()=>{},false);
                Button("editor-authoring93-marker-place",_navigationPlaceArmed93?"Tap beside the selected target…":"Place marker editing anchor",484,()=>
                {Cancel();if(string.IsNullOrWhiteSpace(AuthoringField93("marker-id")))SetAuthoringField93("marker-id",Guid.NewGuid().ToString("N"));_navigationPlaceArmed93=true;Status="Tap the selected target's area. Runtime guidance uses that canonical target, not an invented coordinate goal.";},SessionScope&&snapshot.Rules.Length>0&&snapshot.RuleGraph is not null&&targets.Contains(AuthoringField93("target")));
                Button("editor-authoring93-marker-existing",snapshot.Markers.Length==0?"No authored markers":_authoringMarker93<0?"Choose existing marker":"Selected: "+snapshot.Markers[Math.Clamp(_authoringMarker93,0,snapshot.Markers.Length-1)].Id+" (next)",520,()=>
                {
                    _authoringMarker93=(_authoringMarker93+1)%snapshot.Markers.Length;var marker=snapshot.Markers[_authoringMarker93];
                    SetAuthoringField93("marker-id",marker.Id);SetAuthoringField93("target",marker.TargetEntityId);
                    _navigationIcon93=marker.Icon;_authoringRule93=Array.FindIndex(snapshot.Rules,r=>r.SourceKey==marker.RuleId);
                },SessionScope&&snapshot.Markers.Length>0);
                Button("editor-authoring93-marker-delete","Delete selected marker",554,()=>Authoring93.DeleteMarker(AuthoringField93("marker-id")),SessionScope&&snapshot.Markers.Any(m=>m.Id==AuthoringField93("marker-id")));
                Button("editor-authoring93-marker-help","How to place / follow markers",590,()=>
                {if(NavigationHelpRequested93 is {} help)help();else Status=NavigationHelp93;});
                break;
            case 3:
                var environment=Authoring93.EffectiveEnvironment;
                Field("hours","World time (0–24)",276,environment?.Hours.ToString(CultureInfo.InvariantCulture)??"");
                Field("rate","Source clock rate index",310,environment?.RateIndex.ToString()??"");
                Cycle("weather","Weather",344,environment?.WeatherKind.ToString(CultureInfo.InvariantCulture)??"0",global::TrainzLab.Engine.EnvironmentDraft92.WeatherNames);
                Cycle("weather-mode","Weather mode",378,environment?.WeatherMode.ToString(CultureInfo.InvariantCulture)??"0",global::TrainzLab.Engine.EnvironmentDraft92.ModeNames);
                Field("date","Date YYYY-MM-DD",412,environment?.IsoDate??"");
                Cycle("derail","Derailment type",586,environment?.DerailLevel?.ToString(CultureInfo.InvariantCulture)??"-1",SurveyorEnvironment93.DerailNames,1);
                Button("editor-authoring93-preview","Preview environment",450,()=>
                {
                    int derail93=int.Parse(AuthoringField93("derail"),CultureInfo.InvariantCulture);
                    var value=new SurveyorEnvironment93(double.Parse(AuthoringField93("hours"),CultureInfo.InvariantCulture),
                        int.Parse(AuthoringField93("rate"),CultureInfo.InvariantCulture),int.Parse(AuthoringField93("weather"),CultureInfo.InvariantCulture),
                        int.Parse(AuthoringField93("weather-mode"),CultureInfo.InvariantCulture),string.IsNullOrWhiteSpace(AuthoringField93("date"))?null:AuthoringField93("date"),
                        derail93<0?null:derail93);
                    if(Authoring93.PreviewActive)Authoring93.UpdateEnvironmentPreview(value);
                    else Authoring93.BeginEnvironmentPreview(SessionScope?SurveyorScope93.Session:SurveyorScope93.Route,value);
                });
                Button("editor-authoring93-preview-apply","Apply preview",486,Authoring93.ApplyEnvironmentPreview,Authoring93.PreviewActive);
                Button("editor-authoring93-preview-cancel","Cancel preview",520,Authoring93.CancelEnvironmentPreview,Authoring93.PreviewActive);
                Button("editor-authoring93-route-defaults","Use route environment defaults",554,Authoring93.ClearSessionEnvironment,SessionScope&&!Authoring93.PreviewActive);
                break;
        }
    }
}
#endif
