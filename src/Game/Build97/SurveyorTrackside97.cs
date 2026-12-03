#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    /// <summary>build97: offsets inside one MOTrackside2 record (record bytes start at 0: 20-byte header, then payload).
    /// MapObject4 base (version, colour, script byte [+ ACS$ config]), Actor1 common (30 bytes), NUL-terminated name,
    /// then MOTrackside2: version 2, primary-window flag [+ inner/outer floats], TrackCoordinate0 (0, handle, distance,
    /// forward), then the class's own remaining bytes (kept as they are).</summary>
    internal readonly record struct SurveyorTracksideLayout97(int ActorCommon,int NameLength,int Suffix,int Window,int Coordinate);

    /// <summary>build97: one placeable trackside type of this route, cloned from an original record.</summary>
    internal sealed record SurveyorTracksideTemplate97(SurveyorNativeKuid Key,uint Tag,string Name,bool Mark,byte[] Record,SurveyorTracksideLayout97 Layout)
    {
        internal float? InstalledOffset98 { get; init; }
        internal bool FollowGradient98 { get; init; }
        internal bool AutoName98 { get; init; }
        internal TrainzLab.Assets.TracksideWorldName98? PassiveName98 { get; init; }
        internal int[]? InstalledMeshes98 { get; init; }
        internal IReadOnlySet<int>? InstalledNightMeshes98 { get; init; }
        internal TrainzLab.Assets.ClassicSourceGroundTextures98.RawTrackside.BoundJunctionAttachment?
            SurveyorJunctionAttachment98 { get; init; }
        internal SurveyorTracksideTemplate97? HistoricalMarker98 { get; init; }
    }

    internal static class SurveyorTrackside97
    {
        internal const uint Signal=0x73674f62,Trackside2=0x74734f32;
        internal static bool IsTrackside(uint tag)=>tag is Signal or Trackside2;
        internal static bool IsTrackside(byte[] bytes,SurveyorNativeRecord row)
            => IsTrackside(row.Tag) || SurveyorManualJunctionWire98.IsRecord(bytes,row);
        internal static string Wire(SurveyorNativeKuid k)=>$"{unchecked((int)k.PackedUser)}:{k.Content}";
        /// <summary>Track marks, triggers and direction markers: the Track group's "track marks" list.</summary>
        internal static bool IsMark(SurveyorNativeKuid key) => MarkOrder98(key) < 4;
        internal static bool HasMarkerRange98(SurveyorNativeKuid key) => MarkOrder98(key) < 2;
        internal static int MarkOrder98(SurveyorNativeKuid key) => Wire(key) switch
        {
            "-1:6131" => 0,
            "-1:6132" => 1,
            "-3:10124" => 2,
            "-3:10190" => 3,
            _ => int.MaxValue
        };
        internal static bool IsNull(SurveyorNativeKuid k)=>k.Content==uint.MaxValue;
        internal static bool TryLayout(byte[] bytes,SurveyorNativeRecord row,out SurveyorTracksideLayout97 layout)
        {
            layout=default;if(!IsTrackside(bytes,row))return false;
            try
            {
                var common=SurveyorObsLayerAuthority25.Read(bytes,row);int actor=common.LayerOffset-29;
                uint n=NativeBytes.U32(bytes,actor+30);if(n==0||n>1024*1024)return false;
                int suffix=checked(actor+34+(int)n),end=checked(row.PayloadOffset+row.PayloadLength);
                if(suffix>end-5||NativeBytes.U32(bytes,suffix)!=2||bytes[suffix+4]>1)return false;
                int p=suffix+5,window=-1;if(bytes[suffix+4]!=0){if(p>end-8)return false;window=p;p+=8;}
                if(p>end-16||NativeBytes.U32(bytes,p)!=0||NativeBytes.U32(bytes,p+12)>1)return false;
                layout=new(actor,(int)n,suffix,window,p);return true;
            }
            catch(Exception e)when(e is InvalidDataException or NotSupportedException or ArgumentException){return false;}
        }
        internal static bool TryPose(byte[] bytes,SurveyorNativeRecord row,out SurveyorNativeCoordinate position,out uint yaw,out uint r1,out uint r2,out byte layer)
        {
            position=default;yaw=r1=r2=0;layer=0;if(!TryLayout(bytes,row,out var l))return false;int a=l.ActorCommon;
            if(bytes[a]!=1)return false;
            position=SurveyorNativeCoordinate.Read(bytes,a+1);yaw=NativeBytes.U32(bytes,a+17);r1=NativeBytes.U32(bytes,a+21);r2=NativeBytes.U32(bytes,a+25);layer=bytes[a+29];return true;
        }
        internal static (int Handle,float Distance,bool Forward) Coordinate(byte[] bytes,SurveyorTracksideLayout97 l)
            =>(unchecked((int)NativeBytes.U32(bytes,l.Coordinate+4)),NativeBytes.F32(bytes,l.Coordinate+8),NativeBytes.U32(bytes,l.Coordinate+12)!=0);
        internal static float? Range(byte[] bytes,SurveyorTracksideLayout97 l)=>l.Window<0?null:NativeBytes.F32(bytes,l.Window+4);
        internal static string Name(byte[] bytes,SurveyorTracksideLayout97 l)=>Encoding.UTF8.GetString(bytes,l.ActorCommon+34,Math.Max(0,l.NameLength-1));
        /// <summary>The full record of a new instance of <paramref name="template"/> (header + payload).</summary>
        internal static byte[] Build(SurveyorTracksideTemplate97 template,uint id,SurveyorNativeCoordinate position,uint yaw,byte layer,string name,int handle,float distance,bool forward,float? range)
        {
            if(name.Contains('\0'))throw new ArgumentException("Names cannot contain NUL.");
            var t=template.Record;var l=template.Layout;byte[] text=Encoding.UTF8.GetBytes(name+"\0");
            int nameField=l.ActorCommon+30,oldEnd=l.ActorCommon+34+l.NameLength,delta=text.Length-l.NameLength;
            var record=new byte[t.Length+delta];
            Array.Copy(t,0,record,0,nameField);NativeBytes.U32(record,nameField,(uint)text.Length);Array.Copy(text,0,record,nameField+4,text.Length);
            Array.Copy(t,oldEnd,record,oldEnd+delta,t.Length-oldEnd);
            NativeBytes.U32(record,0,id);NativeBytes.U32(record,16,(uint)(record.Length-20));
            int a=l.ActorCommon;record[a]=1;position.Bytes().CopyTo(record,a+1);NativeBytes.U32(record,a+17,yaw);NativeBytes.U32(record,a+21,0);NativeBytes.U32(record,a+25,0);record[a+29]=layer;
            int c=l.Coordinate+delta;NativeBytes.U32(record,c,0);NativeBytes.U32(record,c+4,unchecked((uint)handle));NativeBytes.F32(record,c+8,distance);NativeBytes.U32(record,c+12,forward?1u:0u);
            if(l.Window>=0&&range is{}r){if(!float.IsFinite(r)||r<0)throw new ArgumentException("Invalid range.");NativeBytes.F32(record,l.Window+delta+4,r);}
            return record;
        }
        /// <summary>True when <paramref name="record"/> is exactly a <paramref name="template"/> instance (only pose,
        /// layer, name, track coordinate and range may differ).</summary>
        internal static bool IsInstance(SurveyorTracksideTemplate97 template,byte[] record)
        {
            var doc=Wrap(record);var row=doc.Records[0];var bytes=doc.Encode();
            if(row.Tag!=template.Tag||row.Asset!=template.Key||!TryLayout(bytes,row,out var l))return false;
            var c=Coordinate(bytes,l);if(!TryPose(bytes,row,out var p,out uint yaw,out _,out _,out byte layer))return false;
            var expected=Build(template,row.Id,p,yaw,layer,Name(bytes,l),c.Handle,c.Distance,c.Forward,Range(bytes,l));
            if (l.Window >= 0 && template.Layout.Window >= 0)
            {
                float inner = NativeBytes.F32(bytes,l.Window);
                if (!float.IsFinite(inner)) return false;
                NativeBytes.F32(expected,template.Layout.Window + l.NameLength - template.Layout.NameLength,inner);
            }
            if (expected.AsSpan().SequenceEqual(record)) return true;
            if (TrackPriorityMarkerState98.IsPriorityMarker(template.Key) && TrackPriorityMarkerState98.Read(record) is not null)
            {
                byte[] unedited = TrackPriorityMarkerState98.Remove(record, template.Record[28] != 0);
                if (expected.AsSpan().SequenceEqual(unedited)) return true;
            }
            return template.HistoricalMarker98 is { } historical && IsInstance(historical, record);
        }
        /// <summary>Copies the original primary-window words into the edited record (a range edit is the only change).</summary>
        internal static void RestoreWindow(byte[] original,SurveyorNativeRecord before,byte[] edited,SurveyorNativeRecord after)
        {
            if(!TryLayout(original,before,out var a)||!TryLayout(edited,after,out var b)||a.Window<0||b.Window<0)return;
            Array.Copy(original,a.Window,edited,b.Window,8);
        }
        internal static SurveyorNativeRecords Wrap(byte[] record)
        {
            // A one-record container (prefix 9, version 5, member 0, terminator, empty tail) for decoding a lone record.
            var bytes=new byte[4+8+record.Length+4+4+24];int p=0;
            void U(uint v){NativeBytes.U32(bytes,p,v);p+=4;}
            U(9);U(5);U(0);Array.Copy(record,0,bytes,p,record.Length);p+=record.Length;U(uint.MaxValue);U(24);
            U(0xfeedceeb);U(5);U(0);U(uint.MaxValue);U(0);U(0);
            return new SurveyorNativeRecords(bytes,0,9);
        }
        internal static byte[] ReplaceName98(byte[] container, SurveyorNativeRecord row,
            SurveyorTracksideLayout97 layout, ReadOnlySpan<byte> name)
            => SurveyorNativeRecords.ReplaceActor1Name98(container, row, layout.ActorCommon + 30, name);
        internal static bool PreservesAuthoredRecord98(byte[] original, SurveyorNativeRecord before,
            byte[] edited, SurveyorNativeRecord after)
        {
            if (before.Id != after.Id || before.Tag != after.Tag || before.Asset != after.Asset ||
                !TryLayout(original,before,out var source) || !TryLayout(edited,after,out var current))
                return false;
            byte sourceLayer = original[source.ActorCommon+29], targetLayer = edited[current.ActorCommon+29];
            if ((sourceLayer < 64) != (targetLayer < 64)) return false;
            if (source.Window >= 0 && current.Window >= 0 &&
                !original.AsSpan(source.Window,8).SequenceEqual(edited.AsSpan(current.Window,8)))
            {
                float inner = NativeBytes.F32(edited,current.Window);
                float outer = NativeBytes.F32(edited,current.Window+4);
                if (!float.IsFinite(inner) || !float.IsFinite(outer) || outer < 0 || outer > 500 || inner > outer)
                    return false;
            }

            var a = Wrap(RecordBytes(original,before));
            var b = Wrap(RecordBytes(edited,after));
            var rowA = a.Records[0];
            var rowB = b.Records[0];
            byte[] bytesA = a.Encode(), bytesB = b.Encode();
            var layoutA = Relative(source,before);
            var layoutB = Relative(current,after);
            int commonA = rowA.Offset + layoutA.ActorCommon, commonB = rowB.Offset + layoutB.ActorCommon;
            SurveyorS1Source.RestoreSplineAttachment98(bytesA,rowA,bytesB,rowB);
            RestoreWindow(bytesA,rowA,bytesB,rowB);
            bytesB[commonB+29] = sourceLayer;
            var oldName = bytesA.AsSpan(commonA+34,layoutA.NameLength);
            var newName = bytesB.AsSpan(commonB+34,layoutB.NameLength);
            if (!oldName.SequenceEqual(newName))
            {
                if (newName[^1] != 0 || newName[..^1].Contains((byte)0) ||
                    !TryLayout(bytesB,rowB,out var layout)) return false;
                bytesB = ReplaceName98(bytesB,rowB,layout,oldName);
            }
            return bytesA.AsSpan().SequenceEqual(bytesB);
        }
        internal static byte[] RecordBytes(byte[] container,SurveyorNativeRecord row)=>container.AsSpan(row.Offset,20+row.PayloadLength).ToArray();
        /// <summary>Layout offsets relative to the record start (for a template's own record bytes).</summary>
        internal static SurveyorTracksideLayout97 Relative(SurveyorTracksideLayout97 l,SurveyorNativeRecord row)
            =>new(l.ActorCommon-row.Offset,l.NameLength,l.Suffix-row.Offset,l.Window<0?-1:l.Window-row.Offset,l.Coordinate-row.Offset);
    }

    public sealed partial class SurveyorS1Catalog
    {
        private readonly Dictionary<SurveyorNativeKuid,SurveyorTracksideTemplate97> _templates97=new();
        internal IReadOnlyDictionary<SurveyorNativeKuid,SurveyorTracksideTemplate97> TracksideTemplates97=>_templates97;
        /// <summary>build97: record IDs of the packaged original session OBS.</summary>
        internal HashSet<uint>? SceneSessionIds97 {get;private set;}
        internal void SetTrackside97(IEnumerable<SurveyorTracksideTemplate97> templates,HashSet<uint> sessionIds)
        {foreach(var t in templates)_templates97.TryAdd(t.Key,t);SceneSessionIds97=sessionIds;}
    }

    public sealed partial class SurveyorS1Source
    {
        private HashSet<uint>? PackagedIds97=>_catalog.ClaimedRouteActors97 is null?null:_routeBank97?_catalog.SceneRouteIds97:_catalog.SceneSessionIds97;
        /// <summary>build97: a trackside record the player placed (not part of the packaged route/session).</summary>
        internal bool UserTrackside97(uint id)=>PackagedIds97 is{}ids&&!ids.Contains(id);
        internal bool TryTrackside97(uint id,out SurveyorNativeRecord row,out SurveyorTracksideLayout97 layout)
        {
            var doc=Parse(_bytes);row=doc.Records.FirstOrDefault(r=>r.Id==id)!;layout=default;
            return row is not null&&SurveyorTrackside97.TryLayout(_bytes,row,out layout);
        }
        internal SurveyorNativeActor TracksideActor97(uint id)
        {
            if(!TryTrackside97(id,out var row,out _))throw new NotSupportedException("Not a trackside object.");
            return TracksideActor97(row);
        }
        private SurveyorNativeActor TracksideActor97(SurveyorNativeRecord row)
        {
            if(!SurveyorTrackside97.TryPose(_bytes,row,out var p,out uint yaw,out uint r1,out uint r2,out byte layer))
                throw new NotSupportedException("Not a trackside object.");
            return new(row.Id,row.Tag,row.Asset,p,yaw,r1,r2,layer,NativeBytes.Slice(_bytes,row.PayloadOffset,row.PayloadLength));
        }
        internal uint CreateTrackside97(SurveyorTracksideTemplate97 template,SurveyorNativeCoordinate position,uint yaw,byte layer,int handle,float distance,bool forward,float? range)
            => CreateTracksideNamed98(template, position, yaw, layer, handle, distance, forward, range, null);

        internal uint CreateTracksideNamed98(SurveyorTracksideTemplate97 template, SurveyorNativeCoordinate position,
            uint yaw, byte layer, int handle, float distance, bool forward, float? range, string? authoredName)
        {
            Ready();Position(position);Layer(layer);
            uint id=_ids.Allocate(layer);
            try
            {
                // ANG1 0x4bce00 formats the defaults with the allocated actor ID.
                string name = authoredName ?? (SurveyorTrackside97.Wire(template.Key) switch
                {
                    "-1:6131" => FormattableString.Invariant($"Trackmark {id}"),
                    "-1:6132" => FormattableString.Invariant($"Trigger {id}"),
                    _ => ""
                });
                byte[] frame = template.Tag == SurveyorManualJunctionWire98.Tag
                    ? SurveyorManualJunctionWire98.Create(template.Key,id,position,layer,checked((uint)handle),distance,forward)
                    : SurveyorTrackside97.Build(template,id,position,yaw,layer,name,handle,distance,forward,range);
                Apply(WithMembership(_bytes,id,frame),new[]{id},"Create trackside");
                _createdIds.Add(id);
                return id;
            }
            catch{_ids.Remove(id);throw;}
        }
        internal NativeTrackCoordinate TracksideCoordinate98(uint id)
        {
            Ready();
            if (!TryTrackside97(id,out _,out var layout)) throw new InvalidOperationException("No attached actor.");
            var coordinate = SurveyorTrackside97.Coordinate(_bytes,layout);
            return new(coordinate.Handle,coordinate.Distance,coordinate.Forward);
        }

        internal void MoveTrackside98(uint id, Surveyor.EditorIntegration.SurveyorTracksideMove98 move)
        {
            Ready();
            Position(move.Position);
            if (!TryTrackside97(id,out _,out var layout) || move.Coordinate.Edge < 0 ||
                !float.IsFinite(move.Coordinate.Distance) || move.Coordinate.Distance < 0 ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(move.Yaw)))
                throw new InvalidOperationException("The attached actor or coordinate changed during the edit.");
            var bytes = (byte[])_bytes.Clone();
            move.Position.Bytes().CopyTo(bytes,layout.ActorCommon + 1);

            NativeBytes.U32(bytes,layout.Coordinate + 4,(uint)move.Coordinate.Edge);
            NativeBytes.F32(bytes,layout.Coordinate + 8,move.Coordinate.Distance);
            NativeBytes.U32(bytes,layout.Coordinate + 12,move.Coordinate.Flipped ? 1u : 0u);
            Apply(bytes,new[]{id},"Move attached actor");
        }

        internal void DeleteTrackside98(uint id)
        {
            Ready();
            _ = TracksideActor97(id);
            Apply(WithMembership(_bytes,id,null),new[]{id},"Delete trackside actor");
            _ids.Remove(id);
        }

        internal string TracksideName98(uint id) => TryTrackside97(id,out _,out var layout)
            ? SurveyorTrackside97.Name(_bytes,layout) : throw new InvalidOperationException("Invalid trackside actor.");

        internal bool HasTracksideName98(string name, uint? except)
        {
            foreach (var row in Parse(_bytes).Records)
                if (row.Id != except && SurveyorTrackside97.TryLayout(_bytes,row,out var layout) &&
                    string.Equals(SurveyorTrackside97.Name(_bytes,layout),name,StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        internal void SetTracksideProperties98(uint id, byte[] name, byte layer)
        {
            Ready();
            Layer(layer);
            if (!TryTrackside97(id,out var row,out var layout))
                throw new InvalidOperationException("Invalid trackside actor.");
            var next = SurveyorTrackside97.ReplaceName98(_bytes,row,layout,name);
            next[layout.ActorCommon + 29] = layer;
            Apply(next,new[]{id},"Trackside properties");
        }

        internal float? TracksideRange97(uint id) => TracksideWindow98(id)?.Outer;

        internal (float Inner,float Outer)? TracksideWindow98(uint id)
            => TryTrackside97(id,out _,out var layout) && layout.Window >= 0
                ? (NativeBytes.F32(_bytes,layout.Window),NativeBytes.F32(_bytes,layout.Window+4)) : null;

        internal void SetTracksideRadius98(uint id,float inner,float outer)
        {
            Ready();
            if (!float.IsFinite(inner) || !float.IsFinite(outer) || outer < 0 || outer > 500)
                throw new ArgumentException("Invalid range.");
            if (!TryTrackside97(id,out _,out var layout) || layout.Window < 0)
                throw new NotSupportedException("This object has no range.");
            var next = (byte[])_bytes.Clone();
            NativeBytes.F32(next,layout.Window,MathF.Min(inner,outer));
            NativeBytes.F32(next,layout.Window+4,outer);
            Apply(next,new[]{id},"Trigger radius");
        }
        internal IEnumerable<(string Name, Vector3 World, byte Layer, uint Id)> TrackmarkNames98()
        {
            foreach (var row in Parse(_bytes).Records)
            {
                // The archive registers -1:6131 as TrackMark (class bit 0x10000).
                if (row.Asset.PackedUser != uint.MaxValue || row.Asset.Content != 6131 ||
                    !SurveyorTrackside97.IsTrackside(row.Tag) ||
                    !SurveyorTrackside97.TryLayout(_bytes,row,out var layout) ||
                    !SurveyorTrackside97.TryPose(_bytes,row,out var pose,out _,out _,out _,out var layer)) continue;
                string name = SurveyorTrackside97.Name(_bytes,layout);
                if (name.Length == 0) continue;
                yield return (name, new((float)(pose.SectorX*720d+pose.X),pose.Z,-(float)(pose.SectorY*720d+pose.Y)),layer,row.Id);
            }
        }

        internal IEnumerable<(uint Id,SurveyorNativeKuid Asset,Vector3 World,bool Mark,byte Layer,string Name)> TracksidePositions97(bool includeNames=false)
        {
            var doc=Parse(_bytes);
            foreach(var row in doc.Records)
            {
                if(!SurveyorTrackside97.TryPose(_bytes,row,out var p,out _,out _,out _,out var layer))continue;
                string name=includeNames&&SurveyorTrackside97.TryLayout(_bytes,row,out var layout)
                    ?SurveyorTrackside97.Name(_bytes,layout):"";
                yield return (row.Id,row.Asset,new((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y)),SurveyorTrackside97.IsMark(row.Asset),layer,name);
            }
        }
        /// <summary>Save law for trackside records (called from ValidateDelta): added player objects must be exact template
        /// instances; removed ones must be player-placed; surviving originals may only change their range.</summary>
        private static bool PreservesPriorityState98(SurveyorNativeRecord original, SurveyorNativeRecord edited,
            byte[] before, byte[] after)
        {
            if (original.Asset != edited.Asset || !TrackPriorityMarkerState98.IsPriorityMarker(original.Asset) ||
                TrackPriorityMarkerState98.Read(after) is null) return false;
            bool retainEmptyOwner = before[28] != 0;
            var old = SurveyorTrackside97.Wrap(TrackPriorityMarkerState98.Remove(before, retainEmptyOwner));
            var current = SurveyorTrackside97.Wrap(TrackPriorityMarkerState98.Remove(after, retainEmptyOwner));
            return SurveyorTrackside97.PreservesAuthoredRecord98(old.Encode(), old.Records.Single(),
                current.Encode(), current.Records.Single());
        }

        private byte[] TracksideDelta97(byte[] original,byte[] edited,byte[] restored,HashSet<uint> oldIds,HashSet<uint> newIds,bool requireCreatorProvenance)
        {
            var before=Parse(original);var after=Parse(edited);var beforeRows=before.Records.ToDictionary(r=>r.Id);var afterRows=after.Records.ToDictionary(r=>r.Id);
            foreach(uint id in newIds.Except(oldIds))
            {
                var row=afterRows[id];if(!SurveyorTrackside97.IsTrackside(edited,row))continue;
                if(requireCreatorProvenance&&!_createdIds.Contains(id))throw new InvalidDataException("Added trackside object has no real creator provenance.");
                if(!_catalog.TracksideTemplates97.TryGetValue(row.Asset,out var template)||!SurveyorTrackside97.IsInstance(template,SurveyorTrackside97.RecordBytes(edited,row)))
                    throw new InvalidDataException("Added trackside object is not an exact placeable template instance.");
                restored=WithMembership(restored,id,null);
            }
            foreach(uint id in oldIds.Except(newIds))
            {
                var row=beforeRows[id];if(!SurveyorTrackside97.IsTrackside(original,row))continue;
                // ANG1 0x4897f8 and 0x490128 retire the picked actor by its existing ID.
                if(!SurveyorTrackside97.TryLayout(original,row,out _))
                    throw new NotSupportedException("The deleted trackside actor has no decoded original record.");
                restored=WithMembership(restored,id,SurveyorTrackside97.RecordBytes(original,row));
            }
            foreach(uint id in oldIds.Intersect(newIds))
            {
                var a=beforeRows[id];var b=afterRows[id];if(!SurveyorTrackside97.IsTrackside(original,a))continue;
                var ra=SurveyorTrackside97.RecordBytes(original,a);var rb=SurveyorTrackside97.RecordBytes(edited,b);if(ra.AsSpan().SequenceEqual(rb))continue;
                if(UserTrackside97(id)&&_catalog.TracksideTemplates97.TryGetValue(b.Asset,out var template)&&b.Tag==a.Tag&&b.Asset==a.Asset&&SurveyorTrackside97.IsInstance(template,rb))
                {restored=WithMembership(WithMembership(restored,id,null),id,ra);continue;}
                if (!SurveyorTrackside97.PreservesAuthoredRecord98(original,a,edited,b) &&
                    !PreservesPriorityState98(a,b,ra,rb)) continue;
                restored=WithMembership(WithMembership(restored,id,null),id,ra);
            }
            return restored;
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        private long _trackmarkNameRevision98 = -1;
        private (string Name, Vector3 World, byte Layer, SurveyorEditorActor Actor)[] _trackmarkNames98 = [];

        internal IReadOnlyList<(string Name, Vector3 World, byte Layer, SurveyorEditorActor Actor)> CaptureTrackmarkNames98()
        {
            Thread();
            if (HasFault) return [];
            if (_trackmarkNameRevision98 != Revision)
            {
                _trackmarkNames98 = _route.TrackmarkNames98().Select(row=>(row.Name,row.World,row.Layer,new SurveyorEditorActor(false,row.Id)))
                    .Concat(_session.TrackmarkNames98().Select(row=>(row.Name,row.World,row.Layer,new SurveyorEditorActor(true,row.Id)))).ToArray();
                _trackmarkNameRevision98 = Revision;
            }
            return _trackmarkNames98;
        }

        internal bool TrackmarkLayerVisible98(byte layer) => (LayerFlagsCached97f10(layer) & 4) == 0;

        internal IReadOnlyList<SurveyorTracksideTemplate97> TracksideTemplates97(bool marks)
        {
            Ready(false);
            var types = _resources.TracksideTemplates97.Values.Where(t => t.Mark == marks);
            return marks ? types.OrderBy(t => SurveyorTrackside97.MarkOrder98(t.Key)).ToArray() :
                types.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        private (int Handle,float Arc,Vector3 Point,Vector3 Dir)? TrackPoint97(SurveyorWorldRay ray,bool validate=true)
        {
            if (validate) RequireTrainRoute93();
            var route=_trainRoute93!.Route;var handle=PickPublishedTrackStretch98(ray);if(handle is null)return null;
            if(!route.TryLength((int)handle.Value,out float length)||length<=0)return null;
            var r=ray.Normalized();float best=0,bestD=float.MaxValue;int n=Math.Max(16,(int)(length/1));
            float Score(float arc){var p=route.Position(new((int)handle.Value,arc,true));var v=p-r.Origin;float along=Vector3.Dot(v,r.Direction);return (v-r.Direction*along).LengthSquared;}
            for(int i=0;i<=n;i++){float arc=length*i/n,d=Score(arc);if(d<bestD){bestD=d;best=arc;}}
            float step=length/n;for(int k=0;k<12;k++){step*=.5f;foreach(float c in new[]{best-step,best+step}){float a=Math.Clamp(c,0,length),d=Score(a);if(d<bestD){bestD=d;best=a;}}}
            var point=route.Position(new((int)handle.Value,best,true));var t=route.Tangent(new((int)handle.Value,best,true));var dir=new Vector3(t.X,t.Z,-t.Y);
            if(dir.LengthSquared<1e-12f)return null;return ((int)handle.Value,best,point,Vector3.Normalize(dir));
        }
        private static SurveyorNativeCoordinate Native97(Vector3 render)
        {
            double east=render.X,north=-render.Z;short sx=(short)Math.Floor(east/720),sy=(short)Math.Floor(north/720);
            return SurveyorNativeCoordinate.FromLocal(sx,sy,(float)(east-sx*720d),(float)(north-sy*720d),render.Y);
        }
        /// <summary>Side offset of a template's original from its track (signals stand beside the rail).</summary>
        private float Offset97(SurveyorTracksideTemplate97 template)
        {
            if (template.InstalledOffset98 is float installed) return installed;
            try
            {
                var route=_trainRoute93!.Route;var doc=SurveyorTrackside97.Wrap(template.Record);var row=doc.Records[0];var bytes=doc.Encode();
                if(!SurveyorTrackside97.TryLayout(bytes,row,out var l)||!SurveyorTrackside97.TryPose(bytes,row,out var p,out _,out _,out _,out _))return 0;
                var c=SurveyorTrackside97.Coordinate(bytes,l);if(c.Handle<0||!route.TryLength(c.Handle,out _))return 0;
                var coordinate=new NativeTrackCoordinate(c.Handle,c.Distance,c.Forward);var center=route.Position(coordinate);var t=route.Tangent(coordinate);
                var dir=new Vector3(t.X,t.Z,-t.Y);var right=new Vector3(-dir.Z,0,dir.X);if(right.LengthSquared<1e-12f)return 0;right.Normalize();
                var world=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));float offset=Vector3.Dot(world-center,right);
                return float.IsFinite(offset)&&MathF.Abs(offset)<25?offset:0;
            }
            catch(Exception e)when(e is InvalidDataException or NotSupportedException or ArgumentException or KeyNotFoundException or InvalidOperationException){return 0;}
        }
        /// <summary>build97: place a trackside object / track mark on the track under the pointer.</summary>
        internal SurveyorEditorActor PlaceTrackside97(bool session,SurveyorTracksideTemplate97 template,
            SurveyorWorldRay ray,Vector3 _,byte layer)
        {
            Ready();
            Destination(session,layer);
            if (TrackPoint97(ray) is not { } hit || !IsTracksideRail98((uint)hit.Handle))
                throw new InvalidOperationException("Touch a track.");
            if (TracksideRailAboveLayer98((uint)hit.Handle,layer).HasValue)
                throw new InvalidOperationException("The trackside object cannot attach to a higher track layer.");
            // ANG1 Add passes the forward coordinate from 0x41e3c0 and
            // 0x4164d4 directly to 0x1b3440 or 0x1b32b4.
            var coordinate = new NativeTrackCoordinate(hit.Handle,hit.Arc,true);
            var pose = TracksidePose98(_trainRoute93!.Route,coordinate,Offset97(template),0f)
                ?? throw new InvalidOperationException("The selected track has no direction.");
            SurveyorEditorActor created = default;
            var source = Source(session);
            Change(session ? Domain.Session : Domain.Route,"Place trackside",() =>
            {
                uint authoredYaw = NativeBytes.U32(template.Record,template.Layout.ActorCommon + 17);
                string? name = template.AutoName98 ? NextTracksideName98(template.Name) : null;
                created = new(session, source.CreateTracksideNamed98(template, pose.Position, authoredYaw, layer,
                    coordinate.Edge, coordinate.Distance, coordinate.Flipped, null, name));
                Selection = created;
            });
            return created;
        }
        private string NextTracksideName98(string prefix)
        {
            var actors = NativeObsPopulation93.ReadBank93("route/mapfile.obs", _route.Snapshot().Encode()).Concat(
                NativeObsPopulation93.ReadBank93("session/profile.obs", _session.Snapshot().Encode()));
            byte[] pattern = Encoding.UTF8.GetBytes(prefix);
            int next = 1;
            // ANG1 0x4dc2a4 tests the actor-name prefix then scans one signed decimal, starting at one.
            foreach (var actor in actors)
            {
                if (actor.Name.Length == 0) continue;
                var name = Encoding.UTF8.GetBytes(actor.Name);
                if (name.Length <= pattern.Length || !MatchesPrefix(name, pattern)) continue;
                ReadOnlySpan<byte> suffix = name.AsSpan(pattern.Length);
                while (!suffix.IsEmpty && suffix[0] is 32 or >= 9 and <= 13) suffix = suffix[1..];
                if (System.Buffers.Text.Utf8Parser.TryParse(suffix, out int number, out _) && number >= next)
                    next = checked(number + 1);
            }
            return FormattableString.Invariant($"{prefix} {next}");

            static bool MatchesPrefix(ReadOnlySpan<byte> name, ReadOnlySpan<byte> pattern)
            {
                // The native prefix compare at 0x859a60 folds ASCII case and permits a one-byte '?' wildcard.
                for (int index = 0; index < pattern.Length; index++)
                    if (pattern[index] != '?' && AsciiLower(pattern[index]) != AsciiLower(name[index])) return false;
                return true;
            }

            static int AsciiLower(byte value) => value is >= (byte)'A' and <= (byte)'Z' ? value + 32 : value;
        }

        /// <summary>build97: the trackside object (any bank, originals included) nearest the pointer on screen.</summary>
        internal SurveyorEditorActor? PickTrackside97(Camera camera,Vector2 pixel,Vector2 viewport,bool marksOnly,float radius=40,bool exactMode=false)
            => PickTracksideCore98(camera,pixel,viewport,marksOnly,radius,exactMode,false);

        internal SurveyorEditorActor? PickTracksideDelete98(Camera camera,Vector2 pixel,Vector2 viewport,bool marksOnly,float radius)
            => PickTracksideCore98(camera,pixel,viewport,marksOnly,radius,true,!marksOnly);

        internal SurveyorEditorActor? PickTracksideMove98(Camera camera,Vector2 pixel,Vector2 viewport,bool marksOnly,float radius)
            => PickTracksideCore98(camera,pixel,viewport,marksOnly,radius,true,!marksOnly,forMove:true);

        private SurveyorEditorActor? PickTracksideCore98(Camera camera,Vector2 pixel,Vector2 viewport,
            bool marksOnly,float radius,bool exactMode,bool junctions,bool forMove=false)
        {
            Ready(false);var matrix=camera.ViewMatrix*camera.ProjectionMatrix(viewport.X/viewport.Y);SurveyorEditorActor? best=null;float bestD=radius*radius;
            void Consider(bool session,uint id,Vector3 position)
            {
                var clip=Vector4.TransformRow(new Vector4(position + Vector3.UnitY,1),matrix);
                if(clip.W<=0)return;
                var ndc=clip.Xyz/clip.W;
                if(ndc.Z< -1||ndc.Z>1)return;
                var screen=new Vector2((ndc.X+1)*.5f*viewport.X,(1-ndc.Y)*.5f*viewport.Y);
                float distance=(screen-pixel).LengthSquared;
                if(distance<bestD){bestD=distance;best=new(session,id);}
            }
            foreach(var (session,source) in new[]{(false,_route),(true,_session)})
            foreach(var t in source.TracksidePositions97())
            {
                if (exactMode)
                {
                    if (t.Mark != marksOnly || (LayerFlagsCached97f10(t.Layer) & 4) != 0) continue;
                }
                else if (marksOnly && ((LayerFlagsCached97f10(t.Layer) & 4) != 0 || !t.Mark ||
                    source.TracksideRange97(t.Id) is null)) continue;
                Consider(session,t.Id,t.World);
            }
            if (junctions)
            {
                foreach (var (key, junction) in _junctionActors27)
                    if (!forMove && (key.Session ? AllowsSessionEditing : AllowsRouteEditing) &&
                        (LayerFlagsCached97f10(junction.Layer) & 6) == 0)
                        Consider(key.Session,key.Id,junction.Model.Row3.Xyz);
                foreach (var (key, position) in DirectStockJunctionPicks98())
                    Consider(key.Session,key.Id,position);
            }
            return best;
        }
        internal float? TracksideRange97(SurveyorEditorActor actor){Ready(false);return (actor.Session?_session:_route).TracksideRange97(actor.Id);}
        internal void SetTracksideRange97(SurveyorEditorActor actor,float range)
            => SetTracksideRadius98(actor,0,range);

        internal void SetTracksideRadius98(SurveyorEditorActor actor,float inner,float outer)
        {
            RequireTracksideRadiusEdit98(actor);
            var source = Source(actor.Session);
            var prior = source.TracksideWindow98(actor.Id);
            if (prior == (MathF.Min(inner,outer),outer)) return;
            Change(actor.Session?Domain.Session:Domain.Route,"Trigger radius",()=>source.SetTracksideRadius98(actor.Id,inner,outer));
        }
        internal SurveyorNativeActor ReadTrackside98(SurveyorEditorActor actor)
        {
            Ready(false);
            return Source(actor.Session).TracksideActor97(actor.Id);
        }

        internal void DeleteTrackside98(SurveyorEditorActor actor)
        {
            Ready();
            var junction = new SurveyorActorKey(actor.Session,actor.Id);
            if (TryDeleteDirectStockJunction98(actor)) return;
            if (_junctionActors27.ContainsKey(junction))
            {
                DeleteJunction28(junction);
                return;
            }
            Bank(actor.Session);
            var source = Source(actor.Session);
            var target = source.TracksideActor97(actor.Id);
            if ((LayerFlagsCached97f10(target.Layer) & 6) != 0)
                throw new InvalidOperationException("Original actor layer is hidden or locked.");
            Change(actor.Session ? Domain.Session : Domain.Route,"Delete trackside actor",()=>
            {
                source.DeleteTrackside98(actor.Id);
                if (Selection == actor) Selection = null;
            });
        }

        internal bool IsUserTrackside97(SurveyorEditorActor actor)=>(actor.Session?_session:_route).UserTrackside97(actor.Id);
    }
}
#endif
