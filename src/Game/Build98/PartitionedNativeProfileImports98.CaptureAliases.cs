namespace TrainzLab.Engine;

public static partial class PartitionedNativeProfileImports98
{
    private const string AliasRoot = "capture-aliases";
    private const string AliasTarget = "stored-capture.txt";
    private const string AliasAuxiliaryReceipt = "auxiliary-capture-receipt.json";

    private static string AliasDirectory(string local, string digest) => Path.Combine(local, AliasRoot, digest);

    private static bool TryReuseStoredAlias(string local, string digest, Sidecars? sidecars, CancellationToken cancellation)
    {
        string alias = AliasDirectory(local, digest);
        UserSessionRegistry93.NoLinks(alias);
        if (!Directory.Exists(alias) || Directory.Exists(Path.Combine(local, digest))) return false;
        var previous = ResolveStoredCapture(local, digest);
        _ = ReadProfile(previous.Folder, digest, previous.Capture, rehash: true);
        if (sidecars is null) return true;
        string receipt = Path.Combine(alias, AliasAuxiliaryReceipt);
        UserSessionRegistry93.NoLinks(receipt);
        if (!File.Exists(receipt)) return false;
        using var input = File.OpenRead(receipt);
        if (!ReadCaptureStream(input, cancellation).AsSpan().SequenceEqual(sidecars.Receipt))
            throw new InvalidDataException("A different auxiliary receipt already owns this capture alias.");
        return true;
    }

    private static bool SameCoreMembers(Capture left, Capture right)
    {
        if (left.Route != right.Route || left.Profile != right.Profile || left.Members.Length != right.Members.Length)
            return false;
        var declared = right.Members.ToDictionary(member => member.File, StringComparer.Ordinal);
        return left.Members.All(member => declared.TryGetValue(member.File, out var expected) && expected == member);
    }

    private static (string Folder, string ReceiptFolder, Capture Capture) ResolveStoredCapture(string local, string digest)
    {
        string folder = Path.Combine(local, digest);
        UserSessionRegistry93.NoLinks(folder);
        if (Directory.Exists(folder)) return (folder, folder, ReadVerifiedReceipt(folder, digest));

        string alias = AliasDirectory(local, digest);
        string pointer = Path.Combine(alias, AliasTarget);
        UserSessionRegistry93.NoLinks(pointer);
        if (new FileInfo(pointer).Length != 64) throw new InvalidDataException("Invalid stored profile capture alias.");
        string target = File.ReadAllText(pointer);
        if (!Digest(target) || target == digest) throw new InvalidDataException("Invalid stored profile capture alias.");
        Capture requested = ReadVerifiedReceipt(alias, digest);
        folder = Path.Combine(local, target);
        Capture original = ReadVerifiedReceipt(folder, target);
        if (!SameCoreMembers(original, requested))
            throw new InvalidDataException("The capture alias differs from its retained native source.");
        string sidecarReceipt = Path.Combine(alias, AliasAuxiliaryReceipt);
        UserSessionRegistry93.NoLinks(sidecarReceipt);
        if (File.Exists(sidecarReceipt))
        {
            Sidecars expected = ReadAuxiliaryFile(sidecarReceipt, requested);
            string destination = Path.Combine(folder, Auxiliary);
            foreach (var member in expected.Members)
            {
                string memberPath = Path.Combine(destination, member.File);
                UserSessionRegistry93.NoLinks(memberPath);
                using var input = File.OpenRead(memberPath);
                if (input.Length != member.Size || HashStream(input) != member.Hash)
                    throw new InvalidDataException("Capture alias auxiliary bytes changed for " + member.File);
            }
        }
        return (folder, alias, requested);
    }

    private static void PublishCaptureAlias(string local, string inbox, string queued, Profile prior, Profile incoming, Capture capture)
    {
        string digest = incoming.Digest;
        string alias = AliasDirectory(local, digest);
        UserSessionRegistry93.NoLinks(alias);
        string sourceAux = Path.Combine(queued, Auxiliary, CaptureName);
        UserSessionRegistry93.NoLinks(sourceAux);
        Sidecars? auxiliary = File.Exists(sourceAux) ? ReadAuxiliaryFile(sourceAux, capture) : null;
        if (auxiliary is not null)
        {
            string activeAux = Path.Combine(prior.Folder, Auxiliary);
            UserSessionRegistry93.NoLinks(activeAux);
            if (Directory.Exists(activeAux))
            {
                foreach (var member in auxiliary.Members)
                    if (!prior.Members.TryGetValue(Auxiliary + "/" + member.File, out var exact) ||
                        exact != (member.Size, member.Hash))
                        throw new InvalidDataException("A different auxiliary source already owns " + member.File);
            }
            else
            {
                KeepAuxiliary(prior.Folder, auxiliary, name =>
                {
                    string path = Path.Combine(queued, name);
                    UserSessionRegistry93.NoLinks(path);
                    return File.OpenRead(path);
                }, CancellationToken.None);
            }
        }

        if (!Directory.Exists(alias))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(alias)!);
            string stage = Path.Combine(Path.GetDirectoryName(alias)!, ".alias-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                File.Copy(Path.Combine(queued, CaptureName), Path.Combine(stage, CaptureName));
                _ = ReadVerifiedReceipt(stage, digest);
                File.WriteAllText(Path.Combine(stage, AliasTarget), prior.Digest);
                if (auxiliary is not null) File.WriteAllBytes(Path.Combine(stage, AliasAuxiliaryReceipt), auxiliary.Receipt);
                Directory.Move(stage, alias);
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true); }
        }

        var resolved = ResolveStoredCapture(local, digest);
        if (resolved.Folder != prior.Folder)
            throw new InvalidDataException("The capture alias references a different stored native folder.");
        if (auxiliary is not null)
        {
            string parkedReceipt = Path.Combine(alias, AliasAuxiliaryReceipt);
            UserSessionRegistry93.NoLinks(parkedReceipt);
            if (!File.Exists(parkedReceipt))
            {
                string pending = Path.Combine(alias, ".aux-receipt-" + Guid.NewGuid().ToString("N"));
                try
                {
                    File.WriteAllBytes(pending, auxiliary.Receipt);
                    File.Move(pending, parkedReceipt);
                }
                finally { if (File.Exists(pending)) File.Delete(pending); }
            }
            else
            {
                using var previous = File.OpenRead(parkedReceipt);
                if (!ReadCaptureStream(previous, CancellationToken.None).AsSpan().SequenceEqual(auxiliary.Receipt))
                    throw new InvalidDataException("A different auxiliary receipt already owns this capture alias.");
            }
        }
        // Only consume the verified staged app-data copy once its original receipt and exact native bytes are recoverable.
        if (Path.GetFullPath(queued) != Path.GetFullPath(Path.Combine(inbox, digest)))
            throw new InvalidDataException("Capture alias staging path differs from the app inbox.");
        UserSessionRegistry93.NoLinks(queued);
        Directory.Delete(queued, recursive: true);
    }

    private static Sidecars ReadAuxiliaryFile(string path, Capture capture)
    {
        UserSessionRegistry93.NoLinks(path);
        using var input = File.OpenRead(path);
        return ReadAuxiliary(ReadCaptureStream(input, CancellationToken.None), capture);
    }

    private static string HashStream(Stream stream)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
}
