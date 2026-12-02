"""Resolve existing owned Windows installation junctions before startup import."""

edit('Program.cs', '''    private static string ResolveAssetsDir(string? overridePath)
    {
        return RuntimePaths.Assets(overridePath);
    }''', '''    private static string ResolveAssetsDir(string? overridePath)
    {
        return AppLinkPolicy95.FromOwnerRoot(RuntimePaths.Assets(overridePath));
    }''')
