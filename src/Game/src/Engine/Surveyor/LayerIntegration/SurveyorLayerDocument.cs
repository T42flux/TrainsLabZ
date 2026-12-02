using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.LayerIntegration;

public sealed record SurveyorLayerRow(byte Slot,byte Flags,byte[] NameBytes);

/// <summary>Original .lyr v1/v2existing-slot owner. Raw names/flags/bank/order
/// remain source bytes. Layer slots are persisted identities; native heap object
/// stable IDs/intern handles are NOT present here and are never fabricated.</summary>
public sealed class SurveyorLayerDocument
{
    private byte[] _route,_session;
    public uint RouteVersion=>new SurveyorNativeLayers(_route,1).Version;
    public uint SessionVersion=>new SurveyorNativeLayers(_session,2).Version;
    public string Fingerprint=>Hash(_route)+":"+Hash(_session);
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    public SurveyorLayerDocument(byte[] originalRouteLayers,byte[] originalSessionLayers)
    {_route=(byte[])originalRouteLayers.Clone();_session=(byte[])originalSessionLayers.Clone();_=new SurveyorNativeLayers(_route,1);_=new SurveyorNativeLayers(_session,2);}
    public byte[] Encode(int bank)=>bank switch{1=>(byte[])_route.Clone(),2=>(byte[])_session.Clone(),_=>throw new ArgumentOutOfRangeException(nameof(bank))};
    public IReadOnlyList<SurveyorLayerRow> Rows(int bank)
        =>new SurveyorNativeLayers(Encode(bank),bank).Layers.Select(l=>new SurveyorLayerRow(l.Slot,l.Flags,(byte[])l.NameBytes.Clone())).ToArray();
    public SurveyorLayerRow Row(byte slot)
    {
        int bank=slot<64?1:slot>=128&&slot<192?2:throw new ArgumentOutOfRangeException(nameof(slot));
        return Rows(bank).SingleOrDefault(l=>l.Slot==slot)??throw new InvalidDataException("Missing original layer slot "+slot);
    }
    public bool TryRow(byte slot,out SurveyorLayerRow? row)
    {
        int bank=slot<64?1:slot>=128&&slot<192?2:throw new ArgumentOutOfRangeException(nameof(slot));row=Rows(bank).SingleOrDefault(l=>l.Slot==slot);return row is not null;
    }
    public byte EffectiveFlags(byte slot)
    {
        var row=Row(slot);if(slot>=128)return row.Flags;
        var overwrite=new SurveyorNativeLayers(_session,2).Overrides.SingleOrDefault(o=>o.Slot==slot);
        return overwrite is null?row.Flags:(byte)((row.Flags&~4)|(overwrite.Flags&4));
    }
    public bool Rename(byte slot,byte[] exactNulTerminatedName)
    {
        if(!TryRow(slot,out _))return false;int bank=slot<64?1:2;var codec=new SurveyorNativeLayers(Encode(bank),bank);codec.Rename(slot,exactNulTerminatedName);
        byte[] result=codec.Encode();bool changed=!result.AsSpan().SequenceEqual(bank==1?_route:_session);if(bank==1)_route=result;else _session=result;return changed;
    }
    /// <summary>Original12cf28compares full uint argument BEFORE storing low byte.
    /// Return true means an APIrecord is required even if bytes remain unchanged
    /// (e.g.0x101while stored1). UIpermission is a separate caller responsibility.</summary>
    public bool SetRawFlags(byte slot,uint originalArgument)
    {
        if(!TryRow(slot,out var row))return false;if(originalArgument==row!.Flags)return false;int bank=slot<64?1:2;
        var codec=new SurveyorNativeLayers(Encode(bank),bank);byte value=unchecked((byte)originalArgument);
        if(((row.Flags^value)&~6)!=0)throw new NotSupportedException("Unknown original layer flag mutation needs its actual source owner; preserve existing bits.");
        if(codec.Version==4)codec.SetHighlandRowFlags98(slot,value);
        else {codec.SetFlags(slot,255,false);codec.SetFlags(slot,value,true);}
        if(bank==1)_route=codec.Encode();else _session=codec.Encode();return true;
    }
    public bool SetExistingRouteVisibilityOverride(byte routeSlot,bool hidden)
    {
        if(routeSlot>=64)throw new ArgumentException("Original route slot required.");_=Row(routeSlot);
        var codec=new SurveyorNativeLayers(_session,2);
        if(codec.Version==4)
        {
            if(!codec.SetHighlandRouteVisibility98(routeSlot,hidden))return false;
            _session=codec.Encode();
            return true;
        }
        if(codec.Version!=2)throw new NotSupportedException("Version1has no override prefix; no implicit original writer-version migration.");
        byte[] candidate=(byte[])_session.Clone();int count=candidate[4],at=5;bool found=false,changed=false;
        for(int i=0;i<count;i++,at+=2)if(candidate[at]==routeSlot)
        {byte flags=hidden?(byte)4:(byte)0;changed=candidate[at+1]!=flags;candidate[at+1]=flags;found=true;break;}
        if(!found)throw new NotSupportedException("Creating/removing an override entry needs its source metadata owner; existing-slot scope only.");
        _=new SurveyorNativeLayers(candidate,2);_session=candidate;return changed;
    }
}
