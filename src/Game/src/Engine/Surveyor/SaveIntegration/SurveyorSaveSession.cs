using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.ManagedS1;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend20;
#endif

namespace TrainzLab.Engine.Surveyor.SaveIntegration;

/// <summary>Owner-thread capture/revalidation only. Root connects actual
/// controller encoders and generations; encoders reject unfinished strokes.
/// No parallel save, world mutation, UI side effect or native success is assumed.</summary>
public sealed class SurveyorSaveSession
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SurveyorNativeRoute _baseline;
    private readonly SurveyorNativeCatalog _catalog;
    private readonly Func<SurveyorNativeRoute> _currentRoot;
    private sealed record Participant(string File,string Owner,string BaseHash,Func<long> Revision,Func<byte[]> Encode,SurveyorS1Source? S1=null,bool OptionalEmpty98=false
#if TRAINZLAB_SURVEYOR_90S1
        ,SurveyorTrainLayers20? RouteTrains22=null,SurveyorProfileTrains20? ProfileTrains22=null
#endif
        );
    private readonly Dictionary<string,Participant> _participants=new(StringComparer.Ordinal);
    public SurveyorSaveSession(SurveyorNativeRoute originalLoadedBundle,SurveyorNativeCatalog originalCatalog,Func<SurveyorNativeRoute> actualCurrentRoot)
    {_catalog=originalCatalog;_baseline=new(originalLoadedBundle.EncodeFiles(),originalCatalog,originalLoadedBundle.RouteOnly98);_currentRoot=actualCurrentRoot??throw new ArgumentNullException(nameof(actualCurrentRoot));}
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Original save capture/commit must run on its one owning editor thread.");}
    public void Register(string originalRelativeFile,string owner,byte[] exactControllerSource,Func<long> actualRevision,Func<byte[]> originalFormatEncoder)
    {
        Owner();string file=SurveyorSaveBytes.Clean(originalRelativeFile);
        if(!SurveyorSaveFileValidation.Supported(file))throw new NotSupportedException("No admitted original editor codec for "+file);
        RegisterExact22(file,owner,exactControllerSource,actualRevision,originalFormatEncoder);
    }
    private void RegisterExact22(string file,string owner,byte[] exactControllerSource,Func<long> actualRevision,Func<byte[]> originalFormatEncoder)
    {
        Owner();file=SurveyorSaveBytes.Clean(file);
        byte[] baseline=_baseline.OriginalFile(file);string hash=SurveyorSaveBytes.Hash(exactControllerSource);
        if(hash!=SurveyorSaveBytes.Hash(baseline))throw new InvalidDataException("Actual controller source differs from the session's frozen original file.");
        if(string.IsNullOrWhiteSpace(owner))throw new ArgumentException("Name the actual owner.");
        if(!_participants.TryAdd(file,new(file,owner,hash,actualRevision??throw new ArgumentNullException(nameof(actualRevision)),originalFormatEncoder??throw new ArgumentNullException(nameof(originalFormatEncoder)))))throw new InvalidOperationException("Original file already reserved by another save participant: "+file);
    }
#if TRAINZLAB_SURVEYOR_90S1
    public void RegisterCurrentNativeTrainOwners93(string routeOwner,string profileOwner,
        Func<SurveyorTrainLayers20> currentRoute,Func<SurveyorProfileTrains20> currentProfile,
        Func<byte[],byte[],TrainAuthoring.NativeEditorTrainHydration93?> actualConstructionProof,
        Func<byte[],byte[]>? writeProfilePoints98=null,Func<long>? profileRevision98=null)
    {
        Owner();ArgumentNullException.ThrowIfNull(actualConstructionProof);
        var initialRoute=currentRoute();var initialProfile=currentProfile();
        byte[] route=initialRoute.Encode(),profile=initialProfile.Encode();
        byte[] Checked(bool session)
        {
            byte[] a=currentRoute().Encode(),b=currentProfile().Encode();
            if(actualConstructionProof(a,b)is{}proof)proof.RequireNative(a,b);
            else{initialRoute.ValidateSave(_baseline.OriginalFile("route/mapfile.trc"),a);initialProfile.ValidateSave(profile,b);}
            return session?(writeProfilePoints98?.Invoke(b)??b):a;
        }
        RegisterExact22("route/mapfile.trc",routeOwner,route,()=>currentRoute().Revision,()=>Checked(false));
        if (!_baseline.RouteOnly98)
            RegisterExact22("session/profile.dat",profileOwner,writeProfilePoints98?.Invoke(profile)??profile,
                profileRevision98??(()=>currentProfile().Revision),()=>Checked(true));
    }
    public void RegisterRouteTrainLayers22(string owner,SurveyorTrainLayers20 actualSource)
    {
        Owner();ArgumentNullException.ThrowIfNull(actualSource);const string file="route/mapfile.trc";
        byte[] exact=actualSource.Encode();actualSource.ValidateSave(_baseline.OriginalFile(file),exact);
        RegisterExact22(file,owner,exact,()=>actualSource.Revision,actualSource.Encode);
        _participants[file]=_participants[file] with{RouteTrains22=actualSource};
    }
    public void RegisterProfileTrainLayers22(string owner,SurveyorProfileTrains20 actualSource)
    {
        Owner();ArgumentNullException.ThrowIfNull(actualSource);const string file="session/profile.dat";
        actualSource.RequireRetirementAuthority();byte[] exact=actualSource.Encode();actualSource.ValidateSave(_baseline.OriginalFile(file),exact);
        RegisterExact22(file,owner,exact,()=>actualSource.Revision,actualSource.Encode);
        _participants[file]=_participants[file] with{ProfileTrains22=actualSource};
    }
