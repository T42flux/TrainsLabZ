"""Supplier edits added with wq.py."""

edit('SurveyorExtras96.cs', r'''    public static float[] A(Vector3 v) => new[] { v.X, v.Y, v.Z };''',
    r'''    public static float[] A(Vector3 v) => new[] { v.X, v.Y, v.Z };

    internal static Vector3 RulerRun96(Vector3 start, Vector3 end) => new(end.X - start.X, 0f, end.Z - start.Z);

    // ANG1 0x483738 compares the raw hit to the opposite ruler end at its
    // stored zero height. Both ends are rendered against the terrain later.
    internal static bool CanMoveRulerEnd96(Vector3 opposite, Vector3 hit) =>
        RulerRun96(opposite, hit).LengthSquared + hit.Y * hit.Y > 1f;''')

edit('SurveyorEditorDesktop.Tools96.cs', r'''                var hit = Hit96(ray); if (hit is null || _rulerDraft96 is not { } ruler) return;
                if (_rulerEnd96 == 0) ruler.A = SurveyorExtras96.A(hit.Position);''',
    r'''                var hit = Hit96(ray); if (hit is null || _rulerDraft96 is not { } ruler) return;
                if (_tool96 == "MRUL" && !SurveyorExtras96.CanMoveRulerEnd96(
                    SurveyorExtras96.V(_rulerEnd96 == 0 ? ruler.B : ruler.A), hit.Position)) return;
                if (_rulerEnd96 == 0) ruler.A = SurveyorExtras96.A(hit.Position);''')

edit('SurveyorEditorDesktop.Tools96.cs', r'''            if (_rulerDrag96 == Extras96.Rulers.Count)
            {
                CommitCameraRulerEdit96(candidate => candidate.Rulers.Add(ruler));
            }''',
    r'''            if (_rulerDrag96 == Extras96.Rulers.Count)
            {
                // ANG1 0x483f08 removes new rulers shorter than a metre.
                if (SurveyorExtras96.RulerRun96(SurveyorExtras96.V(ruler.A), SurveyorExtras96.V(ruler.B)).LengthSquared >= 1f)
                    CommitCameraRulerEdit96(candidate => candidate.Rulers.Add(ruler));
            }''')

edit('SurveyorWorldHelpers98.cs', r'''            if((end-start).Length<.01f)end+=.005f*Vector3.UnitX;
            var direction=end-start;''',
    r'''            var direction=SurveyorExtras96.RulerRun96(start,end);
            if(direction.Length<.01f)
            {
                end+=.005f*Vector3.UnitX;
                direction=SurveyorExtras96.RulerRun96(start,end);
            }''')

edit('TrainzLabWindow.SurveyorRuler98.cs', r'''        var direction = end - start;
        float length = direction.Length;
        if (length < .01f)
        {
            end = start + .005f * Vector3.UnitX;
            direction = end - start;
            length = .005f;
        }''',
    r'''        var direction = SurveyorExtras96.RulerRun96(start, end);
        float length = direction.Length;
        if (length < .01f)
        {
            end = start + .005f * Vector3.UnitX;
            direction = SurveyorExtras96.RulerRun96(start, end);
            length = .005f;
        }''')

edit('TrainzLabWindow.SurveyorRuler98.cs', r'''using OpenTK.Mathematics;

namespace TrainzLab.Engine;''',
    r'''using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;''')
