using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed record SurveyorProfileJunctionEdit98(uint Actor,uint Knot,sbyte Branch);

    public sealed partial class SurveyorAuthoring93
    {
        internal IReadOnlyList<SurveyorProfileJunctionEdit98> ProfileJunctions98
            => _document.ProfileJunctions98 ?? Array.Empty<SurveyorProfileJunctionEdit98>();

        internal void SetProfileJunction98(SurveyorProfileJunctionEdit98 edit,sbyte original)
        {
            Permit(SurveyorScope93.Session);
            var edits=ProfileJunctions98.Where(row=>row.Actor!=edit.Actor);
            if (edit.Branch!=original) edits=edits.Append(edit);
            var rows=edits.OrderBy(row=>row.Actor).ToArray();
            Commit(_document with { ProfileJunctions98=rows.Length==0?null:rows },"Change session junction direction");
        }
    }
}

namespace TrainzLab.Engine
{
    internal static class NativeProfileJunctions98
    {
        private static uint U(ReadOnlySpan<byte> data,int offset)
        {
            if (offset<0 || offset>data.Length-4) throw new InvalidDataException("Truncated native junction point block.");
            return BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
        }

        private static (int Offset,int Length) Section(byte[] dat)
        {
            if (U(dat,0)!=3) throw new NotSupportedException("Unknown native profile version for junction points.");
            int lengthAt=checked(8+(int)U(dat,4));
            int offset=checked(lengthAt+4),length=checked((int)U(dat,lengthAt));
            if (offset>dat.Length-length || length<16 || U(dat,offset)!=(uint)(length-4) ||
                U(dat,offset+4)!=0xfeedceeb || U(dat,offset+8)!=1 || U(dat,offset+length-4)!=uint.MaxValue)
                throw new InvalidDataException("Unsupported native profile junction point block.");
            return (offset,length);
        }

        private static Dictionary<uint,int> Offsets(byte[] dat)
        {
            var (offset,length)=Section(dat);
            var rows=new Dictionary<uint,int>();
            var seen=new HashSet<uint>();
            int end=offset+length-4;
            for (int p=offset+12;p<end;)
            {
                uint id=U(dat,p),size=U(dat,p+4);
                p+=8;
                if (id>=1000000 || !seen.Add(id) || size is not (0 or 5) || p>end-(int)size)
                    throw new InvalidDataException("Invalid native profile junction row.");
                if (size!=0)
                {
                    if (U(dat,p)!=100 || dat[p+4]>2)
                        throw new InvalidDataException("Invalid native profile junction direction.");
                    rows.Add(id,p+4);
                }
                p+=(int)size;
            }
            return rows;
        }

        internal static IReadOnlyDictionary<uint,sbyte> Read(byte[] dat)
            => Offsets(dat).ToDictionary(row=>row.Key,row=>checked((sbyte)dat[row.Value]));

        internal static byte[] Apply(byte[] profile,IReadOnlyList<SurveyorProfileJunctionEdit98>? edits)
        {
            if (edits is null || edits.Count==0) return profile;
            var offsets=Offsets(profile);
            var current=(byte[])profile.Clone();
            var touched=new HashSet<uint>();
            foreach (var edit in edits)
            {
                if (!offsets.TryGetValue(edit.Actor,out int offset) || !touched.Add(edit.Actor) ||
                    edit.Branch is <0 or >2 || profile[offset]==edit.Branch)
                    throw new InvalidDataException("Session junction direction lacks its original mutable point record.");
                current[offset]=(byte)edit.Branch;
            }
            return current;
        }

        internal static byte[] RequireAndStrip(byte[] original,byte[] current,IReadOnlyList<SurveyorProfileJunctionEdit98>? edits)
        {
            if (edits is null || edits.Count==0) return current;
            var expected=Apply(original,edits);
            var (before,length)=Section(original);
            var (offset,currentLength)=Section(current);
            if (length!=currentLength || !current.AsSpan(offset,length).SequenceEqual(expected.AsSpan(before,length)))
                throw new InvalidDataException("Profile DAT differs from its exact session junction edit.");
            var restored=(byte[])current.Clone();
            original.AsSpan(before,length).CopyTo(restored.AsSpan(offset,length));
            return restored;
        }

        internal static void RequireStockOwners(byte[] originalObs,byte[] currentObs,IReadOnlyList<SurveyorProfileJunctionEdit98>? edits)
        {
            if (edits is null || edits.Count==0) return;
            var bank=new NativeJunctionBank93(originalObs,currentObs,false);
            var actors=bank.Actors.Where(actor=>actor.Original).ToDictionary(actor=>actor.Id);
            if (edits.Any(edit=>!actors.ContainsKey(edit.Actor)) || edits.Select(edit=>edit.Knot).Distinct().Count()!=edits.Count)
                throw new InvalidDataException("A session junction edit lacks its distinct stock route lever.");
        }

