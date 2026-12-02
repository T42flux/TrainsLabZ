using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.ManagedS1;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend22;
#endif

namespace TrainzLab.Engine.Surveyor.SaveIntegration;

public sealed record SurveyorSaveChange(string RelativeFile,string Owner,string BeforeSha256,string AfterSha256,bool AlreadyInCurrentRoot);

/// <summary>Immutable original-format plan. This is managed save coordination,
/// NOT a replacement original binary format or a native assetdb publication.</summary>
public sealed class SurveyorSavePlan
{
    private readonly Dictionary<string,byte[]> _files;
    private readonly SurveyorSaveFileEdit[] _edits;
    public string CurrentRootFingerprint {get;}
    public string ResultFingerprint {get;}
    public SurveyorNativeKuid RouteId {get;}
    public SurveyorNativeKuid SessionId {get;}
    internal bool RouteOnly98 { get; }
    public IReadOnlyList<SurveyorSaveChange> Changes {get;}
    public IReadOnlyList<SurveyorSaveFileEdit> Contributions=>Array.AsReadOnly(_edits);
    internal SurveyorSavePlan(Dictionary<string,byte[]> files,IEnumerable<SurveyorSaveFileEdit> edits,IEnumerable<SurveyorSaveChange> changes,string rootFingerprint,SurveyorNativeKuid routeId,SurveyorNativeKuid sessionId,bool routeOnly98=false)
    {_files=SurveyorSaveBytes.Copy(files);_edits=edits.ToArray();Changes=Array.AsReadOnly(changes.ToArray());CurrentRootFingerprint=rootFingerprint;ResultFingerprint=SurveyorSaveBytes.BundleHash(_files);RouteId=routeId;SessionId=sessionId;RouteOnly98=routeOnly98;}
    public IReadOnlyDictionary<string,byte[]> EncodeFiles()=>SurveyorSaveBytes.Copy(_files);
    internal byte[] EncodeGround98() => (byte[])_files["route/mapfile.gnd"].Clone();

