#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal readonly record struct SurveyorTracksideMove98(SurveyorNativeCoordinate Position, uint Yaw, NativeTrackCoordinate Coordinate);

internal static class SurveyorTracksideDraw98
{
    internal static (Matrix4 Model, Vector3 Min, Vector3 Max) Resolve(SceneryBatch batch, int slot)
    {
        var model = batch.Models[slot];
        var min = batch.WorldMin[slot];
        var max = batch.WorldMax[slot];
        Matrix4 move = Matrix4.Identity, preview = Matrix4.Identity;
        bool moved = batch.SurveyorTracksideMoves98?.TryGetValue(slot, out move) == true;
        bool previewed = batch.SurveyorTracksidePreview98?.TryGetValue(slot, out preview) == true;
        if (!moved && !previewed) return (model,min,max);
        Matrix4 delta = moved ? previewed ? move * preview : move : preview;
        var lo = new Vector3(float.PositiveInfinity);
        var hi = new Vector3(float.NegativeInfinity);
        for (int i = 0; i < 8; i++)
        {
            var point = Vector3.TransformPosition(new((i & 1) == 0 ? min.X : max.X,
                (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z), delta);
            lo = Vector3.ComponentMin(lo, point);
            hi = Vector3.ComponentMax(hi, point);
        }
        return (model * delta,lo,hi);
    }
}

public sealed partial class SurveyorEditorSession
{
    private sealed record TracksideDrag98(SurveyorEditorActor Actor, SurveyorNativeActor Start,
        NativeTrackCoordinate Coordinate, float Side, float Height, bool Marker)
    {
        internal SurveyorTracksideMove98? Move { get; set; }
    }

    private TracksideDrag98? _tracksideDrag98;

    internal void BeginTracksideMove98(SurveyorEditorActor key, bool marker)
    {
        var drag = CaptureTracksideAttachment98(key, marker, out _);
        _scene.BeginTracksidePreview98(key);
        _tracksideDrag98 = drag;
    }

    internal void PreviewTracksideMove98(SurveyorWorldRay ray, Camera? camera, Vector2 viewport)
    {
        Thread();
        if (_tracksideDrag98 is not { } drag) return;
        var signedSide = drag.Coordinate.Flipped ? drag.Side : -drag.Side;
        var positionUnderPointer = _terrainScene.Pick(ray)?.Position;
        var picked = positionUnderPointer is { } ground && camera is not null && viewport.X > 0 && viewport.Y > 0
            ? PickTracksideProjected98(ground,camera,viewport,signedSide) : null;
        if (picked is null && TrackPoint97(ray,validate:false) is { } hit && IsTracksideRail98((uint)hit.Handle))
            picked = ((uint)hit.Handle,hit.Arc);
        if (picked is not { } target) return;
        if (target.Owner != (uint)drag.Coordinate.Edge && TracksideRailAboveLayer98(target.Owner,drag.Start.Layer).HasValue)
        {
            _scene.SetTracksidePreview98(null);
            drag.Move = null;
            return;
        }
        var route = _trainRoute93!.Route;
        int handle = checked((int)target.Owner);
        if (!route.TryLength(handle, out float length) || !(length > 0)) return;
        var coordinate = new NativeTrackCoordinate(handle,Math.Clamp(target.Arc,0,length),true);
        coordinate = MatchTracksideFacing98(route, drag.Coordinate, coordinate, length, drag.Marker);
        if (coordinate.Edge == drag.Coordinate.Edge && coordinate.Flipped == drag.Coordinate.Flipped &&
            MathF.Abs(coordinate.Distance - drag.Coordinate.Distance) < .001f)
        {
            _scene.SetTracksidePreview98(null);
            drag.Move = null;
            return;
        }
        var move = TracksidePose98(route, coordinate, drag.Side, drag.Height);
        if (move is null) return;
        bool followGradient = Source(drag.Actor.Session).Catalog.TracksideTemplates97
            .TryGetValue(drag.Start.Asset, out var template) && template.FollowGradient98;
        var before = NativeTracksideHeading98
            .ResolveOrientation(CurrentSource20, drag.Coordinate, drag.Start.YawBits, followGradient)
            .Model(drag.Start.Position);
        Quaternion? grade = followGradient ? NativeTracksideHeading98.GradedOrientation(route.Tangent(coordinate, true)) : null;
        var after = new NativeTracksideHeading98.Orientation(move.Value.Yaw, grade).Model(move.Value.Position);
        _scene.SetTracksidePreview98(Matrix4.Invert(before) * after);
        drag.Move = move;
    }

    private SurveyorTracksideMove98? TracksidePose98(NativeAuthoredTrackRoute route,
        NativeTrackCoordinate coordinate, float side, float height)
    {
        var sample = route.Sample(coordinate);
        var tangentAt = route.Tangent(coordinate);
        float square = tangentAt.Y * tangentAt.Y + tangentAt.X * tangentAt.X;
        if (!(square > 0)) return null;
        float magnitude = square * (1f / MathF.Sqrt(square));
        var position = SurveyorNativeCoordinate.FromLocal((short)sample.Sector, (short)(sample.Sector >> 16),
            sample.Position.X, sample.Position.Y, sample.Position.Z + height);
        position = BridgeGuideGeometry97f11.OffsetKnot(position,
            new(side * (tangentAt.Y / magnitude), -side * (tangentAt.X / magnitude)));
        uint yaw = NativeTracksideHeading98.FromTangent(tangentAt);
        LoadedPosition(position);
        return new(position, yaw, coordinate);
    }

