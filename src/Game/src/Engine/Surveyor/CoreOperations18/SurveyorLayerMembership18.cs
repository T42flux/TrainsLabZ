#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.LayerIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

/// <summary>Original LYR v1/v2 ordered membership. Slots are explicit persisted
/// bank identities, NOT invented native heap IDs. New slots are caller-selected
/// vacant slots; no actor-ID allocation or unknown layer flags are inferred.</summary>
public sealed class SurveyorLayerMembership18
{
    private byte[] _route,_session;
    public SurveyorLayerMembership18(byte[] route,byte[] session)
    {_route=(byte[])route.Clone();_session=(byte[])session.Clone();Validate();}
    private void Validate(){_=new SurveyorNativeLayers(_route,1);_=new SurveyorNativeLayers(_session,2);}
    public byte[] Encode(int bank)=>bank switch{1=>(byte[])_route.Clone(),2=>(byte[])_session.Clone(),_=>throw new ArgumentOutOfRangeException(nameof(bank))};
    private static int Bank(byte slot)=>slot<64?1:slot is >=128 and <192?2:throw new ArgumentException("Slot is outside original layer banks.");
    private SurveyorNativeLayers Codec(int bank)=>new(Encode(bank),bank);
    public IReadOnlyList<SurveyorLayerRow> Rows(int bank)=>Codec(bank).Layers.Select(r=>new SurveyorLayerRow(r.Slot,r.Flags,(byte[])r.NameBytes.Clone())).ToArray();
    public SurveyorLayerRow Row(byte slot)=>Rows(Bank(slot)).SingleOrDefault(r=>r.Slot==slot)??throw new InvalidDataException("Missing original layer slot "+slot);
    public string Fingerprint=>NativeBytes.Hash(_route)+":"+NativeBytes.Hash(_session);
    public byte EffectiveFlags(byte slot)
    {
        var row=Row(slot);if(slot>=128)return row.Flags;
        var overwrite=Codec(2).Overrides.SingleOrDefault(o=>o.Slot==slot);
        return overwrite is null?row.Flags:(byte)((row.Flags&~4)|(overwrite.Flags&4));
    }
    public SurveyorLayerDocument ExistingDocument()=>new(_route,_session);
    private static void Name(byte[] bytes)
    {if(bytes.Length==0||bytes.Length>1024*1024||bytes[^1]!=0||bytes.AsSpan(0,bytes.Length-1).Contains((byte)0))throw new ArgumentException("Original raw layer name requires exactly one trailing NUL.");}
    private void Write(int bank,IReadOnlyList<SurveyorLayerRow> rows,IReadOnlyList<SurveyorNativeLayerOverride>? overrides=null,uint? version=null)
    {
        var before=Codec(bank);uint format=version??before.Version;var visibility=overrides??before.Overrides;
        if(before.Version==4)throw new NotSupportedException("Highland LYR4 layer membership requires its original row extension contract.");
        if(format is not (1 or 2)||rows.Count>64||rows.Select(r=>r.Slot).Distinct().Count()!=rows.Count)throw new InvalidDataException("Invalid original layer table extent/version.");
        if(rows.Any(r=>Bank(r.Slot)!=bank)||visibility.Count>64||visibility.Select(r=>r.Slot).Distinct().Count()!=visibility.Count||visibility.Any(r=>r.Slot>=64||(r.Flags&~4)!=0))throw new InvalidDataException("Invalid layer bank/override membership.");
        if((bank!=2||format!=2)&&visibility.Count!=0)throw new InvalidDataException("This original layer version/bank has no visibility prefix.");
        using var output=new MemoryStream();using(var writer=new BinaryWriter(output,System.Text.Encoding.UTF8,true))
        {
            writer.Write(format);
            if(bank==2&&format==2){writer.Write((byte)visibility.Count);foreach(var row in visibility){writer.Write(row.Slot);writer.Write(row.Flags);}}
            writer.Write((byte)rows.Count);
            foreach(var row in rows){Name(row.NameBytes);writer.Write(row.Slot);writer.Write((uint)row.NameBytes.Length);writer.Write(row.NameBytes);writer.Write(row.Flags);}
        }
        byte[] bytes=output.ToArray();_=new SurveyorNativeLayers(bytes,bank);
        if(bank==1)_route=bytes;else _session=bytes;
    }
    public bool Create(byte vacantSlot,byte[] originalName,byte originalFlags)
    {
        int bank=Bank(vacantSlot);Name(originalName);if((originalFlags&~7)!=0)throw new NotSupportedException("New layer cannot invent unknown native flag bits.");
        var rows=Rows(bank).ToList();if(rows.Any(r=>r.Slot==vacantSlot))throw new InvalidOperationException("Requested original layer slot is occupied.");
        rows.Add(new(vacantSlot,originalFlags,(byte[])originalName.Clone()));Write(bank,rows);return true;
    }
    public bool Rename(byte slot,byte[] originalName)
    {
        Name(originalName);int bank=Bank(slot);var rows=Rows(bank).ToList();int at=rows.FindIndex(r=>r.Slot==slot);
        if(at<0)throw new InvalidDataException("Missing layer slot.");if(rows[at].NameBytes.AsSpan().SequenceEqual(originalName))return false;
        var codec=Codec(bank);
        if(codec.Version==4)
        {
            codec.Rename(slot,originalName);
            if(bank==1)_route=codec.Encode();else _session=codec.Encode();
            return true;
        }
        rows[at]=rows[at] with{NameBytes=(byte[])originalName.Clone()};Write(bank,rows);return true;
    }
    public bool SetRawFlags(byte slot,uint argument)
    {
        int bank=Bank(slot);var rows=Rows(bank).ToList();int at=rows.FindIndex(r=>r.Slot==slot);if(at<0)throw new InvalidDataException("Missing layer slot.");
        if(argument==rows[at].Flags)return false;byte next=unchecked((byte)argument);
        if(((rows[at].Flags^next)&~6)!=0)throw new NotSupportedException("Unknown original layer flag mutation.");
        var codec=Codec(bank);
        if(codec.Version==4)
        {
            codec.SetHighlandRowFlags98(slot,next);
            if(bank==1)_route=codec.Encode();else _session=codec.Encode();
            return true;
        }
        rows[at]=rows[at] with{Flags=next};Write(bank,rows);return true;
    }
    public bool Reorder(byte slot,int newIndex)
    {
        int bank=Bank(slot);var rows=Rows(bank).ToList();int old=rows.FindIndex(r=>r.Slot==slot);
        if(old<0||newIndex<0||newIndex>=rows.Count)throw new ArgumentOutOfRangeException(nameof(newIndex));if(old==newIndex)return false;
        var row=rows[old];rows.RemoveAt(old);rows.Insert(newIndex,row);Write(bank,rows);return true;
    }
    public const string RouteMergeDefaultNameKey = "$grps_layers_default_route";
    public const string SessionMergeDefaultNameKey = "$grps_layers_default_session";

