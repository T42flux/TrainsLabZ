using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Buffers.Binary;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrackIntegration;

namespace TrainzLab.Engine.Surveyor.SaveIntegration;

internal static class SurveyorSaveBytes
{
    internal static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    internal static string Clean(string relative)
    {
        if(string.IsNullOrWhiteSpace(relative)||relative.StartsWith('/')||relative.Contains('\\')||relative.Contains(':')||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new ArgumentException("Unsafe original bundle member name.");return relative;
    }
    internal static Dictionary<string,byte[]> Copy(IReadOnlyDictionary<string,byte[]> files)
        =>files.ToDictionary(p=>Clean(p.Key),p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
    internal static string BundleHash(IReadOnlyDictionary<string,byte[]> files)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> lengths=stackalloc byte[12];
        foreach(var pair in files.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            byte[] name=Encoding.UTF8.GetBytes(Clean(pair.Key));BinaryPrimitives.WriteInt32LittleEndian(lengths,name.Length);BinaryPrimitives.WriteInt64LittleEndian(lengths[4..],pair.Value.LongLength);
            hash.AppendData(lengths);hash.AppendData(name);hash.AppendData(pair.Value);
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
}

/// <summary>One original file owner's contribution, never an alternate save
/// format. BasedOn is the exact source byte fingerprint at owner registration.</summary>
public sealed class SurveyorSaveFileEdit
{
    private readonly byte[] _bytes;
    public string RelativeFile {get;}
    public string Owner {get;}
    public string BasedOnSha256 {get;}
    public string ResultSha256 {get;}
    public long OwnerRevision {get;}
    public SurveyorSaveFileEdit(string relativeFile,string owner,string basedOnSha256,long ownerRevision,byte[] originalFormatBytes)
    {
        RelativeFile=SurveyorSaveBytes.Clean(relativeFile);if(string.IsNullOrWhiteSpace(owner))throw new ArgumentException("Name the actual original file owner.");
        if(basedOnSha256.Length!=64||basedOnSha256.Any(c=>!Uri.IsHexDigit(c)))throw new ArgumentException("Original source fingerprint required.");
        Owner=owner;BasedOnSha256=basedOnSha256.ToLowerInvariant();OwnerRevision=ownerRevision;_bytes=(byte[])originalFormatBytes.Clone();ResultSha256=SurveyorSaveBytes.Hash(_bytes);
    }
    public byte[] Encode()=>(byte[])_bytes.Clone();
}

/// <summary>ONLY previously decoded original editor operations are admitted.
/// Unknown/type-specific/profile/TRC/RLR/BMKmembers remain exact base bytes.
/// This validator is not an original engine reader, resource factory or UIlaw.</summary>
public static class SurveyorSaveFileValidation
{
    public static bool Supported(string file)=>file is "route/mapfile.obs" or "session/profile.obs" or "route/mapfile.gnd" or "route/mapfile.trk" or "session/profile.trk" or "route/mapfile.lyr" or "session/profile.lyr" or "route/config.chump" or "session/config.chump" or SurveyorNativeBookmarks98.File;
    public static void Validate(string file,byte[] original,byte[] edited)
    {
        if(original.AsSpan().SequenceEqual(edited))return;
        if(!Supported(file))throw new NotSupportedException("Original opaque/unproven file owner cannot be silently rewritten: "+file);
        if(file==SurveyorNativeBookmarks98.File)
        {
            SurveyorNativeBookmarks98.ValidateEdit(original,edited);
            return;
        }
        if(file.EndsWith(".obs",StringComparison.Ordinal))
        {
            var before=new SurveyorNativeRecords(original,0,9);var restore=new SurveyorNativeRecords(edited,0,9);
            if(before.EndOffset!=original.Length||restore.EndOffset!=edited.Length)throw new InvalidDataException("Original OBS extent changed.");
            foreach(var row in before.Records)
            {
                SurveyorNativeActor actor;
                try{actor=before.ReadActor(row.Id);}catch(NotSupportedException){continue;}
                restore.SetActorPose(actor.Id,actor.Position,actor.YawBits,actor.Layer);
            }
            if(!restore.Encode().AsSpan().SequenceEqual(original))throw new InvalidDataException("OBS changes original IDs/resources/unknown state beyond admitted pose fields.");return;
        }
        if(file.EndsWith(".trk",StringComparison.Ordinal))
        {new SurveyorTrackDocument(original).ValidateCompatibleEdits(new(edited));return;}
        if(file.EndsWith(".lyr",StringComparison.Ordinal))
        {
            int bank=file.StartsWith("route/",StringComparison.Ordinal)?1:2;var before=new SurveyorNativeLayers(original,bank);var after=new SurveyorNativeLayers(edited,bank);
            if(before.Version!=after.Version||!before.Layers.Select(l=>l.Slot).SequenceEqual(after.Layers.Select(l=>l.Slot))||!before.Overrides.Select(o=>o.Slot).SequenceEqual(after.Overrides.Select(o=>o.Slot)))throw new NotSupportedException("Original layer creation/removal/order/version is outside existing rename/flag owner.");
            foreach(var pair in before.Layers.Zip(after.Layers))if(((pair.First.Flags^pair.Second.Flags)&~6)!=0)throw new NotSupportedException("Unknown original layer flag mutation.");
            // Parser bounds raw names and override0x04. All other bytes have no
            // opaque suffix in this positively decoded v1/v2grammar.
            return;
        }
        if(file.EndsWith("config.chump",StringComparison.Ordinal))
        {
            if (file == "route/config.chump" && SurveyorNativeConfig.IsWorldOriginEdit98(original, edited)) return;
            var before=new SurveyorNativeConfig(original);var after=new SurveyorNativeConfig(edited);var a=before.Fields;var b=after.Fields;
            if(a.Count!=b.Count)throw new NotSupportedException("Original config field membership changed.");
            for(int i=0;i<a.Count;i++)
            {
                if(a[i].Name!=b[i].Name||a[i].Kind!=b[i].Kind)throw new InvalidDataException("Original config field order/type changed.");
                if(a[i].Name=="username"){_=after.ReadText("username");continue;}
                if(!a[i].Value.AsSpan().SequenceEqual(b[i].Value))throw new NotSupportedException("Original config identity/type-specific field changed: "+a[i].Name);
            }
            return;
        }
        if(file.EndsWith(".gnd",StringComparison.Ordinal))
        {
            var before=new SurveyorNativeGround(original);var after=new SurveyorNativeGround(edited);
            if(original[3]!=edited[3]||!before.Sections.Select(s=>(s.X,s.Y)).SequenceEqual(after.Sections.Select(s=>(s.X,s.Y))))throw new NotSupportedException("Original GNDversion/board topology changed.");
            int header=8+before.Sections.Count*20,oldStart=before.Sections.FirstOrDefault()?.VertexOffset??original.Length,newStart=after.Sections.FirstOrDefault()?.VertexOffset??edited.Length;
            if(!original.AsSpan(header,oldStart-header).SequenceEqual(edited.AsSpan(header,newStart-header)))throw new InvalidDataException("Opaque original GNDfile-level block changed.");
            foreach(var section in before.Sections)
            {
                var next=after.Sections.Single(s=>s.X==section.X&&s.Y==section.Y);
                static int PaletteEnd(byte[] bytes,int p)
                {
                    int count=checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(p,4)));p+=4;
                    for(int i=0;i<count;i++){uint bits=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(p,4));p+=BitConverter.UInt32BitsToSingle(bits)==0?4:12;}return p;
                }
                int oldPaletteEnd=PaletteEnd(original,section.VertexOffset),newPaletteEnd=PaletteEnd(edited,next.VertexOffset);
                if(!original.AsSpan(section.VertexOffset,oldPaletteEnd-section.VertexOffset).SequenceEqual(edited.AsSpan(next.VertexOffset,newPaletteEnd-next.VertexOffset)))throw new InvalidDataException("Original GNDpalette bytes/usage changed during height/water save.");
                if(!before.PaletteAt(section.X,section.Y).SequenceEqual(after.PaletteAt(section.X,section.Y))||!before.TrailerAt(section.X,section.Y).AsSpan().SequenceEqual(after.TrailerAt(section.X,section.Y)))throw new NotSupportedException("Original palette resources/opaque8192trailer changed.");
                for(int y=0;y<76;y++)for(int x=0;x<76;x++)
                {
                    var a=before.VertexAt(section.X,section.Y,x,y);var b=after.VertexAt(section.X,section.Y,x,y);
                    if(!a.Materials.SequenceEqual(b.Materials)||!float.IsFinite(BitConverter.UInt32BitsToSingle(b.HeightBits)))throw new NotSupportedException("GNDpaint/nonfinite editing lacks its source owner.");
                }
                var water=after.WaterAt(section.X,section.Y);
                if(water.Any(w=>w.X<0||w.X>=36||w.Y<0||w.Y>=36||!float.IsFinite(BitConverter.UInt32BitsToSingle(w.HeightBits)))||water.Select(w=>(w.X,w.Y)).Distinct().Count()!=water.Count)throw new InvalidDataException("Invalid original classic water records.");
            }
            for(int i=0;i+1<before.Sections.Count;i++)
            {
                int a=before.Sections[i].TrailerOffset+8192,b=before.Sections[i+1].VertexOffset,c=after.Sections[i].TrailerOffset+8192,d=after.Sections[i+1].VertexOffset;
                if(!original.AsSpan(a,b-a).SequenceEqual(edited.AsSpan(c,d-c)))throw new InvalidDataException("Opaque original GNDinter-section gap changed.");
            }
            // Any bytes beyond the original last known trailer remain opaque.
            int oldEnd=before.Sections.Count==0?oldStart:before.Sections[^1].TrailerOffset+8192,newEnd=after.Sections.Count==0?newStart:after.Sections[^1].TrailerOffset+8192;
            if(!original.AsSpan(oldEnd).SequenceEqual(edited.AsSpan(newEnd)))throw new InvalidDataException("Original GNDopaque trailing bytes changed.");
            return;
        }
        throw new NotSupportedException(file);
    }
}