    internal void VerifyReadbackBytes98(IReadOnlyDictionary<string,byte[]> actual)
    {
        if(!_files.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(actual.Keys))
            throw new IOException("Original export file membership readback mismatch.");
        foreach(var pair in _files)
            if(!actual[pair.Key].AsSpan().SequenceEqual(pair.Value))
                throw new IOException("Original export byte readback mismatch: "+pair.Key);
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal void VerifyBoardConstruction98(SurveyorBoardSave22 construction)
        => construction.VerifyNativePlan98(_files);
#endif

    internal SurveyorSavePlan WithGroundMinimap98(byte[] ground)
    {
        const string file="route/mapfile.gnd";
        var output=new Dictionary<string,byte[]>(_files,StringComparer.Ordinal);
        output[file]=ground;
        var owner=_edits.Single(edit=>edit.RelativeFile==file);
        var changes=Changes.Where(change=>change.RelativeFile!=file).Append(
            new(file,owner.Owner,owner.BasedOnSha256,SurveyorSaveBytes.Hash(ground),false));
        // The original owner contributions still pin the live model. The result pins the derived file.
        return new(output,_edits,changes,CurrentRootFingerprint,RouteId,SessionId,RouteOnly98);
    }
    public SurveyorNativeRoute ReadOriginalBundle(SurveyorNativeCatalog originalCatalog)
    {var route=new SurveyorNativeRoute(_files,originalCatalog,RouteOnly98);if(route.RouteId!=RouteId||route.SessionId!=SessionId)throw new InvalidDataException("Original save plan content identities changed.");return route;}
}

/// <summary>Compose mutually exclusive original FILE owners against one frozen
/// base and the current native bundle. Do not overwrite a newer file from a stale
/// terrain/track adapter, or drop scenery edits already in the root OBS object.</summary>
public static class SurveyorSaveComposition
{
    public static SurveyorSavePlan Compose(SurveyorNativeRoute frozenOriginalBase,SurveyorNativeRoute currentRoot,IEnumerable<SurveyorSaveFileEdit> contributions,SurveyorNativeCatalog originalCatalog,IReadOnlyDictionary<string,SurveyorS1Source>? s1Sources=null
#if TRAINZLAB_SURVEYOR_90S1
        ,SurveyorTrainLayers20? actualRouteTrains22=null,SurveyorProfileTrains20? actualProfileTrains22=null
#endif
        )
    {
        var baseline=frozenOriginalBase.EncodeFiles();var current=currentRoot.EncodeFiles();var edits=contributions.ToArray();
        const string bookmark=SurveyorNativeBookmarks98.File;
        bool newBookmark=edits.Any(edit=>edit.RelativeFile==bookmark&&edit.Owner==SurveyorNativeBookmarks98.Owner)&&
            SurveyorNativeBookmarks98.AdmitNew(baseline,current,allow:true);
        if(current.Count!=baseline.Count+(newBookmark?1:0)||baseline.Keys.Any(key=>!current.ContainsKey(key)))
            throw new NotSupportedException("Original file membership changed; no guessed creation/removal/unknown-file loss.");
        if(frozenOriginalBase.RouteId!=currentRoot.RouteId||frozenOriginalBase.SessionId!=currentRoot.SessionId)throw new NotSupportedException("Original SaveAs/content IDremapping requires its actual owner.");
        var byFile=new Dictionary<string,SurveyorSaveFileEdit>(StringComparer.Ordinal);
        foreach(var edit in edits)
        {
            if(!byFile.TryAdd(edit.RelativeFile,edit))throw new InvalidOperationException("Two original owners write the same file: "+edit.RelativeFile);
            if(!baseline.TryGetValue(edit.RelativeFile,out var original))
            {
                if(newBookmark&&edit.RelativeFile==bookmark&&edit.Owner==SurveyorNativeBookmarks98.Owner&&
                    edit.BasedOnSha256==SurveyorSaveBytes.Hash(Array.Empty<byte>())&&
                    current[bookmark].AsSpan().SequenceEqual(edit.Encode()))continue;
                throw new InvalidDataException("Contribution targets an unknown original file: "+edit.RelativeFile);
            }
            if(SurveyorSaveBytes.Hash(original)!=edit.BasedOnSha256)throw new InvalidOperationException("Contributor started from another original save generation: "+edit.RelativeFile);
            if(s1Sources is not null&&s1Sources.TryGetValue(edit.RelativeFile,out var source))
            {
                if(edit.RelativeFile is not ("route/mapfile.obs" or "session/profile.obs")||edit.OwnerRevision!=source.Generation)throw new InvalidOperationException("Stale or foreign S1 file owner.");
                source.ValidateSave(original,edit.Encode());
            }
#if TRAINZLAB_SURVEYOR_90S1
            else if(edit.RelativeFile=="route/mapfile.trc"&&actualRouteTrains22 is{}routeTrains22)
            {
                if(edit.OwnerRevision!=routeTrains22.Revision||edit.ResultSha256!=SurveyorSaveBytes.Hash(routeTrains22.Encode()))throw new InvalidOperationException("Stale or foreign actual route train-layer owner.");
                routeTrains22.ValidateSave(original,edit.Encode());
            }
            else if(edit.RelativeFile=="session/profile.dat"&&actualProfileTrains22 is{}profileTrains22)
            {
                profileTrains22.RequireRetirementAuthority();
                if(edit.OwnerRevision!=profileTrains22.Revision||edit.ResultSha256!=SurveyorSaveBytes.Hash(profileTrains22.Encode()))throw new InvalidOperationException("Stale or foreign actual profile train-layer owner.");
                profileTrains22.ValidateSave(original,edit.Encode());
            }
#endif
            else SurveyorSaveFileValidation.Validate(edit.RelativeFile,original,edit.Encode());
        }
        var merged=SurveyorSaveBytes.Copy(current);var changes=new List<SurveyorSaveChange>();
        if(newBookmark)
        {
            var added=byFile[bookmark];
            changes.Add(new(bookmark,added.Owner,added.BasedOnSha256,added.ResultSha256,true));
        }
        foreach(var pair in baseline.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            string before=SurveyorSaveBytes.Hash(pair.Value),latest=SurveyorSaveBytes.Hash(current[pair.Key]);
            if(!byFile.TryGetValue(pair.Key,out var edit))
            {
                if(before!=latest)throw new InvalidOperationException("Current original file changed without an admitted owner: "+pair.Key);
                continue; // Unknown/type-specific files survive EXACTLY.
            }
            // In-place scenery can already be in currentRoot; terrain/track
            // use their own codecs. Accept only base or exactly that SAME result.
            if(latest!=before&&latest!=edit.ResultSha256)throw new InvalidOperationException("Stale participant would overwrite newer original bytes: "+pair.Key);
            merged[pair.Key]=edit.Encode();
            if(edit.ResultSha256!=before)changes.Add(new(pair.Key,edit.Owner,before,edit.ResultSha256,latest==edit.ResultSha256));
        }
        if (frozenOriginalBase.RouteOnly98 != currentRoot.RouteOnly98)
            throw new InvalidDataException("Native editor save scope changed during composition.");
        var validated=new SurveyorNativeRoute(merged,originalCatalog,currentRoot.RouteOnly98);
        if(validated.RouteId!=frozenOriginalBase.RouteId||validated.SessionId!=frozenOriginalBase.SessionId||validated.SessionConfig.ReadKuid("map-kuid")!=validated.RouteId)throw new InvalidDataException("Composed original map/profile IDs or link changed.");
        return new(merged,edits,changes,SurveyorSaveBytes.BundleHash(current),validated.RouteId,validated.SessionId,validated.RouteOnly98);
    }
}