    /// <summary>Plan both original layer maps and the resulting LYR banks without
    /// changing this table. The caller supplies the authored localized name bytes
    /// when an emptied bank needs its default layer.</summary>
    public SurveyorMergeLayerTablePlan18 PlanMerge(byte source, byte destination,
        byte[]? originalRouteDefaultName = null, byte[]? originalSessionDefaultName = null)
    {
        if (source == destination) throw new ArgumentException("Choose a different merge destination.", nameof(destination));
        int sourceBank = Bank(source), destinationBank = Bank(destination);
        var route = Rows(1);
        var session = Rows(2);
        if (!(sourceBank == 1 ? route : session).Any(row => row.Slot == source))
            throw new InvalidDataException("Missing original merge source layer.");
        if (!(destinationBank == 1 ? route : session).Any(row => row.Slot == destination))
            throw new InvalidDataException("Missing original merge destination layer.");

        var transfer = Enumerable.Range(0, 256).Select(slot => (ushort)slot).ToArray();
        var compaction = (ushort[])transfer.Clone();
        transfer[source] = destination;
        var compactRoute = CompactMergeBank(route, session, source, 0, originalRouteDefaultName,
            RouteMergeDefaultNameKey, compaction, out bool createdRouteDefault);
        var compactSession = CompactMergeBank(session, route, source, 128, originalSessionDefaultName,
            SessionMergeDefaultNameKey, compaction, out bool createdSessionDefault);

        var visibility = new List<SurveyorNativeLayerOverride>();
        foreach (var row in Codec(2).Overrides)
        {
            if (!route.Any(layer => layer.Slot == row.Slot))
                throw new InvalidDataException("Visibility override references a missing route layer.");
            if (row.Slot != source)
                visibility.Add(row with { Slot = checked((byte)compaction[row.Slot]) });
        }

        var result = new SurveyorLayerMembership18(_route, _session);
        result.Write(1, compactRoute);
        result.Write(2, compactSession, visibility);
        return new SurveyorMergeLayerTablePlan18(result.Encode(1), result.Encode(2),
            transfer, compaction, checked((byte)compaction[destination]),
            createdRouteDefault, createdSessionDefault);
    }

