namespace TrainzLab.Engine;

/// <summary>Fourth-route source catalogs are separate immutable content domains.
/// Existing routes retain their original global fingerprints and save identities.
/// A missing Black Forest source file fails normally; no older route is substituted.</summary>
public static class NativeRouteContent111
{
    public const string BlackForest="black-forest";
    public const string Rosworth="rosworth-vale-sp2";
    public static string SignalFile(string map)=>RouteCatalogues98.DeclaredFile(map,"signalAdmission")??StockSignalFile(map);
    private static string StockSignalFile(string map)=>map==HighlandCompoundDriver98.Map?HighlandSignalRegistry98.File:map==NorthbayFreeDrive98.MapId?NorthbayBufferSignals98.FileName:map==NewRoute97f1?"default-signal-admission83-new-route.json":map==Rosworth?"default-signal-admission83-rosworth.json":map==BlackForest?"default-signal-admission83-black-forest.json":"default-signal-admission83-v2.json";
    public static string SignalHash(string map)=>RouteCatalogues98.DeclaredSha(map,"signalAdmission")??StockSignalHash(map);
    private static string StockSignalHash(string map)=>map==HighlandCompoundDriver98.Map?HighlandSignalRegistry98.Sha:map==NorthbayFreeDrive98.MapId?NorthbayBufferSignals98.ManifestSha256:map==NewRoute97f1?"c2f1cb6a367a36d9ffd9bc1d09e789ab81de149c4a984535803a075ab7810367":map==Rosworth?"5a4ccd3ca8f1678617fc22d753de833c2b017c4eb2966b3f049ef96db64146ba":map==BlackForest?"06b17ba00f72515f05b29c013c83833e4021df15941a1741eba23db98a15c325":NativeDefaultSignalBindings83.ManifestSha256;
    public static string DirectionFile(string map)=>RouteCatalogues98.DeclaredFile(map,"trackDirection")??StockDirectionFile(map);
    private static string StockDirectionFile(string map)=>map==NewRoute97f1?"track-direction-assets-new-route.json":map==Rosworth?"track-direction-assets-rosworth.json":map==BlackForest?"track-direction-assets-black-forest.json":"track-direction-assets-v1.json";
    public static string DirectionHash(string map)=>RouteCatalogues98.DeclaredSha(map,"trackDirection")??StockDirectionHash(map);
    private static string StockDirectionHash(string map)=>map==NewRoute97f1?"5078aedfbef857db90258b2fb34711793d5dd1346795d640b6a6a6d9ae14c248":map==Rosworth?"c5e65337000f43d50c399b767cfd26be2b7a204c7a9e76965c44bc2becd2d514":map==BlackForest?"329b2ea85c961c4f355d96efb58e501c189af3879c2938b0181afd3f406cfdd8":NativeTrackNavigationInputs.CatalogueSha256;
    public const string NewRoute97f1="new-route";
    internal static string FreshSessionId98(string map) => "fresh-session-" + map;
    internal static bool IsFreshSession98(string map, string? profile) =>
        profile == FreshSessionId98(map) && map.Length != 0 &&
        map.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
    internal const string FreshSessionDescriptor98 = "surveyor/create-session.json";
    internal const string FreshSessionPlacementIndex98 = "surveyor/create-session-placement-index.json";

    internal static string EditorDescriptor97f11(string map, string? profile = null) =>
        IsFreshSession98(map, profile) ? FreshSessionDescriptor98 :
        map == Rosworth ? "surveyor/surveyor-content.json" : "surveyor-content.json";

