using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

/// <summary>Join native global KUID IMG providers to already-installed original
/// UI bitmaps. Local html-asset image paths retain their own namespace.</summary>
public static class SessionHtmlImageCatalog89
{
    public static void JoinOriginalProviders(string localRoot,Dictionary<string,string> common,
        IReadOnlyDictionary<string,Dictionary<string,string>> assets)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(localRoot,"ui","hud_provenance.json")));
        if(doc.RootElement.GetProperty("schema").GetString()!="source-driver-ui/1")
            throw new InvalidDataException("Original session KUID image provenance differs.");
        var icons=new Dictionary<string,string>(StringComparer.Ordinal);
        var identities=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var row in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            if(!row.TryGetProperty("entry",out var sourceEntry))continue;
            string entry=sourceEntry.GetString()!;
            var match=Regex.Match(entry,@"^hash-[^/]+/kuid (-?\d+) (\d+)/icon\.texture$",RegexOptions.CultureInvariant);
            if(!match.Success)continue;
            string key="<kuid:"+match.Groups[1].Value+":"+match.Groups[2].Value+">";
            string file=row.GetProperty("file").GetString()!;
            if(Path.GetFileName(file)!=file||file.Contains('\\')||file.Contains('/')||!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||
                !File.Exists(Path.Combine(localRoot,"ui",file)))
                throw new InvalidDataException("Original session KUID bitmap is not installed: "+key);
            string identity=row.GetProperty("archive").GetString()+"/"+entry+"/"+row.GetProperty("sha256").GetString();
            if(icons.TryGetValue(key,out var prior)&&identities[key]!=identity)
                throw new InvalidDataException("Original session KUID bitmap provider is ambiguous: "+key);
            // Existing HUD aliases can name the SAME original texture provider.
            // Keep its first admitted bitmap; do not mistake a filename alias
            // for a second native asset or admit conflicting provider bytes.
            if(!icons.ContainsKey(key)){icons.Add(key,file);identities.Add(key,identity);}
        }
        foreach(var images in assets.Values.Append(common))
            foreach(var pair in icons)
                if(!images.TryAdd(pair.Key,pair.Value)&&images[pair.Key]!=pair.Value)
                    throw new InvalidDataException("Original session KUID image namespace conflicts: "+pair.Key);
        // Original61119:600001 images/*.jpg entries, recovered and CRC/SHA
        // verified from mobile-2.ja. These are local to THIS asset, never a
        // basename/global fallback. Exact PNG imports must exist before use.
        if(assets.TryGetValue("61119:600001",out var express))
            foreach(string name in new[]{"bluesky","citycountrypass","flagproceed","jefferson","terminus"})
            {
                string key="images/"+name+".jpg",file="session_direct83_61119_600001_images_"+name+".png";
                if(!express.TryAdd(key,file)&&express[key]!=file)
                    throw new InvalidDataException("Original Express image namespace conflicts: "+key);
            }
    }
    public static string ResolveKey(IReadOnlyDictionary<string,string> images,string key)
    {
        if(string.IsNullOrEmpty(key)||key.Contains('\0'))throw new InvalidDataException("Session HTML image has no original source key.");
        string normal=key.Replace('\\','/');
        if(normal.StartsWith("<kuid:",StringComparison.Ordinal)||normal.StartsWith("<kuid2:",StringComparison.Ordinal))
        {
            if(!Regex.IsMatch(normal,@"^<kuid:-?\d+:\d+>$|^<kuid2:-?\d+:\d+:\d+>$",RegexOptions.CultureInvariant))
                throw new InvalidDataException("Session HTML image has an invalid original KUID.");
        }
        else
        {
            if(normal.StartsWith('/')||normal.Contains(':')||normal.Contains('%')||normal.Split('/').Any(s=>s==".."))
                throw new InvalidDataException("Session HTML image escapes its original asset namespace.");
            normal=string.Join('/',normal.Split('/').Where(s=>s!="."));
        }
        if(!images.ContainsKey(normal))throw new InvalidDataException("Session HTML image lacks its original installed asset: "+normal);
        return normal;
    }
    public static string InstalledPath(string localRoot,IReadOnlyDictionary<string,string> images,string key)
    {
        string file=images[ResolveKey(images,key)];
        if(Path.GetFileName(file)!=file||file.Contains('/')||file.Contains('\\')||file.Contains(':')||file.Contains('%')||!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Session HTML bitmap mapping escapes the installed UI namespace.");
        string path=Path.Combine(localRoot,"ui",file);
        // fix7: the British Midlands session-page images (session_browser83_k447264_100100_*: tick, x, next,
        // back, question) are installed with the main UI art (assets/ui), not under assets/local/ui. The final
        // Local Passenger page's tick button threw here and closed the game instead of finishing the session.
        if(!File.Exists(path)&&Path.GetDirectoryName(Path.GetFullPath(localRoot)) is string parent&&
            File.Exists(Path.Combine(parent,"ui",file)))
            path=Path.Combine(parent,"ui",file);
        if(!File.Exists(path))throw new InvalidDataException("Session HTML original bitmap is not installed: "+file);
        return path;
    }
}
