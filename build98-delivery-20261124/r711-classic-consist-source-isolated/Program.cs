using TrainzLab.Assets;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

string fixture = args[0], state = args[1];
string? envelopeCases = args.Length > 2 ? args[2] : null;
string assembly = typeof(ClassicSourceConsists98).Assembly.Location;
Console.WriteLine("ASSEMBLY " + assembly);
using (var input = File.OpenRead(assembly)) Console.WriteLine("ASSEMBLY SHA256 " + Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant());
string inbox=Path.Combine(state,"editing","kuid-inbox");
string[] Staged()=>Directory.Exists(inbox)?Directory.GetFiles(inbox,"*.tlkuid"):[];
Require(ClassicSourceConsists98.TryQueue(state,Path.Combine(fixture,"two-consists.cdp2")),"CDP2 recognized and queued");
Require(Staged().Length==1,"Exactly one converted batch");
string target=Staged().Single();
byte[] archive=File.ReadAllBytes(target);
Require(ClassicSourceConsists98.TryQueueFolder(state,Path.Combine(fixture,"loose")),"Loose native folder recognized");
Require(Staged().Length==1 && File.ReadAllBytes(target).SequenceEqual(archive),"Equivalent sources stage the same exact deterministic archive");
foreach(string invalid in new[]{"mixed-unsupported.cdp2","malformed-car.cdp2","truncated.cdp2"})
{
    try { ClassicSourceConsists98.TryQueue(state,Path.Combine(fixture,invalid)); throw new Exception(invalid); }
    catch(InvalidDataException e){Require(Staged().Length==1 && File.ReadAllBytes(target).SequenceEqual(archive),invalid+" leaves earlier pending bytes unchanged: "+e.Message);}
}
File.WriteAllText(target,"changed pending package");
try { ClassicSourceConsists98.TryQueue(state,Path.Combine(fixture,"two-consists.cdp2")); throw new Exception("mismatch accepted"); }
catch(InvalidDataException){Require(File.ReadAllText(target)=="changed pending package","Damaged deterministically named pending package is preserved and refused");}
File.WriteAllBytes(target,archive);
if (envelopeCases is not null)
{
    foreach (string name in new[] { "ordinary.cdp", "legacy-description.cdp2" })
    {
        string path = Path.Combine(envelopeCases, name);
        var raw = File.ReadAllBytes(path);
        Require(ClassicSourceConsists98.TryQueue(state, path) && Staged().Length == 1 &&
            File.ReadAllBytes(target).SequenceEqual(archive) && File.ReadAllBytes(path).SequenceEqual(raw),
            name + " yields the identical pending ZIP and retains the exact source archive");
    }
    foreach (var (name, message) in new[] {
        ("mismatched-contents.cdp", "contents table differs"), ("unknown-dependency.cdp", "package-only dependencies"),
        ("obsolete-action.cdp", "unsupported asset obsolescence"), ("restricted-package.cdp", "rights-restricted"),
        ("asset-document.cdp", "contains asset payloads"), ("unknown-document-field.cdp", "Unsupported Classic CDP document field"),
        ("asset-rights.chump", "rights-restricted") })
    {
        string path = Path.Combine(envelopeCases, name);
        var raw = File.ReadAllBytes(path);
        try { ClassicSourceConsists98.TryQueue(state, path); throw new Exception("Invalid document accepted: " + name); }
        catch (InvalidDataException error)
        {
            Require(error.Message.Contains(message, StringComparison.OrdinalIgnoreCase) && Staged().Length == 1 &&
                File.ReadAllBytes(target).SequenceEqual(archive) && File.ReadAllBytes(path).SequenceEqual(raw),
                name + " preserves raw and pending bytes: " + error.Message);
        }
    }
    Require(!ClassicSourceConsists98.TryQueue(state, Path.Combine(envelopeCases, "not-classic.cdp")), "Non-ACS signature is unrecognized");
    string leafWithDocument = Directory.GetDirectories(Path.Combine(envelopeCases, "loose-document")).Single();
    try { ClassicSourceConsists98.TryQueueFolder(state, leafWithDocument); throw new Exception("Loose payload accepted"); }
    catch (InvalidDataException error)
    {
        Require(Staged().Length == 1 && File.ReadAllBytes(target).SequenceEqual(archive), "Loose extra document refused: " + error.Message);
    }
}
using(var zip=ZipFile.OpenRead(target))
{
    using var manifest=JsonDocument.Parse(zip.GetEntry("package.json")!.Open());
    foreach(var row in manifest.RootElement.GetProperty("assets").EnumerateArray())
    {
        string name=row.GetProperty("folder").GetString()!+"/config.chump";
        using var content=zip.GetEntry(name)!.Open();using var bytes=new MemoryStream();content.CopyTo(bytes);
        Require(bytes.ToArray().SequenceEqual(File.ReadAllBytes(Path.Combine(fixture,"loose",name))),name+" is preserved exactly");
    }
}
Require(ClassicSourceConsists98.TryQueue(state,Path.Combine(fixture,"standalone.chump")) && Staged().Length==2,"Standalone original also publishes");
Require(!Directory.GetFiles(inbox,"*.copying").Any(),"No uncommitted files");
void Require(bool ok,string name){if(!ok) throw new InvalidOperationException(name);Console.WriteLine("PASS "+name);}