    internal static string SessionFile(string map, string? profile) =>
        IsFreshSession98(map, profile) ? "compiled-sessions-create-" + map + ".json" : SessionFile(map);
    internal static bool IsCanonicalRosworthTrailer97f11(string route, ReadOnlySpan<byte> track, string sceneHash)
    {
        if (route != NativeRouteContent111.Rosworth || track.Length < 24) return false;
        // The legacy normalized source stops just after the declared trailer
        // length in the second bank. Only the original empty v5 trailer may
        // be appended, and every remaining byte must hash to the scene source.
        ReadOnlySpan<byte> trailer = [0xff, 0xff, 0xff, 0xff, 0x10, 0, 0, 0,
            0xeb, 0xce, 0xed, 0xfe, 5, 0, 0, 0, 2, 0, 0, 0, 0xff, 0xff, 0xff, 0xff];
        if (!track.EndsWith(trailer)) return false;
        string digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(track[..^16]));
        return digest.Equals(sceneHash, StringComparison.OrdinalIgnoreCase);
    }

    internal static string EditorPlacementIndex97f11(string map, string? profile) =>
        IsFreshSession98(map, profile) ? "maps/" + map + "/" + FreshSessionPlacementIndex98 : EditorPlacementIndex97f11(map);

    internal static string EditorPlacementIndex97f11(string map) => map == Rosworth
        ? "maps/rosworth-vale-sp2/surveyor/default-session/index.json" : "catalog/authored_session_placements.json";

    internal static string AuthoredPlacementPath98(string assets, string map, string? profile = null) =>
        (!IsFreshSession98(map, profile) ? RouteCatalogues98.AuthoredProfiles98(assets, map)?.Placements : null) ??
        System.IO.Path.Combine(assets, EditorPlacementIndex97f11(map, profile));

    internal static string AuthoredProgramPath98(string assets, string map, string? profile = null) =>
        (!IsFreshSession98(map, profile) ? RouteCatalogues98.AuthoredProfiles98(assets, map)?.Programs : null) ??
        System.IO.Path.Combine(assets, "catalog", "m5", SessionFile(map, profile));
    public static string SessionFile(string map)=>map==BlackForest?"compiled-sessions-black-forest.json":map==NewRoute97f1?"compiled-sessions-new-route.json":
        map==Rosworth?"compiled-sessions-rosworth-editor.json":"compiled-sessions.json";
    public static string CommodityFile(string map)=>RouteCatalogues98.DeclaredFile(map,"commodityProducts")??StockCommodityFile(map);
    private static string StockCommodityFile(string map)=>map==HighlandCompoundDriver98.Map?HighlandCompoundDriver98.CommodityFile:map==NewRoute97f1?"commodity78_route_products-new-route.json":map==Rosworth?"commodity78_route_products-rosworth.json":map==BlackForest?"commodity78_route_products-black-forest.json":"commodity78_route_products.json";
    public static string IndustryAttachmentFile922(string map,bool portals)=>RouteCatalogues98.DeclaredFile(map,portals?"portalAttachments":"industryAttachments")??StockIndustryAttachmentFile922(map,portals);
    private static string StockIndustryAttachmentFile922(string map,bool portals)=>map==HighlandCompoundDriver98.Map&&!portals?HighlandCompoundDriver98.AttachmentFile:map==Rosworth&&!portals?"industry-attachments83-rosworth-r2.json":portals?"portal-attachments83.json":"industry-attachments83.json";
    public static string IndustryAttachmentHash922(string map,bool portals)=>RouteCatalogues98.DeclaredSha(map,portals?"portalAttachments":"industryAttachments")??StockIndustryAttachmentHash922(map,portals);
    private static string StockIndustryAttachmentHash922(string map,bool portals)=>map==HighlandCompoundDriver98.Map&&!portals?HighlandCompoundDriver98.AttachmentSha:map==Rosworth&&!portals?"23e08fd2a0142efcfd17d085155f40edaf4699abc6b5b56de39cbfc3002f6776":portals?"ff483a61b0dcd12154b9c30001c7c5e2fbb3dd161c9823add51ef1b9e41fb945":"665992ceafca56575710e65b0b1b6015d70d5a6bfa176f69cd4b26ecf7d7073f";
    public static string SceneryFile(string map)=>RouteCatalogues98.DeclaredFile(map,"scenerySounds")??StockSceneryFile(map);
    private static string StockSceneryFile(string map)=>map==NewRoute97f1?"catalog-new-route.json":map==Rosworth?"catalog-rosworth.json":map==BlackForest?"catalog-black-forest.json":map==NorthbayFreeDrive98.MapId?"catalog-northbay.json":
        map==HighlandProfile4Placement98.Map?TrainzLab.Assets.HighlandStaticExpansion98.SoundCatalogue:"catalog.json";
    public static string LightingFile(string map)=>RouteCatalogues98.DeclaredFile(map,"lighting")??StockLightingFile(map);
    private static string StockLightingFile(string map)=>map==Rosworth?"catalog-rosworth.json":map==BlackForest?"catalog-black-forest.json":"catalog.json";
    public static string TrackTriggerFile(string map)=>RouteCatalogues98.DeclaredFile(map,"trackTriggerRanges")??"track-trigger-ranges83.json";
    public static string JunctionTriggerFile(string map)=>RouteCatalogues98.DeclaredFile(map,"junctionTriggerRanges")??"junction-trigger-ranges83.json";
    public static string LightingProfilesFile(string map)=>RouteCatalogues98.DeclaredFile(map,"lightingProfiles")??StockLightingProfilesFile(map);
    private static string StockLightingProfilesFile(string map)=>map==Rosworth?"profiles-rosworth-v2.json":map==BlackForest?"profiles-black-forest-v2.json":"profiles-v2.json";
    // Original3639b0 preserves this later source actor but clears its occupied
    // knot attachment and primary window. Source tables are fingerprinted by
    // NativeMapNameSource before this initialization projection is consumed.
    public static bool DetachedJunction(string map,int recordOffset)=>map==BlackForest&&recordOffset==260805||map==Rosworth&&recordOffset==39246;
    // Original builtin editor world is a separate, explicitly pinned corpus;
    // the normal local-clone and all other route hashes remain unchanged.
    public static (string File,string Sha256) SignalSource(string map,string mapDirectory)
    {
        RouteCatalogues98.EnsureRegistered(mapDirectory);
        if (RouteCatalogues98.DeclaredSource(map,"signalAdmission") is { } declaredSignals) return declaredSignals;
        if (map == HighlandCompoundDriver98.Map) return HighlandSignalRegistry98.Source(mapDirectory);
        if (map == NorthbayFreeDrive98.MapId) return NorthbayBufferSignals98.Source(mapDirectory);
        if(map=="british-midlands"&&System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(mapDirectory))==map&&
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.IO.File.ReadAllBytes(System.IO.Path.Combine(mapDirectory,"source_scenery.json")))).Equals(
                "868f246feac2b27d35e8c93e875fa180cb5ff06696edb3ec3891d8d683bea4a2",StringComparison.OrdinalIgnoreCase))
        {
            (string File,string Sha)[] originalContext=[
                ("authored_route.json","1d4a9483377714f1c17d50c48a8a9f10632140c89ba78126e7cb1e7ccf30d05d"),
                ("authored_route.trk","b3931ad16f2eb81be266d70e87a4e78ac34dad52436ea3777b6f954db2247d0c"),
                ("surveyor-content.json","93b79febde01fd701e943bc3c18824a3fc2c93798d1842c6062bb08c892c72b0"),
                ("surveyor/scene/mapfile.obs","929b1dff67ed8f627b13f24c5b3d06f861be4f45d4731270c04d593db756ae3f"),
                ("surveyor/scene/mapfile.gnd","ae1ced1b3f48be1cd7a70cadba0bac9894290046881e37636f8f042e3f7dee59"),
                ("surveyor/scene/mapfile.trk","b3931ad16f2eb81be266d70e87a4e78ac34dad52436ea3777b6f954db2247d0c")];
            foreach(var pin in originalContext)
                if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.IO.File.ReadAllBytes(System.IO.Path.Combine(mapDirectory,pin.File)))).Equals(pin.Sha,StringComparison.OrdinalIgnoreCase))
                    throw new System.IO.InvalidDataException("Builtin Signal source context differs: "+pin.File);
            return("default-signal-admission83-british-builtin.json","d9d910927bf43b7a243346f0a898b050ff21a788677fff388309ad0ea1089a36");
        }
        return(SignalFile(map),SignalHash(map));
    }

    public static (string File,string Sha256) DirectionSource(string map,string mapDirectory)
    {
        RouteCatalogues98.EnsureRegistered(mapDirectory);
        if (RouteCatalogues98.DeclaredSource(map,"trackDirection") is { } declaredDirections) return declaredDirections;
        if (map == ClassicTrackNavigation98.OlderHighlandMap)
            return (ClassicTrackNavigation98.OlderHighlandFile, ClassicTrackNavigation98.OlderHighlandSha);
        if (map == HighlandProfile4Placement98.Map)
            return (HighlandTrackNavigation98.File, HighlandTrackNavigation98.Sha256);
        // Reuse the strict original builtin context classifier, including its
        // raw-native and inner-descriptor pins. Never infer from a folder prefix.
        var source=SignalSource(map,mapDirectory);
        if (map == NorthbayFreeDrive98.MapId)
            return (NorthbayTrackNavigation98.FileName, NorthbayTrackNavigation98.ManifestSha256);
        return source.File=="default-signal-admission83-british-builtin.json"
            ?("track-direction-assets-british-builtin.json","316ab3e70d5bb0345ed5a9ac4e1a499271861077e0f086b1eb738ee109092a65"):(DirectionFile(map),DirectionHash(map));
    }

}