#endif
    public void RegisterS1(string originalRelativeFile,string owner,SurveyorS1Source source)
    {
        Owner();if(originalRelativeFile is not ("route/mapfile.obs" or "session/profile.obs"))throw new ArgumentException("S1 owner requires its exact OBS member.");
        Register(originalRelativeFile,owner,source.Encode(),()=>source.Generation,source.Encode);
        _participants[originalRelativeFile]=_participants[originalRelativeFile] with{S1=source};
    }
    internal void RegisterNewBookmark98(Func<long> revision,Func<byte[]> encode)
    {
        Owner();
        const string file=SurveyorNativeBookmarks98.File;
        if(_baseline.EncodeFiles().ContainsKey(file)||
            !_participants.TryAdd(file,new(file,SurveyorNativeBookmarks98.Owner,SurveyorSaveBytes.Hash(Array.Empty<byte>()),
                revision,encode,OptionalEmpty98:true)))
            throw new InvalidOperationException("A route bookmark owner is already installed.");
    }

    internal void RegisterNorthbayVertex98(string file, byte[]? original, Func<long> revision, Func<byte[]> encode)
    {
        Owner();
        if (_baseline.RouteId.ToString() != NorthbayFirstSaveState98.Route ||
            _baseline.SessionId.ToString() != NorthbayFirstSaveState98.Identity || !NorthbayFirstSaveVertices98.IsMember(file))
            throw new InvalidDataException("Northbay VTX2 save participant has a different native source.");
        const string owner = NorthbayFirstSaveVertices98.Owner;
        if (original is not null)
            RegisterExact22(file, owner, original, revision, encode);
        else if (!_participants.TryAdd(file, new(file, owner, SurveyorSaveBytes.Hash(Array.Empty<byte>()),
            revision, encode, OptionalEmpty98: true)))
            throw new InvalidOperationException("Northbay VTX2 save participant is already installed.");
    }

    private static SurveyorSaveFileEdit? Capture(Participant p)
    {
        long before=p.Revision();byte[] bytes=p.Encode();long after=p.Revision();
        if(before!=after)throw new InvalidOperationException("Original save participant changed during encode: "+p.File);
        if(p.OptionalEmpty98 && bytes.Length==0)return null;
        return new(p.File,p.Owner,p.BaseHash,before,bytes);
    }
    public SurveyorSavePlan Prepare()
    {
        Owner();var current=new SurveyorNativeRoute(_currentRoot().EncodeFiles(),_catalog,_baseline.RouteOnly98);string before=SurveyorSaveBytes.BundleHash(current.EncodeFiles());
        var edits=_participants.Values.OrderBy(p=>p.File,StringComparer.Ordinal).Select(Capture).OfType<SurveyorSaveFileEdit>().ToArray();
        if(before!=SurveyorSaveBytes.BundleHash(_currentRoot().EncodeFiles()))throw new InvalidOperationException("Actual original bundle changed during save capture.");
        return SurveyorSaveComposition.Compose(_baseline,current,edits,_catalog,_participants.Values.Where(p=>p.S1 is not null).ToDictionary(p=>p.File,p=>p.S1!,StringComparer.Ordinal)
#if TRAINZLAB_SURVEYOR_90S1
            ,_participants.Values.Select(p=>p.RouteTrains22).SingleOrDefault(p=>p is not null),_participants.Values.Select(p=>p.ProfileTrains22).SingleOrDefault(p=>p is not null)
#endif
            );
    }
    public void VerifyStillCurrent(SurveyorSavePlan plan)
    {
        Owner();if(plan.CurrentRootFingerprint!=SurveyorSaveBytes.BundleHash(_currentRoot().EncodeFiles()))throw new InvalidOperationException("Actual original bundle changed since save preparation.");
        var captured=_participants.Values.Select(Capture).OfType<SurveyorSaveFileEdit>()
            .ToDictionary(edit=>edit.RelativeFile,StringComparer.Ordinal);
        if(plan.Contributions.Count!=captured.Count)throw new InvalidOperationException("Save owner set changed since preparation.");
        foreach(var expected in plan.Contributions)
        {
            if(!captured.TryGetValue(expected.RelativeFile,out var actual)||actual.Owner!=expected.Owner)
                throw new InvalidOperationException("Original save owner changed.");
            if(actual.OwnerRevision!=expected.OwnerRevision||actual.ResultSha256!=expected.ResultSha256||actual.BasedOnSha256!=expected.BasedOnSha256)throw new InvalidOperationException("Original editor data changed since save preparation: "+expected.RelativeFile);
        }
        if(plan.CurrentRootFingerprint!=SurveyorSaveBytes.BundleHash(_currentRoot().EncodeFiles()))throw new InvalidOperationException("Actual original bundle changed during final save validation.");
    }
}
