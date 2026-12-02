"""Allow exact byte-equivalent native capture receipts to resolve the same durable profile."""

add("PartitionedNativeProfileImports98.CaptureAliases.cs")

edit('PartitionedNativeProfileImports98.cs', r'''public static class PartitionedNativeProfileImports98''',
    r'''public static partial class PartitionedNativeProfileImports98''')

edit('PartitionedNativeProfileImports98.cs', r'''        string installed = Path.Combine(LocalStore(state), digest);''',
    r'''        string local = LocalStore(state);
        if (TryReuseStoredAlias(local, digest, sidecars, cancellation)) return;
        string installed = Path.Combine(local, digest);''')

edit('PartitionedNativeProfileImports98.cs', r'''                if (profiles.Any(row => row.Identity == result.Identity))
                {
                    if (profiles.Any(row => row.Identity == result.Identity && row.Digest == digest)) return;
                    throw new InvalidDataException("A different native source already owns profile " + result.Identity);
                }''',
    r'''                int priorIndex = profiles.FindIndex(row => row.Identity == result.Identity);
                if (priorIndex >= 0)
                {
                    var prior = profiles[priorIndex];
                    if (prior.Digest == digest) return;
                    Capture original = ReadVerifiedReceipt(prior.Folder, prior.Digest);
                    if (!SameCoreMembers(original, capture))
                        throw new InvalidDataException("A different native source already owns profile " + result.Identity);
                    if (publish)
                    {
                        PublishCaptureAlias(local, inbox, folder, prior, result, capture);
                        profiles[priorIndex] = ReadProfile(prior.Folder, prior.Digest, original, rehash: true);
                    }
                    return;
                }''')

edit('PartitionedNativeProfileImports98.cs', r'''        string folder = Path.Combine(LocalStore(state), captureReceiptSha256);
        Capture capture = ReadVerifiedReceipt(folder, captureReceiptSha256);''',
    r'''        var (folder, _, capture) = ResolveStoredCapture(LocalStore(state), captureReceiptSha256);''')
