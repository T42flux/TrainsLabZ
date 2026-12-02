using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Content-bound, transactional save carrier for direct C# host owners.
/// Existing interpreter checkpoint schemas are untouched. Every registered owner
/// supplies its actual typed state and prepares a detached replacement before any
/// live reference is published.</summary>
public sealed partial class InProcessCheckpoint83
{
    public const string Schema = "trainzlab-compiled-host/1";
    public const int MaximumBytes = 256 * 1024 * 1024;
    public sealed record Section(string Schema,JsonElement State,string Sha256);
    public sealed record Document(string Schema,string MapId,double Clock,
        SortedDictionary<string,string> SourceHashes,SortedDictionary<string,Section> Sections,
        string ContentSha256);
    private sealed record Prepared(Action Publish,Action Rollback,Action DisposeCandidate,
        Action RetirePrevious);
    private sealed record Binding(string Schema,Func<JsonElement> Capture,
        Func<JsonElement,Prepared> Prepare);
    private readonly string mapId;
    private readonly SortedDictionary<string,string> sources;
    private readonly HashSet<string> required;
    private readonly SortedDictionary<string,Binding> bindings=new(StringComparer.Ordinal);
    private readonly object gate=new();
    private static readonly JsonSerializerOptions Options=CheckpointMathJson83.Create(new()
    {PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,MaxDepth=256,IncludeFields=true});

    public static Document ReadVerifiedDocument(string text)
    {
        if(string.IsNullOrWhiteSpace(text)||Encoding.UTF8.GetByteCount(text)>MaximumBytes)
            throw new InvalidDataException("Compiled checkpoint is empty or exceeds 256MiB.");
        var document=JsonSerializer.Deserialize<Document>(text,Options)??throw new InvalidDataException("Compiled checkpoint is null.");
        if(document.Schema!=Schema||string.IsNullOrWhiteSpace(document.MapId)||!double.IsFinite(document.Clock)||document.Clock<0||
            document.SourceHashes is null||document.SourceHashes.Count==0||document.SourceHashes.Values.Any(h=>!IsHash(h))||
            document.Sections is null||!IsHash(document.ContentSha256)||document.ContentSha256!=DocumentHash(document))
            throw new InvalidDataException("Compiled checkpoint identity/schema/content hash differs.");
        foreach(var pair in document.Sections)
            if(pair.Value is null||string.IsNullOrWhiteSpace(pair.Value.Schema)||!IsHash(pair.Value.Sha256)||pair.Value.Sha256!=Hash(pair.Value.State))
                throw new InvalidDataException("Compiled checkpoint section hash/schema differs: "+pair.Key);
        return document;
    }