    private static IReadOnlyList<SurveyorLayerRow> CompactMergeBank(
        IReadOnlyList<SurveyorLayerRow> original, IReadOnlyList<SurveyorLayerRow> otherBank,
        byte source, byte firstSlot,
        byte[]? defaultName, string defaultNameKey, ushort[] compaction, out bool createdDefault)
    {
        var rows = original.Where(row => row.Slot != source).OrderBy(row => row.Slot).ToArray();
        createdDefault = rows.Length == 0;
        if (createdDefault)
        {
            if (defaultName is null)
                throw new InvalidOperationException("The original layer default requires localized name " + defaultNameKey + ".");
            Name(defaultName);
            byte[] uniqueName = (byte[])defaultName.Clone();
            for (int suffix = 1; otherBank.Any(row =>
                row.Slot != source && row.NameBytes.AsSpan().SequenceEqual(uniqueName)); suffix++)
            {
                var tail = System.Text.Encoding.ASCII.GetBytes(
                    "-" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\0");
                uniqueName = new byte[defaultName.Length - 1 + tail.Length];
                Array.Copy(defaultName, uniqueName, defaultName.Length - 1);
                tail.CopyTo(uniqueName, defaultName.Length - 1);
            }
            rows = new[] { new SurveyorLayerRow(firstSlot, 1, uniqueName) };
        }

        Array.Fill(compaction, SurveyorMergeLayerTablePlan18.VacantSlot, firstSlot, 64);
        for (int index = 0; index < rows.Length; index++)
        {
            var row = rows[index];
            byte slot = checked((byte)(firstSlot + index));
            compaction[row.Slot] = slot;
            rows[index] = row with { Slot = slot };
        }
        return rows;
    }

    /// <summary>The owning editor must first move/delete actual references in ALL
    /// of its source domains. This method never pretends a table edit does that
    /// work. The explicit required empty set is checked, not a success callback.</summary>
    public bool Remove(byte slot,IReadOnlyCollection<SurveyorLayerReference18> actualRemainingReferences)
    {
        _=Row(slot);if(actualRemainingReferences.Any(r=>r.Layer==slot))throw new InvalidOperationException("Original layer still has live source members.");
        int bank=Bank(slot);var rows=Rows(bank).Where(r=>r.Slot!=slot).ToArray();
        if(rows.Length==0)throw new InvalidOperationException("Keep at least one layer in the original bank.");
        Write(bank,rows);
        if(bank==1)
        {
            var session=Codec(2);if(session.Overrides.Any(r=>r.Slot==slot))Write(2,Rows(2),session.Overrides.Where(r=>r.Slot!=slot).ToArray());
        }
        return true;
    }
    public bool SetVisibilityOverride(byte routeSlot,bool? hidden,bool explicitlyUpgradeV1=false)
    {
        if(Bank(routeSlot)!=1)throw new ArgumentException("Route visibility override requires a route slot.");_=Row(routeSlot);
        var codec=Codec(2);uint version=codec.Version;
        if(version==4)
        {
            if(hidden is null)throw new NotSupportedException("Highland LYR4 retains the existing profile visibility entry.");
            if(!codec.SetHighlandRouteVisibility98(routeSlot,hidden.Value))return false;
            _session=codec.Encode();
            return true;
        }
        if(version==1)
        {
            if(hidden is null)return false;
            if(!explicitlyUpgradeV1)throw new NotSupportedException("Explicit original v1-to-v2 layer conversion is required before adding an override.");version=2;
        }
        var rows=codec.Overrides.ToList();int at=rows.FindIndex(r=>r.Slot==routeSlot);
        if(hidden is null){if(at<0)return false;rows.RemoveAt(at);}
        else
        {
            byte flags=hidden.Value?(byte)4:(byte)0;
            if(at>=0){if(rows[at].Flags==flags&&version==codec.Version)return false;rows[at]=new(routeSlot,flags);}
            else rows.Add(new(routeSlot,flags));
        }
        Write(2,Rows(2),rows,version);return true;
    }
    public bool SetExistingRouteVisibilityOverride(byte slot,bool hidden)=>SetVisibilityOverride(slot,hidden);
    public void ValidateSave(byte[] originalRoute,byte[] originalSession,IReadOnlyCollection<byte> actuallyCreatedSlots,IReadOnlyCollection<byte> actuallyRetiredSlots,
        bool layerSlotsRebound = false, bool serializedLayerBanks = false)
    {
        // Native Merge compacts the layer IDs. A saved slot can now contain
        // an ordinary Add row (base flag 0) or a bank default (base flag 1).
        // The live SetRawFlags path still only edits lock and visibility.
        int knownFlags = serializedLayerBanks ? 7 : 6;
        for(int bank=1;bank<=2;bank++)
        {
            var before=new SurveyorNativeLayers(bank==1?originalRoute:originalSession,bank);var after=Codec(bank);
            if(before.Version!=after.Version&&!(bank==2&&before.Version==1&&after.Version==2))throw new InvalidDataException("Unknown layer version change.");
            var old=before.Layers.ToDictionary(r=>r.Slot);var current=after.Layers.ToDictionary(r=>r.Slot);
            foreach(byte id in current.Keys.Except(old.Keys))if(!actuallyCreatedSlots.Contains(id)||(current[id].Flags&~7)!=0)throw new InvalidDataException("New original layer slot has no owning creation record.");
            foreach(byte id in old.Keys.Except(current.Keys))if(!actuallyRetiredSlots.Contains(id))throw new InvalidDataException("Original layer disappeared without actual retirement.");
            foreach(byte id in old.Keys.Intersect(current.Keys))if(!layerSlotsRebound&&((old[id].Flags^current[id].Flags)&~knownFlags)!=0)throw new InvalidDataException("Original unknown layer flags changed.");
            // Grammar consumes the entire file; the codec preserves raw ordered
            // names/flags/slots and rejects unknown suffixes rather than dropping.
        }
        foreach(var row in Codec(2).Overrides)if(!Codec(1).Layers.Any(r=>r.Slot==row.Slot))throw new InvalidDataException("Visibility override references a missing route layer.");
    }
}

/// <summary>Two original Merge passes over 256 layer slots. Transfer maps
/// the source to the pre-compaction destination. Compaction maps surviving
/// slots to their final slots, with VacantSlot for holes in either layer bank.</summary>
public sealed class SurveyorMergeLayerTablePlan18
{
    public const ushort VacantSlot = ushort.MaxValue;
    private readonly byte[] _route, _session;

