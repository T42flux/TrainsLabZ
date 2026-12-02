"""Keep pending native profiles independent of authored session registry ownership."""

edit("PartitionedNativeProfileImports98.cs", '''    private static string LocalStore(string state) => Path.Combine(PlayerDataLayout98.UserSessions(state), "partitioned-native");''', '''    internal const string StoreDirectory98 = "partitioned-native";

    private static string LocalStore(string state) => Path.Combine(PlayerDataLayout98.UserSessions(state), StoreDirectory98);''')

edit("UserSessionRegistry93.cs", '''    private void RequireOwnership(bool create)
    {
        NoLinks(Root);string marker=Path.Combine(Root,"registry93.json");
        if(!File.Exists(marker)&&create)
        {
            if(Directory.Exists(Root)&&Directory.EnumerateFileSystemEntries(Root).Any()&&!File.Exists(marker))''', '''    private string OwnershipMarker98 => Path.Combine(Root, "registry93.json");

    private bool HasRegistryEntries98()
    {
        if (!Directory.Exists(Root)) return false;
        NoLinks(Root);
        foreach (string entry in Directory.EnumerateFileSystemEntries(Root))
        {
            if (Path.GetFileName(entry) != PartitionedNativeProfileImports98.StoreDirectory98 ||
                !Directory.Exists(entry)) return true;
            NoLinks(entry);
        }
        return false;
    }

    private void RequireOwnership(bool create)
    {
        NoLinks(Root);string marker=OwnershipMarker98;
        if(!File.Exists(marker)&&create)
        {
            if(HasRegistryEntries98()&&!File.Exists(marker))''')

edit("UserSessionRegistry93.cs", '''        if(!Directory.Exists(Root))return Array.Empty<string>();RequireOwnership(false);''', '''        if (!File.Exists(OwnershipMarker98) && !HasRegistryEntries98() && !File.Exists(OwnershipMarker98))
            return Array.Empty<string>();
        RequireOwnership(false);''')
