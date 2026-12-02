"""Admit root Windows scene ZIPs with the ordinary prepared route lifecycle."""

add("WindowsPreparedSceneArchives98.cs")

scene = "PreparedRuntimeScenes98.cs"
edit(scene, '''    public static bool TryQueueArchive(string state, string filename, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(filename);
        using var stream = File.OpenRead(filename);''', '''    public static bool TryQueueArchive(string state, string filename, CancellationToken cancellation)
        => TryQueueArchive(state, filename, cancellation, windowsPending: null);

    private static bool TryQueueArchive(string? state, string filename, CancellationToken cancellation, string? windowsPending)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(filename);
        var sharing = windowsPending is null ? FileShare.Read : FileShare.Read | FileShare.Delete;
        using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, sharing);''')

edit(scene, '''            return TryQueueMembers(state, manifest, member => entries.GetValueOrDefault(member)?.Open(), entries.Keys, cancellation);''', '''            bool queued = TryQueueMembers(state, manifest, member => entries.GetValueOrDefault(member)?.Open(),
                entries.Keys, cancellation, windowsPending);
            if (queued && windowsPending is not null)
            {
                string original = Member(windowsPending, WindowsOriginal98);
                Directory.CreateDirectory(original);
                stream.Position = 0;
                string digest = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                PublishSelector98(Member(windowsPending, WindowsOriginalDigest98), digest);
                File.Move(filename, Path.Combine(original, Path.GetFileName(filename)));
            }
            return queued;''')

edit(scene, '''    private static bool TryQueueMembers(string state, Stream receipt, Func<string, Stream?> openMember,
        IReadOnlyCollection<string>? archiveMembers, CancellationToken cancellation)''', '''    private static bool TryQueueMembers(string? state, Stream receipt, Func<string, Stream?> openMember,
        IReadOnlyCollection<string>? archiveMembers, CancellationToken cancellation, string? windowsPending = null)''')

edit(scene, '''        string target = Path.Combine(inbox, ".queued", digest);''', '''        string target = windowsPending ?? Path.Combine(inbox, ".queued", digest);''')

edit(scene, '''        cancellation.ThrowIfCancellationRequested();
        using var gate = OpenStartupLock98(Store98(state), cancellation);''', '''        cancellation.ThrowIfCancellationRequested();
        if (windowsPending is not null) return true;
        using var gate = OpenStartupLock98(Store98(state), cancellation);''')

edit(scene, '''            string view = ResolveLocked(stock, inbox, store);''', '''            if (OperatingSystem.IsWindows()) ImportWindowsSceneArchives98(state, inbox);
            string view = ResolveLocked(stock, inbox, store);''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''                    if (!TryQueueArchive(state, source, CancellationToken.None))''', '''                    if (PreparedRuntimeScenes98.IsWindowsSceneArchive98(source)) continue;
                    if (!TryQueueArchive(state, source, CancellationToken.None))''')
