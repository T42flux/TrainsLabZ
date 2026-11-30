#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Linq;
using System.Globalization;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build97: the Track group's trackside-object (TOBJ) and track-mark (TMMD) modes place real MOTrackside2
/// records on the track (signals, signs, track marks, triggers, direction markers); tapping one you placed flips it.
/// The trigger-radius tools read and write the real range of track marks/triggers (originals included).</summary>
public sealed partial class SurveyorEditorDesktop
{
    internal SurveyorNativeKuid? TracksideSelection97=>_trackside97;
    internal (string Key,string Name,Action Pick,bool Selected)[] TracksideRows97()
    {
        var list=_editor.TracksideTemplates97(TrackMode96==2);
        if (_trackside97 is null || list.All(item => item.Key != _trackside97))
        {
            var saved = _editor.Preferences93?.Values;
            SurveyorNativeKuid? hint=null;
            if (saved?.DefaultToLastUsedAssets == true)
            {
                hint=PaletteKey98(saved.LastTrackObjectContent,saved.LastTrackObjectPackedUser);
                if (TrackMode96 == 2)
                    hint=PaletteKey98(saved.LastTrackmarkContent,saved.LastTrackmarkPackedUser)??hint;
            }
            _trackside97 = list.FirstOrDefault(item => item.Key == hint)?.Key ?? list.FirstOrDefault()?.Key;
        }
        return list.Select(t=>(t.Key.ToString(),t.Name,(Action)(()=>SelectTrackside97(t.Key)),_trackside97==t.Key)).ToArray();
    }

    internal void SelectTrackside97(SurveyorNativeKuid key)
    {
        _trackside97=key;
        RememberTracksideSelection98(key);
    }
    private void PlaceTrackside97Tool(SurveyorWorldRay ray)
    {
        float density=UiDensity93>0?UiDensity93:1;
        if (_viewCamera90 is { } camera &&
            _editor.PickTrackside97(camera,_viewPixel90,_viewSize90,TrackMode96==2,24*density,exactMode:true) is { } near &&
            _editor.IsUserTrackside97(near) &&
            _editor.ReadTrackside98(near).Tag != SurveyorManualJunctionWire98.Tag)
        {
            _editor.RotateTrackside98(near);
            Status = "Direction flipped.";
            return;
        }
        var list=_editor.TracksideTemplates97(TrackMode96==2);var template=list.FirstOrDefault(t=>t.Key==_trackside97)??list.FirstOrDefault();
        if(template is null){Status=TrackMode96==2?"This route has no track marks to copy.":"This route has no trackside objects to copy.";return;}
        var actor = _editor.PlaceTrackside97(SessionScope,template,ray,_viewCamera90?.Position??ray.Origin,ActiveLayer);
        Status=template.Name+" placed.";
        if (TrackMode96 == 2 && SurveyorTrackside97.Wire(template.Key) is "-1:6131" or "-1:6132")
            OpenDialog96?.Invoke("TracksideProperties",actor);
    }
    private void EditTrackside98(string tool)
    {
        if (_viewCamera90 is not { } camera) return;
        float density = UiDensity93 > 0 ? UiDensity93 : 1;
        var hit = tool switch
        {
            "TracksideDelete" => _editor.PickTracksideDelete98(camera,_viewPixel90,_viewSize90,TrackMode96==2,24*density),
            "TracksideMove" => _editor.PickTracksideMove98(camera,_viewPixel90,_viewSize90,TrackMode96==2,24*density),
            _ => _editor.PickTrackside97(camera,_viewPixel90,_viewSize90,TrackMode96==2,24*density,exactMode:true)
        };
        if (hit is not { } actor)
        {
            if (tool == "TracksideGet") Status = TrackMode96 == 2 ? "Touch a track mark." : "Touch a trackside object.";
            if (tool == "TMPR") Status = TrackMode96 == 2
                ? "Touch a track mark or trigger to edit its properties."
                : "Touch a trackside object to edit its properties.";
            return;
        }
        if (tool == "TracksideMove")
        {
            _editor.BeginTracksideMove98(actor,TrackMode96 == 2);
            _pointer96 = true;
            return;
        }
        if (tool == "TracksideRotate")
        {
            _editor.RotateTrackside98(actor);
            Status = "Direction flipped.";
            return;
        }
        if (tool == "TMPR")
        {
            OpenDialog96?.Invoke("TracksideProperties",actor);
            return;
        }
        if (tool == "TracksideDelete")
        {
            _editor.DeleteTrackside98(actor);
            Status = "Trackside object deleted.";
            return;
        }
        var target = _editor.ReadTrackside98(actor);
        var template = _editor.TracksideTemplates97(TrackMode96 == 2).FirstOrDefault(row => row.Key == target.Asset);
        if (template is null) { Status = "This asset is unavailable in the current palette."; return; }
        SelectTrackside97(target.Asset);
        SelectTool96("TPLC");
        _catalogueGetReveal98 = ("TRKS", template.Key.ToString());
        Status = template.Name;
    }

    private bool TriggerRadius97Tool(string tool,float x,float y)
    {
        if(_viewCamera90 is not{}camera)return false;float density=UiDensity93>0?UiDensity93:1;
        var mark=_editor.PickTrackside97(camera,_viewPixel90,_viewSize90,true,40*density);if(mark is null)return false;
        if (_editor.TracksideWindow98(mark.Value) is not { } window)
        { Status="This marker has no trigger radius."; return true; }
        string F(float v)=>v.ToString("0",CultureInfo.InvariantCulture);
        switch(tool)
        {
            case "TRGT":TriggerRadius96=window.Outer;Status="Trigger radius: "+F(window.Outer)+" m";break;
            case "TRST":_editor.SetTracksideRange97(mark.Value,TriggerRadius96);Status="Trigger radius set: "+F(TriggerRadius96)+" m";break;
            case "TRAD":
                _editor.RequireTracksideRadiusEdit98(mark.Value);
                _radiusActor98 = mark;
                _radiusBefore98 = TriggerRadius96;
                _radiusInner98 = window.Inner;
                _radiusOuter98 = TriggerRadius96 = window.Outer;
                _pointer96 = true;
                break;
        }
        return true;
    }
}
#endif
