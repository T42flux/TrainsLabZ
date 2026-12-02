#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend22;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.LayerIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record SurveyorSavedContext22(SurveyorContent90 Content,ShellSession SourceSession);
    private static string SurveyorFileHash22(string path)
    {using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();}

    private SurveyorSavedContext22 ResolveSurveyorSavedContext22(string directory, bool? sessionScope = null,
        string? expectedManifest = null) =>
        ResolveSurveyorSavedContextWithCheckpoint98(directory, sessionScope, expectedManifest, highlandCheckpoint: false);

    private static SurveyorAuthoringDocument93 ApplyClassicSessionDraft98(
        SurveyorAuthoringDocument93 route, SurveyorAuthoringDocument93 draft) => route with
    {
        ClassicLocalSessionId98 = draft.ClassicLocalSessionId98,
        SessionProperties = draft.SessionProperties,
        Rules = draft.Rules,
        RuleGraph = draft.Rules.Length == 0 ? null : draft.RuleGraph,
        MessagePopupText98 = draft.Rules.Length == 0 ? null : draft.MessagePopupText98
    };

    private SurveyorSavedContext22 ResolveSurveyorSavedContextWithCheckpoint98(string directory, bool? sessionScope,
        string? expectedManifest, bool highlandCheckpoint, string? expectedClassicMap = null, string? expectedClassicSession = null,
        SurveyorAuthoringDocument93? newClassicSession98 = null)
    {
        string nativeDirectory93=Path.GetFullPath(directory);
        SurveyorAuthoringDocument93? authoring93=null;
        SurveyorRecoveryMetadata93? recovery93=null;
        if(expectedManifest is not null || SurveyorAuthoringStore93.IsEnvelope(directory))
        {
            (authoring93,nativeDirectory93)=SurveyorAuthoringStore93.OpenEnvelope98(directory, expectedManifest);
            if(File.Exists(Path.Combine(directory,SurveyorAutosave93.MetadataFile)))
            {
                recovery93=SurveyorAutosave93.ReadMetadata(directory);
                recovery93.Context.Require(authoring93);
            }
        }
        bool routeOnly98=authoring93 is not null && !File.Exists(Path.Combine(nativeDirectory93,"session","profile.dat"));
        if (newClassicSession98 is { } draft)
        {
            var classic = expectedClassicMap is null ? null : TryClassicRouteEditor98(expectedClassicMap);
            if (expectedManifest is null || sessionScope != true || highlandCheckpoint || expectedClassicSession is not null ||
                recovery93 is not null || !routeOnly98 || classic is null ||
                authoring93 is not { ClassicLocalSessionId98: null } route || !classic.Matches(route) ||
                draft.ClassicLocalSessionId98 is null || !classic.Matches(draft))
                throw new InvalidDataException("A new Classic session needs its exact saved map-only checkpoint and local draft.");
            authoring93 = ApplyClassicSessionDraft98(route, draft);
        }
        string? localSession = authoring93?.ClassicLocalSessionId98;
        if (localSession is not null) ClassicLocalSession98.RequireId(localSession);
        if (expectedClassicSession is not null && (expectedManifest is null || expectedClassicMap is null ||
                localSession != expectedClassicSession || !routeOnly98 || sessionScope != true))
            throw new InvalidDataException("The local session locator points to a different editor document.");
        if (highlandCheckpoint)
        {
            if (expectedManifest is null || sessionScope is not bool highlandScope || recovery93 is not null ||
                !HighlandEditorCheckpoint98.Matches(authoring93, highlandScope))
                throw new InvalidDataException("The Highland editor checkpoint identifies a different editor document.");
        }
        else if (expectedManifest is not null &&
            (recovery93 is not null || (sessionScope == true && expectedClassicSession is null && newClassicSession98 is null
                ? !NorthbayFirstSaveEditor98.Matches(authoring93)
                : !routeOnly98)))
            throw new InvalidDataException("The editor locator points to a different editor document.");
        var loaded=SurveyorEditorContent.LoadBundle(nativeDirectory93,routeOnly98);var files=loaded.Bundle.EncodeFiles();
        if(!files.TryGetValue(SurveyorBoardConstruction22.RelativeFile,out var dependency))
            throw new InvalidDataException("Saved editor handoff has no actual board-construction provenance; it is not a packaged-original entry.");
        // An open editor can compare donors against its verified context
        // and share them while resolving its own save. Other contexts use the
        // standalone decoder and are verified by their new ground owner.
        SurveyorBoardConstruction22 construction;
        try
        {
            construction = _surveyorEditor90 is { HasFault: false } editor && _surveyorSceneSession90?.RouteId == NativeRouteContent111.Rosworth
                ? editor.DecodeCurrentBoardCompanion97f11(dependency, files) : SurveyorBoardConstruction22.Decode(dependency, files);
        }
        catch (InvalidDataException)
        {
            construction = SurveyorBoardConstruction22.Decode(dependency, files);
        }
        // This is a PORT source-dependency identity, not a native KUID or assetdb
        // key. The original selected profile identity and original source hash
        // remain explicit even after real SaveAs creates new native identities.
        string[] context=construction.CanonicalContext22.CanonicalContext.Split('@');
        if(context.Length!=3||context[2].Length!=64||context[2].Any(c=>!Uri.IsHexDigit(c)))
            throw new InvalidDataException("Saved handoff does not identify its exact original map/profile source context; no context is guessed.");
        if (highlandCheckpoint && (context[0] != HighlandProfile4Placement98.Map ||
            context[1] != HighlandProfile4Placement98.ProfileKuid || context[2] != HighlandProfile4Placement98.ProfileSha))
            throw new InvalidDataException("The Highland editor checkpoint identifies a different native route or profile.");
        var menu=_shellMenu??throw new InvalidOperationException("The actual source catalogue is not loaded.");
        if(!menu.Routes.Any(r=>r.Id==context[0]))throw new InvalidDataException("Saved canonical map context is not registered.");
        var candidates=menu.Sessions(context[0]).Where(s=>s.SourceIdentity==context[1]).ToArray();
        if (routeOnly98)
        {
            var classic = TryClassicRouteEditor98(context[0]);
            if (classic is null || !classic.Matches(authoring93) || context[1] != ClassicRouteEditorSource98.Context ||
                context[2] != classic.EvidenceSha || (sessionScope is bool scopeRequested && scopeRequested != (localSession is not null)) ||
                (expectedClassicMap is not null && expectedClassicMap != classic.Map))
                throw new InvalidDataException("Saved map-only context differs from its route and working layers.");
            candidates = [classic.Create()];
        }
        if (candidates.Length == 0 && PackagedFreshSession98(context[0]) is { } fresh && fresh.SourceIdentity == context[1])
            candidates = [fresh];
        if (candidates.Length == 0 && context[0] == NativeRouteContent111.Rosworth &&
            RosworthEditorSession97f11() is { } legacy && legacy.SourceIdentity == context[1])
            candidates = [legacy];
        if(candidates.Length!=1)throw new InvalidDataException("Saved canonical profile source is absent or ambiguous.");
        var session=candidates[0];var original=ReadSurveyorContent90(session,true);
        if(SurveyorFileHash22(original.SceneProfile)!=context[2]||SurveyorFileHash22(original.SceneTrack)!=construction.CanonicalContext22.OriginalTrkSha256||
            SurveyorFileHash22(original.SceneGround)!=construction.CanonicalContext22.OriginalGndSha256)
            throw new InvalidDataException("Saved construction dependency does not match the pinned original source context.");
        byte[] sourceProfile=routeOnly98 ? Array.Empty<byte>() : File.ReadAllBytes(original.SceneProfile);
        byte[] desiredProfile=routeOnly98 ? authoring93?.TrainAuthoring93?.LocalSessionTrainBank98 ?? [] : files["session/profile.dat"];
        bool highland = HighlandProfile4Session98.Matches(session.RouteId, session.AuthoredProfileId ?? "");
        bool northbayFirstSave98 = NorthbayFirstSaveEditor98.Matches(session);
        if (northbayFirstSave98)
        {
            NorthbayFirstSaveEditor98.RequireDat(sourceProfile);
            NorthbayFirstSaveEditor98.RequireDat(desiredProfile);
            if (sessionScope == false || !NorthbayFirstSaveEditor98.Matches(authoring93) ||
                authoring93!.TrainAuthoring93 is not null)
                throw new InvalidDataException("The original Northbay first save belongs to its exact session editor.");
            var northbay = NorthbayFirstSaveEditor98.ReadSource(UserSessionSourceCoordinator93.StateRoot(_options.StateDir),
                Path.Combine(original.SceneAssetsRoot, "maps", session.RouteId, NorthbayFirstSaveEditor98.Ledger));
            northbay.Vertices.RequireReadback(files, authoring93!.ProfileJunctions98);
        }
        else if (files.Keys.Any(NorthbayFirstSaveVertices98.IsMember))
            throw new InvalidDataException("Northbay VTX2 banks belong to its exact original first-save editor.");
        var profilePoints98=authoring93?.ProfileJunctions98;
        if (profilePoints98 is { Length: >0 })
            NativeProfileJunctions98.RequireStockOwners(File.ReadAllBytes(original.SceneObs),files["route/mapfile.obs"],profilePoints98);
        NativeEditorTrainHydration93? authoredTrains93=null;
        if (highland)
        {
            var originalProfileCohort = new Dictionary<string,byte[]>(StringComparer.Ordinal)
            {
                ["route/mapfile.trk"] = File.ReadAllBytes(original.SceneTrack),
                ["session/profile.dat"] = sourceProfile,
                ["route/mapfile.lyr"] = File.ReadAllBytes(Path.Combine(original.Bundle,"route","mapfile.lyr")),
                ["session/profile.lyr"] = File.ReadAllBytes(Path.Combine(original.Bundle,"session","profile.lyr")),
            };
            if (!SurveyorHighlandProfileRetention98.Preserve(originalProfileCohort, files) ||
                authoring93 is null || authoring93.TrainAuthoring93 is not null || profilePoints98 is { Length: > 0 })
                throw new InvalidDataException("Highland reopen requires the original profile4 banks and scoped authoring document.");
        }
        else if(authoring93?.TrainAuthoring93 is{}trainReceipt93)
            authoredTrains93=new(File.ReadAllBytes(Path.Combine(original.Bundle,"route","mapfile.trc")),sourceProfile,trainReceipt93,files["route/mapfile.trc"],desiredProfile,LocalClass47Stock98.Installed(original.SceneAssetsRoot,session.RouteId,
                UserSessionSourceCoordinator93.StateRoot(_options.StateDir)),profilePoints98,routeOnly98,localSession is not null);
        else
        {
            if (routeOnly98 && !files["route/mapfile.trc"].AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(original.Bundle,"route","mapfile.trc"))))
                throw new InvalidDataException("Saved map-only trains need their original construction proof.");
            var sourceTrains=new SurveyorProfileTrains20(sourceProfile,routeOnly98);
            sourceTrains.RequireRetirementAuthority();
            sourceTrains.ValidateSave(sourceProfile, northbayFirstSave98 ? desiredProfile :
                NativeProfileJunctions98.RequireAndStrip(sourceProfile,desiredProfile,profilePoints98));
        }
        _=new SurveyorTrackBanks20(files["route/mapfile.trk"],files["session/profile.trk"]);
        bool scope=localSession is not null || northbayFirstSave98 || (!routeOnly98 && (sessionScope??_surveyorCurrentContent90?.SessionScope??false));
        var layers=new SurveyorLayerDocument(files["route/mapfile.lyr"],files["session/profile.lyr"]);var rows=layers.Rows(scope?2:1);
        byte layer=(rows.FirstOrDefault(l=>(layers.EffectiveFlags(l.Slot)&6)==0)??rows.FirstOrDefault())?.Slot
            ??throw new InvalidOperationException("The saved native bank has no actual layer; the current editor has not been discarded.");
        var content=original with{Bundle=Path.GetFullPath(nativeDirectory93),SessionScope=scope,Layer=layer,VerifiedPackagedOriginal22=null,Authoring93=authoring93,AuthoringEnvelope93=authoring93 is null?null:Path.GetFullPath(directory),Recovery93=recovery93,OriginalBundle28=original.OriginalBundle28??original.Bundle,HighlandCheckpoint98=highlandCheckpoint,ClassicLocalSessionId98=localSession};
        if (newClassicSession98 is not null)
            content = content with { ClassicSessionDraftBaseManifest98 = expectedManifest };
        bool sameContext=_surveyorSceneSession90 is{}active&&active.RouteId==session.RouteId&&active.SourceIdentity==session.SourceIdentity;
        if(sameContext&&_scene is{}scene&&_surveyorResources90 is{}resources)
        {
            byte[] actualSceneObs28=File.ReadAllBytes(content.SceneObs);
            byte[] sceneTrack = File.ReadAllBytes(content.SceneTrack);
            var bridgeSplitProof = SurveyorTrackGraph20.BridgeJunctionSplitDirectionProof98(sceneTrack, files["route/mapfile.trk"]);
            var retiredPlainSpan = SurveyorTrackGraph20.PlainSpliceRetirementProof98(sceneTrack, files["route/mapfile.trk"]);
            var sceneIds28=new SurveyorNativeRecords(actualSceneObs28,0,9).Records.Select(r=>r.Id).ToHashSet();
            bool addedJunction28=new SurveyorNativeRecords(files["route/mapfile.obs"],0,9).Records.Any(r=>r.Tag==0x6a6e4f62&&!sceneIds28.Contains(r.Id));
            byte[] originalProfileObs98 = File.ReadAllBytes(Path.Combine(original.Bundle,"session","profile.obs"));
            var originalProfileIds28=new SurveyorNativeRecords(originalProfileObs98,0,9).Records.Select(r=>r.Id).ToHashSet();
            addedJunction28|=new SurveyorNativeRecords(files["session/profile.obs"],0,9).Records.Any(r=>r.Tag==0x6a6e4f62&&!originalProfileIds28.Contains(r.Id));
            bool junctionValidationActive28=true;
            try
            {
                if(addedJunction28||_surveyorEditor90?.HasJunctionFactory27==true)
                {
                var actualProvider28=SurveyorJunctionResource27.Load(files["route/config.chump"],content.Resources,content.Assembly,scene.Assets.Meshes,
                    ()=>junctionValidationActive28&&ReferenceEquals(_scene,scene)&&_sim is null&&_gslHost is null&&_nativeSession is null);
                SurveyorJunctionColdValidation28.Validate(files["route/mapfile.obs"],files["session/profile.obs"],actualSceneObs28,originalProfileObs98,resources,actualProvider28,bridgeSplitProof,retiredPlainSpan,authoring93?.StockJunctionRetirements98,authoring93?.StockJunctionMoves98);
                }
                else
                {
                    using var route = new SurveyorS1Source(files["route/mapfile.obs"],resources);
                    using var profile = new SurveyorS1Source(files["session/profile.obs"],resources);
                    route.AdmitReopenedSpliceJunctions98(actualSceneObs28, retiredPlainSpan);
                    profile.AdmitReopenedSpliceJunctions98(originalProfileObs98, retiredPlainSpan);
                    SurveyorJunctionColdValidation28.AdmitDirectStockRetirements98(route,profile,actualSceneObs28,
                        originalProfileObs98,authoring93?.StockJunctionRetirements98);
                    SurveyorJunctionColdValidation28.AdmitDirectStockMoves98(route,profile,actualSceneObs28,
                        originalProfileObs98,authoring93?.StockJunctionMoves98);
                    SurveyorS1Source.ValidateLayerMergeObsReference98(route, profile, actualSceneObs28, originalProfileObs98, bridgeSplitProof);
                }
            }
            finally{junctionValidationActive28=false;}
            if (highland)
            {
                var source = scene.Assets.AuthoredRoute ?? throw new InvalidDataException("Highland reopen is missing its authored rail graph.");
                var profile = scene.Assets.AuthoredSession ?? throw new InvalidDataException("Highland reopen is missing its authored profile.");
                byte[] entry = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(profile.PlacementPath,
                    64 * 1024, HighlandProfile4Placement98.EntrySha);
                _ = new SurveyorHighlandRoster98(source, desiredProfile, entry, files["session/profile.lyr"],
                    new SurveyorAuthoring93(authoring93!, allowRoute: !scope, allowSession: scope));
            }
            else if(authoredTrains93 is not null)authoredTrains93.RequireNative(files["route/mapfile.trc"],desiredProfile);
            else if (!routeOnly98) _=SurveyorTrainVisibility90.BindSourceFrames90(scene.Assets,sourceProfile,desiredProfile);
            // Validate every used actual donor against the live original CPU
            // context before asking this editor to discard. Other contexts are
            // independently validated by the new owner during actual loading.
            if (_surveyorEditor90 is { } liveEditor)
            {
                construction = liveEditor.DecodeCurrentBoardCompanion97f11(dependency, files);
                liveEditor.ValidateBoardReopen97f11(construction, files["route/mapfile.gnd"]);
            }
            else
                _=new SurveyorBoardSource22(construction.CanonicalContext22.CanonicalContext,File.ReadAllBytes(content.SceneTrack),
                    new SurveyorNativeGround(File.ReadAllBytes(content.SceneGround)),scene.Assets.Terrain,
                    SurveyorBoardConstruction22.NativeFiles(files),dependency,null);
        }
        return new(content,session);
    }
}
#endif
