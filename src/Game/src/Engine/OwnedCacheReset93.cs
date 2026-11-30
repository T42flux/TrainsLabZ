using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

internal static class OwnedCacheReset93
{
    internal const string MarkerName="pending-prepared-cache-reset93.json";
    private const string Schema="trainzlab-owned-prepared-cache-reset93/1";
    private static readonly Regex OwnedName=new(@"^[A-Za-z0-9][A-Za-z0-9_-]*-(?<hash>[0-9a-f]{64})\.terrain926(?:\.tmp-[0-9a-f]{32})?$",
        RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    private static string Root(string path)
    {
        string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        for(var at=new DirectoryInfo(root);at is not null;at=at.Parent)
            if(at.Exists&&(at.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(at))
                throw new IOException("Cache reset refuses linked state directories.");
        return root;
    }
    private static string RootHash(string root)=>Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(OperatingSystem.IsWindows()?root.ToUpperInvariant():root)));
    private static void OrdinaryFile(string path)
    {
        if(Directory.Exists(path)||(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0))
            throw new IOException("Cache reset refuses a linked/non-file owner: "+Path.GetFileName(path));
    }
    private static void ValidateMarker(string root,string marker)
    {
        if(new FileInfo(marker).Length>4096)throw new InvalidDataException("Oversized pending cache-reset request.");
        using var document=JsonDocument.Parse(File.ReadAllBytes(marker));var data=document.RootElement;
        if(data.ValueKind!=JsonValueKind.Object||data.EnumerateObject().Count()!=2||
            data.GetProperty("schema").GetString()!=Schema||data.GetProperty("rootSha256").GetString()!=RootHash(root))
            throw new InvalidDataException("Pending cache reset has a foreign schema/state owner.");
    }
    internal static void Request(string stateDirectory)
    {
        string root=Root(stateDirectory);Directory.CreateDirectory(root);
        string marker=Path.Combine(root,MarkerName);OrdinaryFile(marker);
        if(File.Exists(marker))ValidateMarker(root,marker);
        string temporary=marker+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temporary,JsonSerializer.Serialize(new{schema=Schema,rootSha256=RootHash(root)}));
        File.Move(temporary,marker,true);
        // No live resource or cache file is touched while the app is running.
        // The ordinary save/cancel/exit flow remains entirely unchanged.
    }
    internal static int? ApplyPending(string stateDirectory, string? cacheDirectory = null)
    {
        string root=Root(stateDirectory),marker=Path.Combine(root,MarkerName);
        OrdinaryFile(marker);if(!File.Exists(marker))return null;
        ValidateMarker(root,marker);
        string directory=Root(cacheDirectory??Path.Combine(root,"prepared-routes926"));int cleared=0;
        if(Directory.Exists(directory))
        {
            // Top-level known regenerable files only. Unknown files, directories,
            // saves, settings, user content and original assets are never targets.
            foreach(string path in Directory.EnumerateFiles(directory,"*",SearchOption.TopDirectoryOnly))
            {
                var match=OwnedName.Match(Path.GetFileName(path));if(!match.Success)continue;
                OrdinaryFile(path);
                bool cache;
                using(var stream=File.OpenRead(path))
                {
                    if(stream.Length<72)continue;
                    byte[] header=new byte[72];stream.ReadExactly(header);
                    cache=Encoding.ASCII.GetString(header,0,8)=="TERR9261"&&
                        Encoding.ASCII.GetString(header,8,64).Equals(match.Groups["hash"].Value,StringComparison.OrdinalIgnoreCase);
                }
                if(!cache)continue; // Preserve unknown files even with a cache-like name.
                File.Delete(path);cleared++;
            }
        }
        File.Delete(marker);return cleared;
    }
}