    internal SurveyorMergeLayerTablePlan18(byte[] route, byte[] session,
        ushort[] transfer, ushort[] compaction, byte finalDestination,
        bool createdRouteDefault, bool createdSessionDefault)
    {
        _route = route;
        _session = session;
        Transfer = Array.AsReadOnly(transfer);
        Compaction = Array.AsReadOnly(compaction);
        FinalDestination = finalDestination;
        CreatedRouteDefault = createdRouteDefault;
        CreatedSessionDefault = createdSessionDefault;
    }

    public IReadOnlyList<ushort> Transfer { get; }
    public IReadOnlyList<ushort> Compaction { get; }
    public byte FinalDestination { get; }
    public bool CreatedRouteDefault { get; }
    public bool CreatedSessionDefault { get; }
    public byte[] Encode(int bank) => bank switch
    {
        1 => (byte[])_route.Clone(),
        2 => (byte[])_session.Clone(),
        _ => throw new ArgumentOutOfRangeException(nameof(bank))
    };
}

public sealed record SurveyorLayerReference18(string RelativeFile,uint Id,byte Layer);

/// <summary>Complete actor references from a declared supported OBS population.
/// An opaque subclass is NOT silently called empty. Track/other reference domains
/// must contribute their real decoded rows before an owning edit can retire layers.</summary>
public static class SurveyorLayerReferences18
{
    public static IReadOnlyList<SurveyorLayerReference18> ReadActors(string relativeFile,byte[] actualObs)
    {
        var codec=new SurveyorNativeRecords(actualObs,0,9);var result=new List<SurveyorLayerReference18>();
        foreach(var actor in TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.ReadAll(actualObs))result.Add(new(relativeFile,actor.Id,actor.Layer));
        return result.AsReadOnly();
    }
}
#endif
