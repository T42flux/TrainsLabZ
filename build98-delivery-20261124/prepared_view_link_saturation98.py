"""Publish verified copies when Windows reaches the hardlink limit."""

edit('PreparedRuntimeScenes98.cs', '                if (!CrossVolumeLinkError(error)) loop.Break();',
     '                if (!CanUseCopyBank98(error)) loop.Break();')

edit('PreparedRuntimeScenes98.cs', r'''    private static bool CrossVolumeLinkError(int error) => error == (OperatingSystem.IsWindows() ? 17 : 18);''', r'''    private static bool CanUseCopyBank98(int error) =>
        error == (OperatingSystem.IsWindows() ? 17 : 18) || IsLinkSaturated98(error);

    private static bool IsLinkSaturated98(int error) => OperatingSystem.IsWindows() && error == 1142;''')

edit('PreparedRuntimeScenes98.cs', r'''        if (!CrossVolumeLinkError(error))
            throw new IOException("Failed to link prepared runtime asset: " + target, new Win32Exception(error));''', r'''        if (!CanUseCopyBank98(error))
            throw new IOException("Failed to link prepared runtime asset: " + target, new Win32Exception(error));''')

edit('PreparedRuntimeScenes98.cs', r'''        if (bankProof?.Contains(bank) == true)
        {
            LinkCheckedCopy98(target, bank);''', r'''        if (bankProof?.Contains(bank) == true)
        {
            LinkCheckedCopy98(target, bank, digest);''')

edit('PreparedRuntimeScenes98.cs', r'''            if (HashFile(bank) != digest) throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
            LinkCheckedCopy98(target, bank);''', r'''            if (HashFile(bank) != digest) throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
            LinkCheckedCopy98(target, bank, digest);''')

edit('PreparedRuntimeScenes98.cs', r'''            LinkCheckedCopy98(target, bank);
            if (bankProof is not null)''', r'''            LinkCheckedCopy98(target, bank, digest);
            if (bankProof is not null)''')

edit('PreparedRuntimeScenes98.cs', r'''    private static void LinkCheckedCopy98(string target, string bank)
    {
        if (!CreateLink(target, bank)) throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
    }''', r'''    private static void LinkCheckedCopy98(string target, string bank, string digest)
    {
        if (CreateLink(target, bank)) return;
        int error = Marshal.GetLastWin32Error();
        if (!IsLinkSaturated98(error))
            throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target, new Win32Exception(error));

        // This digest is already verified. Publish a separate checked file without retrying either saturated inode.
        string pending = Path.Combine(Path.GetDirectoryName(target)!, ".link-overflow-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.Copy(bank, pending);
            if (HashFile(pending) != digest)
                throw new InvalidDataException("Link-limited prepared asset differs from its verified source: " + target);
            File.Move(pending, target);
        }
        finally
        {
            if (File.Exists(pending))
            {
                var attributes = File.GetAttributes(pending);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(pending, attributes & ~FileAttributes.ReadOnly);
                File.Delete(pending);
            }
        }
    }''')
