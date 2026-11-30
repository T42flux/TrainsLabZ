#if TRAINZLAB_SURVEYOR_90S1
using System.Text;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    internal (SurveyorNativeActor Record, string Name) TracksideProperties98(SurveyorEditorActor key)
    {
        Ready(false);
        var source = Source(key.Session);
        return (source.TracksideActor97(key.Id), source.TracksideName98(key.Id));
    }

    internal void SetTracksideProperties98(SurveyorEditorActor key, string name, byte layer)
    {
        Ready();
        var actor = EditableTrackside98(key);
        var source = Source(key.Session);
        string original = source.TracksideName98(key.Id);
        if (name == original && layer == actor.Layer) return;
        if (layer != actor.Layer)
        {
            Destination(key.Session, layer);
            if (TracksideLayerConflict98(key, layer).HasValue)
                throw new InvalidOperationException("The trackside object cannot move above its attached track layer.");
        }

        var nameBytes = Encoding.UTF8.GetBytes(name + "\0");
        Change(key.Session ? Domain.Session : Domain.Route,"Trackside properties",() =>
            source.SetTracksideProperties98(key.Id,nameBytes,layer));
    }

    internal bool TracksideNameConflict98(SurveyorEditorActor key, string name)
    {
        Ready(false);
        return name.Length != 0 && name != Source(key.Session).TracksideName98(key.Id) &&
            (_route.HasTracksideName98(name, key.Session ? null : key.Id) ||
             _session.HasTracksideName98(name, key.Session ? key.Id : null));
    }

    internal byte? TracksideLayerConflict98(SurveyorEditorActor key, byte targetLayer)
    {
        Ready(false);
        var source = Source(key.Session);
        if (source.TracksideActor97(key.Id).Layer == targetLayer) return null;
        var coordinate = source.TracksideCoordinate98(key.Id);
        return coordinate.Edge < 0 ? null : TracksideRailAboveLayer98((uint)coordinate.Edge,targetLayer);
    }

    private byte? TracksideRailAboveLayer98(uint handle,byte targetLayer)
    {
        // The original Properties command tests [target + 1, 255] against
        // the attached span's current layer through vtable slot +0x108.
        foreach (var reference in _trackBanks20.LayerReferences())
            if (reference.Id == handle && reference.Layer > targetLayer)
                return reference.Layer;
        return null;
    }

    internal (float Inner, float Outer)? TracksideWindow98(SurveyorEditorActor key)
    {
        Ready(false);
        return Source(key.Session).TracksideWindow98(key.Id);
    }

    internal void RequireTracksideRadiusEdit98(SurveyorEditorActor key)
    {
        Ready();
        _ = EditableTrackside98(key);
    }
}

public sealed partial class SurveyorEditorDesktop
{
    private SurveyorEditorActor? _radiusActor98;
    private float _radiusBefore98;
    private float _radiusInner98;
    private float _radiusOuter98;

    private void MoveTracksideRadius98(float deltaY)
    {
        if (_radiusActor98 is null || _viewSize90.Y <= 0) return;
        // ANG1 0x453564 normalizes the pointer delta, 0x470b10 scales
        // it by three, and 0x48f810 consumes the vertical component.
        float dy = deltaY / _viewSize90.Y;
        _radiusOuter98 = Math.Clamp(_radiusOuter98 + (dy * 3f) * -60f, 0f, 500f);
        _radiusInner98 = MathF.Min(_radiusInner98, _radiusOuter98);
        TriggerRadius96 = _radiusOuter98;
    }

    private void FinishTracksideRadius98(bool accept)
    {
        if (_radiusActor98 is not { } actor) return;
        _radiusActor98 = null;
        if (accept) _editor.SetTracksideRadius98(actor,_radiusInner98,_radiusOuter98);
        else TriggerRadius96 = _radiusBefore98;
    }
}
#endif
