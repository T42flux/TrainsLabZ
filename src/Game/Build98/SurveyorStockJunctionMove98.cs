using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed record SurveyorStockJunctionMove98(bool Session, uint Id, string OriginalRecordSha256,
        string MovedRecordSha256);

    internal static class SurveyorStockJunctionMoveWire98
    {
        internal static int ActorStart(SurveyorJunctionWire25 wire) => wire.MapObjectPrefix[8] == 0
            ? 9 : checked(25 + (int)NativeBytes.U32(wire.MapObjectPrefix,21));

        internal static SurveyorJunctionWire25 Move(SurveyorJunctionWire25 wire, SurveyorNativeCoordinate position,
            NativeTrackCoordinate coordinate, (uint Inner,uint Outer)? window)
        {
            var prefix = (byte[])wire.MapObjectPrefix.Clone();
            position.Bytes().CopyTo(prefix,ActorStart(wire) + 1);
            return wire with { MapObjectPrefix=prefix, Handle=checked((uint)coordinate.Edge),
                DistanceBits=BitConverter.SingleToUInt32Bits(coordinate.Distance), Forward=coordinate.Flipped,
                HasPrimaryWindow=window.HasValue, InnerRangeBits=window?.Inner ?? 0, OuterRangeBits=window?.Outer ?? 0 };
        }

        internal static void RequireDelta(SurveyorJunctionWire25 original,SurveyorJunctionWire25 moved,bool session)
        {
            var prefix = moved.MapObjectPrefix;
            var oldPrefix = original.MapObjectPrefix;
            int actor = ActorStart(original);
            if (original.Id != moved.Id || original.Content != moved.Content || original.PackedUser != moved.PackedUser ||
                original.Policy != moved.Policy || original.SecondaryPolicy != moved.SecondaryPolicy ||
                ActorStart(moved) != actor || prefix.Length != oldPrefix.Length ||
                !oldPrefix.AsSpan(0,actor+1).SequenceEqual(prefix.AsSpan(0,actor+1)) ||
                !oldPrefix.AsSpan(actor+17,12).SequenceEqual(prefix.AsSpan(actor+17,12)) ||
                !oldPrefix.AsSpan(actor+30).SequenceEqual(prefix.AsSpan(actor+30)) ||
                !BelongsToBank(prefix[actor+29],session) || !BelongsToBank(oldPrefix[actor+29],session) ||
                moved.Handle > int.MaxValue || BitConverter.UInt32BitsToSingle(moved.DistanceBits) < 0)
                throw new InvalidDataException("The stock junction movement changes fields owned by its source actor.");
            var position = SurveyorNativeCoordinate.Read(prefix,actor+1);
            if (position.X is < 0 or >= 720 || position.Y is < 0 or >= 720)
                throw new InvalidDataException("The moved stock junction position lies outside its source sector.");
        }

        private static bool BelongsToBank(byte layer,bool session) => session ? layer is >= 128 and < 192 : layer < 64;
    }
}

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    using TrainzLab.Engine.Surveyor.EditorIntegration;

    public sealed partial class SurveyorS1Source
    {
        private readonly Dictionary<uint,HashSet<string>> _directStockMotionFrames98 = new();

        internal static bool TryReadStockJunctionMotion98(byte[] obs,SurveyorNativeRecord row,
            out SurveyorNativeActor actor,out NativeTrackCoordinate coordinate)
        {
            actor = default!;
            coordinate = default;
            if (row.Tag != StockJunctionTag98) return false;
            var frame = SurveyorTrackside97.RecordBytes(obs,row);
            var wire = SurveyorJunctionWire25.Read(frame);
            if (wire.Handle > int.MaxValue) return false;
            int a = SurveyorStockJunctionMoveWire98.ActorStart(wire);
            var prefix = wire.MapObjectPrefix;
            coordinate = new((int)wire.Handle,BitConverter.UInt32BitsToSingle(wire.DistanceBits),wire.Forward);
            actor = new(row.Id,row.Tag,row.Asset,SurveyorNativeCoordinate.Read(prefix,a+1),NativeBytes.U32(prefix,a+17),
                NativeBytes.U32(prefix,a+21),NativeBytes.U32(prefix,a+25),prefix[a+29],frame[20..]);
            return true;
        }

        internal bool TryDirectStockJunctionMotion98(uint id,out SurveyorNativeActor actor,out NativeTrackCoordinate coordinate)
        {
            actor = default!;
            coordinate = default;
            return HasDirectStockJunctionIdentity98(id) &&
                TryReadStockJunctionMotion98(_bytes,ObsRow98(id),out actor,out coordinate);
        }

        internal SurveyorJunctionWire25 OriginalStockJunctionMotion98(uint id)
        {
            if (!HasDirectStockJunctionIdentity98(id)) throw new InvalidOperationException("The selected lever has no installed OBS owner.");
            return SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(
                _directStockJunctionOriginal98!.Value.Bytes,_directStockJunctionOriginalRows98![id]));
        }

        internal void MoveDirectStockJunctions98(IReadOnlyList<SurveyorStockJunctionMotion98> moves)
        {
            Ready();
            var frames = new List<(SurveyorNativeRecord Row,SurveyorJunctionWire25 Wire)>();
            foreach (var item in moves)
            {
                uint id = item.Actor.Id;
                Position(item.Move.Position);
                var original = OriginalStockJunctionMotion98(id);
                var row = ObsRow98(id);
                var current = SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(_bytes,row));
                var moved = SurveyorStockJunctionMoveWire98.Move(current,item.Move.Position,item.Move.Coordinate,item.Window);
                SurveyorStockJunctionMoveWire98.RequireDelta(original,moved,_directStockJunctionOriginal98!.Value.Session);
                frames.Add((row,moved));
            }
            var bytes = _bytes;
            foreach (var (row,wire) in frames.OrderByDescending(frame=>frame.Row.Offset))
                bytes = NativeBytes.Replace(bytes,row.Offset,20+row.PayloadLength,wire.Encode());
            Apply(bytes,frames.Select(frame=>frame.Row.Id).ToArray(),"Move original stock junction");
            foreach (var (row,wire) in frames) RememberStockJunctionMotion98(row.Id,wire);
        }

        private static string MotionFrameHash98(SurveyorJunctionWire25 wire)
        {
            byte[] frame = wire.Encode();
            // Layer renames and transfers within this bank use their own source validation.
            frame[20+SurveyorStockJunctionMoveWire98.ActorStart(wire)+29] = 0;
            return NativeBytes.Hash(frame);
        }

        private void RememberStockJunctionMotion98(uint id,SurveyorJunctionWire25 wire)
        {
            if (!_directStockMotionFrames98.TryGetValue(id,out var frames)) _directStockMotionFrames98.Add(id,frames=new());
            frames.Add(MotionFrameHash98(wire));
        }

        internal bool WasDirectStockJunctionMoved98(uint id)
        {
            if (!_directStockMotionFrames98.TryGetValue(id,out var frames) ||
                _currentObsRows98.FirstOrDefault(row=>row.Id==id) is not { } row) return false;
            var current = SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(_bytes,row));
            string hash = MotionFrameHash98(current);
            return frames.Contains(hash) && hash != MotionFrameHash98(OriginalStockJunctionMotion98(id));
        }

        internal IEnumerable<SurveyorStockJunctionMove98> CaptureDirectStockJunctionMoves98()
        {
            if (_directStockJunctionOriginal98 is not { } baseline) yield break;
            foreach (uint id in _directStockMotionFrames98.Keys.Order())
                if (WasDirectStockJunctionMoved98(id))
                    yield return new(baseline.Session,id,StockJunctionRecordHash98(baseline.Bytes,_directStockJunctionOriginalRows98![id]),
                        StockJunctionRecordHash98(_bytes,ObsRow98(id)));
        }

        internal static void ValidateStockJunctionMoves98(IEnumerable<SurveyorStockJunctionMove98> moves,
            bool session,byte[] original,byte[] current)
        {
            var before = StockJunctionOriginalRows98(original);
            var after = StockJunctionOriginalRows98(current);
            var ids = new HashSet<uint>();
            foreach (var move in moves)
            {
                if (move.Session != session || !ids.Add(move.Id) || !before.TryGetValue(move.Id,out var a) ||
                    !after.TryGetValue(move.Id,out var b) || move.OriginalRecordSha256 != StockJunctionRecordHash98(original,a) ||
                    move.MovedRecordSha256 != StockJunctionRecordHash98(current,b))
                    throw new InvalidDataException("Stock junction movement does not match its installed and saved frames.");
                SurveyorStockJunctionMoveWire98.RequireDelta(
                    SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(original,a)),
                    SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(current,b)),session);
            }
        }

        internal void AdmitStockJunctionMoves98(IEnumerable<SurveyorStockJunctionMove98> moves,bool session,byte[] original)
        {
            var captured = moves.ToArray();
            if (captured.Length == 0) return;
            BindDirectStockJunctionBaseline98(session,original);
            ValidateStockJunctionMoves98(captured,session,original,_bytes);
            foreach (var move in captured)
                RememberStockJunctionMotion98(move.Id,SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(_bytes,ObsRow98(move.Id))));
        }

        private byte[] NormalizeStockJunctionMoves98(byte[] original,byte[] edited,byte[] restored,
            IReadOnlyDictionary<uint,SurveyorNativeRecord> before,IReadOnlyDictionary<uint,SurveyorNativeRecord> after)
        {
            if (_directStockMotionFrames98.Count == 0 || _directStockJunctionOriginal98 is not { } baseline) return restored;
            var replacements = new List<(int Offset,int Length,byte[] Original)>();
            var restoredRows = Parse(restored).Records.ToDictionary(row=>row.Id);
            foreach (uint id in _directStockMotionFrames98.Keys)
            {
                if (!before.TryGetValue(id,out var a) || !after.TryGetValue(id,out var b)) continue;
                var old = SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(original,a));
                var frame = SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(edited,b));
                if (!_directStockMotionFrames98[id].Contains(MotionFrameHash98(frame))) continue;
                SurveyorStockJunctionMoveWire98.RequireDelta(OriginalStockJunctionMotion98(id),frame,baseline.Session);
                var restore = restoredRows[id];
                replacements.Add((restore.Offset,20+restore.PayloadLength,old.Encode()));
            }
            foreach (var row in replacements.OrderByDescending(row=>row.Offset))
                restored = NativeBytes.Replace(restored,row.Offset,row.Length,row.Original);
            return restored;
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    using TrainzLab.Engine.Surveyor.ManagedS1;
    using TrainzLab.Engine.Surveyor.SceneIntegration;

    internal readonly record struct SurveyorStockJunctionMotion98(SurveyorEditorActor Actor,
        SurveyorTracksideMove98 Move,(uint Inner,uint Outer)? Window);

    internal static partial class SurveyorJunctionColdValidation28
    {
        internal static void AdmitDirectStockMoves98(SurveyorS1Source route,SurveyorS1Source session,
            byte[] originalRoute,byte[] originalSession,SurveyorStockJunctionMove98[]? moves)
        {
            if (moves is not { Length:>0 }) return;
            route.AdmitStockJunctionMoves98(moves.Where(move=>!move.Session),false,originalRoute);
            session.AdmitStockJunctionMoves98(moves.Where(move=>move.Session),true,originalSession);
        }
    }

    public sealed partial class SurveyorEditorSession
    {
        private uint? StockJunctionPoint98(NativeTrackCoordinate coordinate)
        {
            var packet = CurrentSource20;
            if (coordinate.Edge < 0 || packet.Source is not { } route ||
                !packet.NativeCurves.TryGetValue((uint)coordinate.Edge,out var curve) ||
                !NativeJunctionDisplay.TryResolveKnot(route,(uint)coordinate.Edge,coordinate.Distance,coordinate.Flipped,
                    curve.TraversalLength,out uint knot) ||
                route.Knots[knot].Handles.Count(handle=>handle!=uint.MaxValue) < 3)
                return null;
            return knot;
        }

        private (uint Inner,uint Outer)? InstalledStockJunctionWindow98(SurveyorEditorActor actor)
        {
            var authored = Source(actor.Session).OriginalStockJunctionMotion98(actor.Id);
            return authored.HasPrimaryWindow ? (authored.InnerRangeBits,authored.OuterRangeBits) : null;
        }

        private bool IsPassiveStockJunctionMove98(SurveyorProtectedJunction28 actor)
            => !actor.HasPrimaryWindow && Source(actor.Session).WasDirectStockJunctionMoved98(actor.Id);

        private void CommitStockJunctionMove98(SurveyorEditorActor actor,SurveyorTracksideMove98 move,string label)
        {
            var key = new SurveyorActorKey(actor.Session,actor.Id);
            var controlled = JunctionToggleTargets98().ToArray();
            uint? target = StockJunctionPoint98(move.Coordinate);
            uint? previous = controlled.Where(row=>row.Key==key).Select(row=>(uint?)row.Knot).SingleOrDefault();
            var active = target.HasValue && !controlled.Any(row=>row.Knot==target&&row.Key!=key)
                ? InstalledStockJunctionWindow98(actor) : null;
            var updates = new List<SurveyorStockJunctionMotion98> { new(actor,move,active) };
            if (previous.HasValue && (previous!=target || !active.HasValue))
            {
                // Releasing a point notifies the first waiting lever on that point.
                foreach (var row in StockJunctionRows98())
                {
                    if (row.Session==actor.Session && row.Id==actor.Id || !IsPassiveStockJunctionMove98(row)) continue;
                    var owner = Source(row.Session);
                    var waiting = new SurveyorEditorActor(row.Session,row.Id);
                    if (!owner.TryDirectStockJunctionMotion98(row.Id,out var passive,out var coordinate) ||
                        StockJunctionPoint98(coordinate)!=previous || InstalledStockJunctionWindow98(waiting) is not { } window)
                        continue;
                    updates.Add(new(waiting,new(passive.Position,passive.YawBits,coordinate),window));
                    break;
                }
            }

            var route = updates.Where(update=>!update.Actor.Session).ToArray();
            var session = updates.Where(update=>update.Actor.Session).ToArray();
            uint replayMask = (route.Length>0?1u:0u)|(session.Length>0?2u:0u);
            Change(Domain.ObsPair98,label,() =>
            {
                if (route.Length>0) _route.MoveDirectStockJunctions98(route);
                if (session.Length>0) _session.MoveDirectStockJunctions98(session);
                Selection=actor;
            },replayMask);
        }
    }
}
#endif
