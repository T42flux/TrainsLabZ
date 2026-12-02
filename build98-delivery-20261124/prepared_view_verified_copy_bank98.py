"""Verify each newly copied Windows blob once and hold a bounded reuse proof."""

edit('PreparedRuntimeScenes98.cs', r'''    {
        if (workers == 1)
        {
            foreach (var (source, target) in pairs) LinkOrCopy(source, target, store);
''', r'''    {
        using var bankProof = OperatingSystem.IsWindows() ? new VerifiedCopyBank98() : null;
        if (workers == 1)
        {
            foreach (var (source, target) in pairs) LinkOrCopyCore98(source, target, store, bankProof);
''')

edit('PreparedRuntimeScenes98.cs', r'''                CompleteFailedLink(links[index].Source, links[index].Target, store, reason);''',
    r'''                CompleteFailedLink(links[index].Source, links[index].Target, store, reason, bankProof);''')

edit('PreparedRuntimeScenes98.cs', r'''    private static void LinkOrCopy(string source, string target, string store)
    {
        if (!CreateLink(target, source))
            CompleteFailedLink(source, target, store, Marshal.GetLastWin32Error());
    }

    private static void CompleteFailedLink(string source, string target, string store, int error)
''', r'''    private static void LinkOrCopy(string source, string target, string store) =>
        LinkOrCopyCore98(source, target, store, null);

    private static void LinkOrCopyCore98(string source, string target, string store, VerifiedCopyBank98? bankProof)
    {
        if (!CreateLink(target, source))
            CompleteFailedLink(source, target, store, Marshal.GetLastWin32Error(), bankProof);
    }

    private static void CompleteFailedLink(string source, string target, string store, int error, VerifiedCopyBank98? bankProof)
''')

edit('PreparedRuntimeScenes98.cs', r'''        UserSessionRegistry93.NoLinks(bank);
        if (!File.Exists(bank))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(bank)!);
            string pending = bank + ".pending-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, pending);
                if (HashFile(pending) != digest) throw new InvalidDataException("Stock source changed during view assembly.");
                File.Move(pending, bank);
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }
        if (HashFile(bank) != digest || !CreateLink(target, bank))
            throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
    }
''', r'''        UserSessionRegistry93.NoLinks(bank);
        if (bankProof?.Contains(bank) == true)
        {
            LinkCheckedCopy98(target, bank);
            return;
        }
        if (!File.Exists(bank))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(bank)!);
            string pending = bank + ".pending-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, pending);
                if (OperatingSystem.IsWindows())
                {
                    // Keep the exact verified file open and deny writes during the atomic rename.
                    UserSessionRegistry93.NoLinks(pending);
                    using var verified = File.Open(pending, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                    if (HashStream98(verified) != digest) throw new InvalidDataException("Stock source changed during view assembly.");
                    File.Move(pending, bank);
                    VerifyBankAndLink98(target, bank, digest, bankProof, verified);
                    return;
                }
                if (HashFile(pending) != digest) throw new InvalidDataException("Stock source changed during view assembly.");
                File.Move(pending, bank);
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }

        if (OperatingSystem.IsWindows()) VerifyBankAndLink98(target, bank, digest, bankProof, null);
        else
        {
            if (HashFile(bank) != digest) throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
            LinkCheckedCopy98(target, bank);
        }
    }

    private static void VerifyBankAndLink98(string target, string bank, string digest, VerifiedCopyBank98? bankProof,
        FileStream? verifiedPending)
    {
        UserSessionRegistry93.NoLinks(bank);
        FileStream? handle = File.OpenRead(bank);
        try
        {
            // Hash the published bank unless both simultaneously open handles prove it is the file just checked.
            if ((verifiedPending is null || !SameCopyIdentity98(verifiedPending, handle)) && HashStream98(handle) != digest)
                throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
            LinkCheckedCopy98(target, bank);
            if (bankProof is not null)
            {
                bankProof.Hold(bank, handle);
                handle = null;
            }
        }
        finally { handle?.Dispose(); }
    }

    private static void LinkCheckedCopy98(string target, string bank)
    {
        if (!CreateLink(target, bank)) throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
    }

    private sealed class VerifiedCopyBank98 : IDisposable
    {
        private const int MaxHandles = 32;
        private readonly Dictionary<string, FileStream> handles = new(StringComparer.Ordinal);
        private readonly Queue<string> order = new();

        // FileShare.Read protects both the bank name and its bytes for this link batch only.
        public bool Contains(string bank) => handles.ContainsKey(bank);

        public void Hold(string bank, FileStream handle)
        {
            if (handles.Count == MaxHandles)
            {
                handles.Remove(order.Dequeue(), out var expired);
                expired!.Dispose();
            }
            handles.Add(bank, handle);
            order.Enqueue(bank);
        }

        public void Dispose()
        {
            foreach (var handle in handles.Values) handle.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CopyIdentity98
    {
        public ulong Volume;
        public ulong IdLow;
        public ulong IdHigh;
    }

    private static bool SameCopyIdentity98(FileStream first, FileStream second)
    {
        const int FileIdInfo = 18;
        int size = Marshal.SizeOf<CopyIdentity98>();
        return CopyIdentityForHandle98(first.SafeFileHandle, FileIdInfo, out var a, size) &&
            CopyIdentityForHandle98(second.SafeFileHandle, FileIdInfo, out var b, size) &&
            (a.IdLow != 0 || a.IdHigh != 0) && a.Volume == b.Volume && a.IdLow == b.IdLow && a.IdHigh == b.IdHigh;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CopyIdentityForHandle98(Microsoft.Win32.SafeHandles.SafeFileHandle file,
        int informationClass, out CopyIdentity98 identity, int size);
''')

edit('PreparedRuntimeScenes98.cs', r'''        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static string Hash(byte[] bytes)''', r'''        return HashStream98(stream);
    }

    private static string HashStream98(Stream stream) => Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();

    private static string Hash(byte[] bytes)''')