    public InProcessCheckpoint83(string mapId,IReadOnlyDictionary<string,string> sourceHashes,
        IEnumerable<string> requiredSections)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapId);ArgumentNullException.ThrowIfNull(sourceHashes);
        ArgumentNullException.ThrowIfNull(requiredSections);
        this.mapId=mapId;sources=new(sourceHashes.ToDictionary(p=>p.Key,p=>p.Value),StringComparer.Ordinal);
        if(sources.Count==0||sources.Any(p=>string.IsNullOrEmpty(p.Key)||!IsHash(p.Value)))
            throw new InvalidDataException("Compiled checkpoint has no complete content identity.");
        required=requiredSections.ToHashSet(StringComparer.Ordinal);
        if(required.Count==0||required.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Compiled checkpoint requires an explicit owner inventory.");
    }

    /// <summary>Publish and rollback callbacks must only assign the prepared live
    /// owner reference; effects, disposal and validation belong outside publication.</summary>
    public void Bind<TState,TLive>(string name,string schema,Func<TState> capture,
        Func<TState,TLive> prepare,Func<TLive> readLive,Action<TLive> publish,
        Action<TLive>? retire=null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        ArgumentNullException.ThrowIfNull(capture);ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(readLive);ArgumentNullException.ThrowIfNull(publish);
        lock(gate)
        {
            if(bindings.ContainsKey(name))throw new InvalidOperationException("Checkpoint owner already bound: "+name);
            bindings.Add(name,new(schema,()=>JsonSerializer.SerializeToElement(capture(),Options),state=>
            {
                TState? value=JsonSerializer.Deserialize<TState>(state.GetRawText(),Options);
                if(value is null)throw new InvalidDataException("Checkpoint owner state is null: "+name);
                TLive candidate=prepare(value);TLive previous=readLive();
                return new(()=>publish(candidate),()=>publish(previous),
                    ()=>retire?.Invoke(candidate),()=>retire?.Invoke(previous));
            }));
        }
    }

    public string Capture(double clock)
    {
        if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Invalid compiled checkpoint clock.");
        lock(gate)
        {
            RequireInventory();
            var sections=new SortedDictionary<string,Section>(StringComparer.Ordinal);
            foreach(var (name,binding) in bindings)
            {
                JsonElement value=binding.Capture();
                sections.Add(name,new(binding.Schema,value,Hash(value)));
            }
            var document=new Document(Schema,mapId,clock,new(sources,StringComparer.Ordinal),sections,"");
            document=document with{ContentSha256=DocumentHash(document)};
            string text=JsonSerializer.Serialize(document,Options);
            if(Encoding.UTF8.GetByteCount(text)>MaximumBytes)
                throw new InvalidDataException("Compiled checkpoint exceeds its 256MiB limit.");
            return text;
        }
    }

    public bool TryRestore(string text,double clock,out string error)
        =>TryRestoreWithSceneryProof98(text,clock,out error,null);

    internal bool TryRestoreWithSceneryProof98(string text,double clock,out string error,InProcessRestoreContext83? context)
    {
        error="";
        var prepared=new List<Prepared>();int published=0;
        lock(gate)
        {
            try
            {
                RequireInventory();
                if(string.IsNullOrWhiteSpace(text)||Encoding.UTF8.GetByteCount(text)>MaximumBytes)
                    throw new InvalidDataException("Compiled checkpoint is empty or exceeds 256MiB.");
                var document=JsonSerializer.Deserialize<Document>(text,Options)??
                    throw new InvalidDataException("Compiled checkpoint is null.");
                if(document.Schema!=Schema||document.MapId!=mapId||
                    !double.IsFinite(document.Clock)||document.Clock<0||
                    !double.IsFinite(clock)||Math.Abs(document.Clock-clock)>1e-9)
                    throw new InvalidDataException("Compiled checkpoint schema, route or clock differs.");
                if(document.SourceHashes is null||document.SourceHashes.Values.Any(hash=>!IsHash(hash))||
                    document.Sections is null||
                    !bindings.Keys.SequenceEqual(document.Sections.Keys.OrderBy(k=>k,StringComparer.Ordinal)))
                    throw new InvalidDataException("Compiled checkpoint content or owner inventory differs.");
                if(!IsHash(document.ContentSha256)||document.ContentSha256!=DocumentHash(document))
                    throw new InvalidDataException("Compiled checkpoint content hash differs.");
                foreach(var (name,binding) in bindings)
                {
                    var section=document.Sections[name];
                    if(section is null||section.Schema!=binding.Schema||!IsHash(section.Sha256)||section.Sha256!=Hash(section.State))
                        throw new InvalidDataException("Compiled checkpoint owner schema/hash differs: "+name);
                }
                if(!sources.SequenceEqual(document.SourceHashes.OrderBy(p=>p.Key,StringComparer.Ordinal))&&
                    !(context is { SceneryAppend98: { } append } &&
                        append.MatchesCompiledSources(context.Assets,document.SourceHashes,sources)))
                    throw new InvalidDataException("Compiled checkpoint content or owner inventory differs.");
                foreach(var (name,binding) in bindings)
                    prepared.Add(binding.Prepare(document.Sections[name].State));
                // All validation/allocation finished before the first direct store.
                foreach(var item in prepared){published++;item.Publish();}
            }
            catch(Exception failure)
            {
                var errors=new List<string>{failure.Message};
                for(int i=published-1;i>=0;i--)
                    try{prepared[i].Rollback();}catch(Exception rollback){errors.Add("ROLLBACK: "+rollback.Message);}
                foreach(var item in prepared)
                    try{item.DisposeCandidate();}catch(Exception disposal){errors.Add("candidate disposal: "+disposal.Message);}
                error=string.Join("; ",errors);return false;
            }
            // Retire replaced owners only after every participant has committed.
            foreach(var item in prepared)
                try{item.RetirePrevious();}catch(Exception retirement)
                {Console.Error.WriteLine("compiled checkpoint previous-owner retirement: "+retirement.Message);}
            return true;
        }
    }

    private void RequireInventory()
    {
        foreach(string name in required)
            if(!bindings.ContainsKey(name))throw new InvalidOperationException("Checkpoint owner is not bound: "+name);
    }
    private static bool IsHash(string text)=>text is{Length:64}&&text.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static string DocumentHash(Document value)=>Hash(JsonSerializer.SerializeToElement(value with{ContentSha256=""},Options));
    private static string Hash(JsonElement value)
    {
        using var output=new MemoryStream();
        using(var writer=new Utf8JsonWriter(output))WriteCanonical(writer,value);
        return Convert.ToHexString(SHA256.HashData(output.ToArray())).ToLowerInvariant();
    }
    private static void WriteCanonical(Utf8JsonWriter writer,JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach(var property in value.EnumerateObject().OrderBy(p=>p.Name,StringComparer.Ordinal))
            {writer.WritePropertyName(property.Name);WriteCanonical(writer,property.Value);}
            writer.WriteEndObject();
        }
        else if(value.ValueKind==JsonValueKind.Array)
        {writer.WriteStartArray();foreach(var child in value.EnumerateArray())WriteCanonical(writer,child);writer.WriteEndArray();}
        else value.WriteTo(writer);
    }
}
