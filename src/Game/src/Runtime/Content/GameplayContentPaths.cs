namespace TrainzLab.Runtime.Content;

/// <summary>Player metadata is data, not a Python/VM directory. The player never
/// searches research trees or requires an interpreter to locate this content.</summary>
public static class GameplayContentPaths
{
    public static string ResolveBridge(string assets,string packageRoot,string? configuredBridge=null)
    {
        string root=Path.GetFullPath(packageRoot);
        if(!string.IsNullOrWhiteSpace(configuredBridge))
        {
            string selected=Path.GetFullPath(Path.IsPathRooted(configuredBridge)
                ?configuredBridge:Path.Combine(root,configuredBridge));
            return RequireBridge(selected);
        }
        string assetRoot=Path.GetFullPath(assets);
        foreach(string candidate in new[]{Path.Combine(root,"gameplay","bridge"),
            Path.Combine(assetRoot,"backend","compiled-gameplay","bridge"),
            Path.Combine(assetRoot,"..","gameplay","bridge")})
            if(File.Exists(Path.Combine(candidate,"signal_configs.json")))return Path.GetFullPath(candidate);
        throw new FileNotFoundException("Player gameplay metadata is missing. Supply gameplay/bridge/signal_configs.json or TRAINZLAB_PLAYER_BRIDGE.");
    }

    private static string RequireBridge(string directory)
    {
        if(!File.Exists(Path.Combine(directory,"signal_configs.json")))
            throw new FileNotFoundException("Configured player gameplay metadata has no signal_configs.json.",directory);
        return directory;
    }
}