        internal static Dictionary<uint,sbyte> Bind(IReadOnlyList<SurveyorProfileJunctionEdit98> edits,
            NativeJunctionBank93 stock,SurveyorSourcePacket20 geometry)
        {
            var result=new Dictionary<uint,sbyte>();
            if (edits.Count==0) return result;
            var route=geometry.Source??throw new InvalidDataException("Session junction directions need the actual native route geometry.");
            var actors=stock.Actors.Where(actor=>actor.Original).ToDictionary(actor=>actor.Id);
            foreach (var edit in edits)
            {
                if (!actors.TryGetValue(edit.Actor,out var actor) ||
                    !geometry.NativeCurves.TryGetValue(actor.Handle,out var curve) ||
                    !NativeJunctionDisplay.TryResolveKnot(route,actor.Handle,BitConverter.UInt32BitsToSingle(actor.DistanceBits),
                        actor.Forward,curve.TraversalLength,out uint knot) ||
                    knot!=edit.Knot || !NativeJunctionDisplay.TryCode(route,knot,actor.Handle,actor.Forward,edit.Branch,out _) ||
                    !result.TryAdd(knot,edit.Branch))
                    throw new InvalidDataException("Session branch is outside its current stock junction and native topology.");
            }
            return result;
        }
    }
}

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        private IReadOnlyDictionary<uint,sbyte>? _originalProfileBranches98;
        private SurveyorProfileJunctionEdit98[]? _openedProfileJunctions98;

        private IReadOnlyDictionary<uint,sbyte> OriginalProfileBranches98()
        {
            if (_originalProfileBranches98 is not null) return _originalProfileBranches98;
            if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave)
                return _originalProfileBranches98 = firstSave.Points.ToDictionary(pair => pair.Key, pair => pair.Value.Branch);
            try { return _originalProfileBranches98=NativeProfileJunctions98.Read(_originalTrainProfile93); }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException or OverflowException)
            { return _originalProfileBranches98=new Dictionary<uint,sbyte>(); }
        }

        internal bool MayToggleJunction98(SurveyorActorKey key,byte layer)
        {
            if ((LayerFlagsCached97f10(layer)&6)!=0) return false;
            if (HighlandJunctionTarget98(key) is { } target)
                return layer == target.Layer && (AllowsRouteEditing || AllowsSessionEditing) &&
                    _highlandJunctions98!.CanEdit(key.Id, HighlandJunctionScope98());
            if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave)
                return !key.Session && !AllowsRouteEditing && AllowsSessionEditing &&
                    firstSave.Points.ContainsKey(key.Id) && _route.HasDirectStockJunctionIdentity98(key.Id);
            if (key.Session ? AllowsSessionEditing : AllowsRouteEditing) return true;
            return !key.Session && AllowsSessionEditing && OriginalProfileBranches98().ContainsKey(key.Id) &&
                _route.HasDirectStockJunctionIdentity98(key.Id);
        }

        private sbyte ReadStockJunctionBranch98(SurveyorActorKey key,uint knot)
        {
            if (HighlandJunctionTarget98(key) is { } highland && highland.Knot == knot)
                return _highlandJunctions98!.Read(key.Id, HighlandJunctionScope98());
            if (key.Session || AllowsRouteEditing || !AllowsSessionEditing ||
                !OriginalProfileBranches98().TryGetValue(key.Id,out sbyte original))
                return _routeTrack18.ReadJunctionBranch27(knot);
            foreach (var row in Authoring93.ProfileJunctions98)
                if (row.Actor==key.Id && row.Knot==knot) return row.Branch;
            return original;
        }

        private bool CycleProfileJunction98(SurveyorActorKey key,uint knot,byte layer)
        {
            if (!MayToggleJunction98(key,layer) || !OriginalProfileBranches98().TryGetValue(key.Id,out sbyte original))
                throw new InvalidOperationException("This route lever has no editable session point or is hidden or locked.");
            var raw=CurrentSource20.Source??throw new InvalidDataException("Missing current native point topology.");
            var point=raw.Knots[knot];
            sbyte current=ReadStockJunctionBranch98(key,knot);
            sbyte next=NativeJunctionBranch.Cycle(point.Handles,point.Groups,current);
            if (next==current) return false;
            if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave && next != original)
                firstSave.Vertices.Validate([new(key.Id, knot, next)]);
            Authoring93.SetProfileJunction98(new(key.Id,knot,next),original);
            Publish();
            return true;
        }

        private byte[] StripOpenedProfileJunctions98(byte[] profile)
            => _actualScene18.Assets.NorthbayFirstSave98 is not null ? profile :
                NativeProfileJunctions98.RequireAndStrip(_originalTrainProfile93,profile,_openedProfileJunctions98);

        private byte[] WriteProfileJunctions98(byte[] profile)
            => NorthbayFirstSaveEditor98.ExactDat(profile) ? profile :
                NativeProfileJunctions98.Apply(profile,Authoring93.ProfileJunctions98);

        private void ValidateProfileJunctionOwners98(byte[] currentRouteObs)
        {
            var edits=Authoring93.ProfileJunctions98;
            if (edits.Count==0) return;
            var stock=new NativeJunctionBank93(_baseline.OriginalFile("route/mapfile.obs"),currentRouteObs,false);
            _=NativeProfileJunctions98.Bind(edits,stock,CurrentSource20);
        }

        private long ProfileNativeRevision98()
            => _profileTrains20.Revision+Authoring93.Revision;
    }
}
#endif
