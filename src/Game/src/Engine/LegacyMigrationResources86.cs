using System.Security.Cryptography;
using System.Text;

namespace TrainzLab.Engine;

/// <summary>Compiler migration metadata, not original route content. No CWD,
/// developer artifact path, guessed alias or unpinned filesystem fallback.</summary>
internal static class LegacyMigrationResources86
{
    internal const string LayoutName="TrainzLab.Migrations.LegacyVmV2.R38.ClassLayout.json";
    internal const string RegistrationName="TrainzLab.Migrations.LegacyVmV2.R38.Registration.json";
    private static string Read(string name,string expected)
    {
        using var input=typeof(LegacyMigrationResources86).Assembly.GetManifestResourceStream(name)
            ??throw new InvalidDataException("Required embedded migration metadata is absent: "+name);
        using var bytes=new MemoryStream();input.CopyTo(bytes);byte[] raw=bytes.ToArray();
        if(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant()!=expected)
            throw new InvalidDataException("Embedded migration metadata hash differs: "+name);
        return new UTF8Encoding(false,true).GetString(raw);
    }
    internal static LegacyVmV2SeedRecipe83.State83 ReadArchive(string exactOriginal)
    {
        var archive=new LegacyVmV2SeedRecipe83.State83(exactOriginal,
            Read(LayoutName,LegacyVmV2SeedRecipe83.LayoutSha256),
            Read(RegistrationName,LegacyVmV2SeedRecipe83.RegistrationSha256));
        LegacyVmV2SeedRecipe83.Validate(archive);return archive;
    }
}