    private SurveyorNativeActor EditableTrackside98(SurveyorEditorActor key)
    {
        Bank(key.Session);
        var actor = Source(key.Session).TracksideActor97(key.Id);
        if ((LayerFlagsCached97f10(actor.Layer) & 6) != 0)
            throw new InvalidOperationException("The trackside object's layer is hidden or locked.");
        return actor;
    }

    private TracksideDrag98 CaptureTracksideAttachment98(SurveyorEditorActor key, bool marker, out float length)
    {
        RequireTrainRoute93();
        var source = Source(key.Session);
        bool stockJunction = source.TryDirectStockJunctionMotion98(key.Id,out var stock,out var stockCoordinate) && !marker;
        var actor = stockJunction ? stock! : EditableTrackside98(key);
        if (stockJunction) Destination(key.Session,actor.Layer);
        var coordinate = stockJunction ? stockCoordinate : source.TracksideCoordinate98(key.Id);
        var route = _trainRoute93!.Route;
        if (!route.TryLength(coordinate.Edge, out length) || !(length > 0))
            throw new InvalidOperationException("The object has no attached rail.");
        float height = actor.Position.Z - route.Sample(coordinate).Position.Z;
        if (!TryOriginalTracksideOffset98(actor.Asset, out float side))
        {
            Vector3 world = SurveyorSourcePacketView96.World(actor.Position);
            Vector3 tangent = route.Tangent(coordinate);
            Vector3 normal = new(tangent.Y, 0, tangent.X);
            side = normal.LengthSquared > 0 ? Vector3.Dot(world - route.Position(coordinate), normal.Normalized()) : 0;
        }
        return new(key, actor, coordinate, side, height, marker);
    }

    internal void RotateTrackside98(SurveyorEditorActor key)
    {
        var actor = CaptureTracksideAttachment98(key, false, out float length);
        var old = actor.Coordinate;
        // ANG1 0x4890f0 and 0x4905b0 mirror the arc before changing the facing byte.
        var coordinate = old with { Distance = length > old.Distance ? length - old.Distance : 0, Flipped = !old.Flipped };
        if (TracksidePose98(_trainRoute93!.Route, coordinate, actor.Side, actor.Height) is not { } move)
            throw new InvalidOperationException("The object's rail has no direction.");
        CommitTracksidePose98(key, move, "Rotate trackside actor");
    }

    private bool IsTracksideRail98(uint handle) => CurrentSource20.Links.TryGetValue(handle,out var link) &&
        _actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid,out var asset) &&
        NativeTopologyGraph93.SourceClass93(_actualScene18.Assets,link,asset) == "rail";

    private (uint Owner,float Arc)? PickTracksideProjected98(Vector3 query,Camera camera,Vector2 viewport,
        float side, IEnumerable<uint>? owners = null)
    {
        var viewProjection = camera.ViewMatrix * camera.ProjectionMatrix(viewport.X / viewport.Y);
        Vector2? Project(Vector3 point)
        {
            var clip = Vector4.TransformRow(new Vector4(point,1),viewProjection);
            if (clip.W <= 0) return null;
            float x = (1 + clip.X / clip.W) * .5f, y = (1 - clip.Y / clip.W) * .5f;
            return x is > 0 and < 1 && y is > 0 and < 1 ? new Vector2(x,y) : null;
        }
        return PickProjectedSplineCore98(query,camera.Position,Project,
            (owners ?? CurrentSource20.NativeCurves.Keys).Where(IsTracksideRail98),true,side);
    }

    internal Vector3 TrackmarkPreviewPosition98(SurveyorEditorActor actor,Vector3 stored) =>
        _tracksideDrag98 is { Move: { } move } drag && drag.Actor == actor
            ? SurveyorSourcePacketView96.World(move.Position) : stored;

    private static NativeTrackCoordinate MatchTracksideFacing98(NativeAuthoredTrackRoute route,
        NativeTrackCoordinate source, NativeTrackCoordinate candidate, float length, bool marker)
    {
        // 0x48fc08 preserves a mark's facing byte. 0x494944 follows each endpoint
        // of a trackside object's old span, allowing up to ten connected spans.
        bool? flip = marker || source.Edge == candidate.Edge ? source.Flipped != candidate.Flipped : null;
        if (flip is null)
        {
            foreach (bool direction in new[]{true,false})
            {
                var cursor = source;
                for (int hop = 0; hop < 10; hop++)
                {
                    if (!route.TryContinue(cursor,direction,out int next,out bool facing) || next == source.Edge) break;
                    var adjacent = new NativeTrackCoordinate(next,0,facing);
                    if (!route.TryContinue(adjacent,!direction,out int back,out _) || back != cursor.Edge) break;
                    if (next == candidate.Edge) { flip = facing != candidate.Flipped; break; }
                    cursor = adjacent;
                }
                if (flip.HasValue) break;
            }
        }
        return flip == true ? candidate with {Distance = candidate.Distance < length ? length - candidate.Distance : 0,
            Flipped = !candidate.Flipped} : candidate;
    }

    internal void FinishTracksideMove98(bool accept)
    {
        if (_tracksideDrag98 is not { } drag) return;
        _tracksideDrag98 = null;
        _scene.EndTracksidePreview98();
        if (!accept || drag.Move is not { } move) return;
        CommitTracksidePose98(drag.Actor, move, "Move trackside actor");
    }

    private void CommitTracksidePose98(SurveyorEditorActor key, SurveyorTracksideMove98 move, string label)
    {
        if (Source(key.Session).HasDirectStockJunctionIdentity98(key.Id))
        {
            CommitStockJunctionMove98(key,move,label);
            return;
        }
        Change(key.Session ? Domain.Session : Domain.Route,label,() =>
        {
            Source(key.Session).MoveTrackside98(key.Id, move);
            Selection = key;
        });
    }
}
#endif
