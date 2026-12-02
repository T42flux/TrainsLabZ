using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static bool PortableStockDonorMember98(string name, string hash, long size) =>
        name == "stock/banks/" + hash + ".trc" && size is > 0 and <= 8 * KuidMiB98 ||
        name.StartsWith("stock/", StringComparison.Ordinal) && name.Count(c => c == '/') == 1 &&
        name.EndsWith(".json", StringComparison.Ordinal) && size is > 0 and <= 16 * 1024;

    private static void CheckPortableStockDonorMembers98(HashSet<string> members)
    {
        if (members.Count != 2 || members.Count(name => name.StartsWith("stock/banks/", StringComparison.Ordinal)) != 1)
            throw new InvalidDataException("A portable stock donor requires one exact receipt and its native bank.");
    }

    private static void PublishPortableStockDonor98(string scratch, string local, string assets, PortableKuid98 row)
    {
        string receipt = Directory.GetFiles(Path.Combine(scratch, "stock"), "*.json").Single();
        var donor = LocalNativeStock98.ReadPortable98(assets, receipt);
        if (donor.LocalSelection98 is not { } selection || selection.Resource != row.Key)
            throw new InvalidDataException("The native donor selection differs from its exact portable KUID.");

        string bank = donor.InstalledMember["UserData/local/".Length..];
        string receiptMember = "stock/" + Path.GetFileName(receipt);
        string store = Path.Combine(local, "stock");
        UserSessionRegistry93.NoLinks(store);
        Directory.CreateDirectory(store);
        string lockPath = Path.Combine(store, "import.lock");
        UserSessionRegistry93.NoLinks(lockPath);
        using var importLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (File.Exists(PortablePath98(local, receiptMember)))
        {
            if (!LocalNativeStock98.Authenticates(Path.GetDirectoryName(local), donor))
                throw new InvalidDataException("The installed native donor differs from the portable selection.");
            return;
        }
        CheckPortableDestination98(scratch, local, bank);
        CheckPortableDestination98(scratch, local, receiptMember);
        PublishPortableMember98(scratch, local, bank);
        PublishPortableMember98(scratch, local, receiptMember);
    }
}
