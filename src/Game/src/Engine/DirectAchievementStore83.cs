using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Runtime.ExceptionServices;

namespace TrainzLab.Engine;

/// <summary>The original local Soup ledger, shared with the explicit reference
/// backend. Candidate worlds buffer writes until their ordinary adoption.</summary>
public sealed class DirectAchievementStore83
{
    public const string Schema = "achievements-local-soup78/1";
    public const string Owner = "447264:1000";
    private static readonly ConcurrentDictionary<string, object> Locks = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? path;
    private readonly object gate;
    private JsonObject pending = new();
    private JsonObject newParticipantInitials83 = new();
    private JsonObject memory = new();
    private bool backgroundWrites,writerRunning;
    private JsonObject queuedWrites=new();
    private Task? backgroundWriter;
    private ExceptionDispatchInfo? writeFailure;
    public bool Deferred { get; private set; }
    public int PendingCount { get { lock (gate) return pending.Count + newParticipantInitials83.Count; } }

    public DirectAchievementStore83(string? path = null, bool deferred = false)
    {
        this.path = path is null ? null : Path.GetFullPath(path);
        gate = this.path is null ? new object() : Locks.GetOrAdd(this.path, _ => new object());
        Deferred = deferred;
        _ = Values();
    }

    public JsonObject Values()
    {
        lock (gate)
        {
            writeFailure?.Throw();
            if(backgroundWrites)return (JsonObject)memory.DeepClone();
            using var fileLock = LockFile();
            var values = Read();
            foreach(var (key,value) in newParticipantInitials83) if(!values.ContainsKey(key)) values[key]=value?.DeepClone();
            foreach (var (key, value) in pending) values[key] = value?.DeepClone();
            return values;
        }
    }

    public JsonNode? Get(string key) => Values()[key]?.DeepClone();
    public void Set(string key, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        Validate(value);
        lock (gate)
        {
            writeFailure?.Throw();
            if (Deferred) pending[key] = value?.DeepClone();
            else if(backgroundWrites)
            {
                memory[key]=value?.DeepClone();queuedWrites[key]=value?.DeepClone();
                if(!writerRunning)
                {writerRunning=true;backgroundWriter=Task.Run(DrainWrites);}
            }
            else CommitChanges(new JsonObject { [key] = value?.DeepClone() });
        }
    }

    public bool RegisterNewParticipantInitial83(string key, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(key);Validate(value);
        lock(gate)
        {
            if(!Deferred)throw new InvalidOperationException("New participant initialization requires a detached deferred store.");
            if(Values().ContainsKey(key))return false;
            newParticipantInitials83[key]=value?.DeepClone();return true;
        }
    }

    public void Commit()
    {
        Flush();
        lock (gate)
        {
            // A failed write retains the buffer and the last committed file.
            if (pending.Count != 0 || newParticipantInitials83.Count != 0) CommitChanges(pending,newParticipantInitials83);
            pending.Clear();newParticipantInitials83.Clear();
            Deferred = false;
        }
    }
    public void Abort() { Flush();lock (gate) { pending.Clear();newParticipantInitials83.Clear(); } }

    /// <summary>PC storage adapter for an ADOPTED gameplay ledger only.
    /// Original Soup updates remain immediately visible to script conditions;
    /// a single writer merges/flushes the same atomic disk schema off-frame.
    /// Candidates and default/reference stores retain synchronous semantics.</summary>
    public void EnableBackgroundWrites()
    {
        lock(gate)
        {
            if(backgroundWrites||path is null)return;
            if(Deferred)throw new InvalidOperationException("Adopt the ledger before enabling gameplay persistence.");
            memory=Values();backgroundWrites=true;
        }
    }
    /// <summary>Durability barrier at save, retirement and host shutdown.</summary>
    public void Flush()
    {
        for(;;)
        {
            Task? task;
            lock(gate)
            {writeFailure?.Throw();if(!writerRunning)return;task=backgroundWriter;}
            task!.GetAwaiter().GetResult();
        }
    }
    private void DrainWrites()
    {
        for(;;)
        {
            JsonObject batch;
            lock(gate)
            {
                if(queuedWrites.Count==0){writerRunning=false;return;}
                batch=queuedWrites;queuedWrites=new();
            }
            try
            {
                // Never hold the in-process gate during file locking/fsync:
                // Get/Set must remain usable while the drive is busy.
                var committed=CommitChanges(batch);
                lock(gate)
                    foreach(var(key,value)in committed)
                        if(!queuedWrites.ContainsKey(key))memory[key]=value?.DeepClone();
            }
            catch(Exception ex)
            {
                lock(gate)
                {
                    foreach(var(key,value)in batch)
                        if(!queuedWrites.ContainsKey(key))queuedWrites[key]=value?.DeepClone();
                    writeFailure=ExceptionDispatchInfo.Capture(ex);writerRunning=false;
                }
                return;
            }
        }
    }

    private IDisposable? LockFile()
    {
        if (path is null) return null;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var stream = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length == 0) { stream.WriteByte(0); stream.Flush(true); }
        var deadline = DateTime.UtcNow.AddSeconds(15);
        try
        {
            for (;;)
            {
                try { stream.Lock(0, 1); break; }
                catch (IOException) when (DateTime.UtcNow < deadline) { Thread.Sleep(10); }
            }
            return new ByteLock(stream);
        }
        catch { stream.Dispose(); throw; }
    }
    private sealed class ByteLock(FileStream stream) : IDisposable
    {
        public void Dispose() { try { stream.Unlock(0, 1); } finally { stream.Dispose(); } }
    }
    private JsonObject Read()
    {
        if (path is null) return (JsonObject)memory.DeepClone();
        if (!File.Exists(path)) return new JsonObject();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path), new JsonDocumentOptions { MaxDepth = 256 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 3 ||
            !root.TryGetProperty("schema", out var schema) || schema.GetString() != Schema ||
            !root.TryGetProperty("kuid", out var owner) || owner.GetString() != Owner ||
            !root.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Different local Achievements storage identity.");
        var result = JsonNode.Parse(values.GetRawText(), documentOptions: new JsonDocumentOptions { MaxDepth = 256 })!.AsObject();
        Validate(result);
        return result;
    }
    private JsonObject CommitChanges(JsonObject changes, JsonObject? newInitials = null)
    {
        using var fileLock = LockFile();
        var values = Read();
        bool inserted=false;
        if(newInitials is not null)foreach(var (key,value) in newInitials)if(!values.ContainsKey(key)){values[key]=value?.DeepClone();inserted=true;}
        if(changes.Count==0&&!inserted)return values;
        foreach (var (key, value) in changes) values[key] = value?.DeepClone();
        if (path is null) { memory = values; return values; }
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var document = new JsonObject { ["schema"] = Schema, ["kuid"] = Owner, ["values"] = values };
            byte[] bytes = new UTF8Encoding(false).GetBytes(document.ToJsonString() + "\n");
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { output.Write(bytes); output.Flush(true); }
            long deadline=Environment.TickCount64+2000;
            for(;;)
            {
                try{File.Move(temporary,path,true);break;}
                catch(Exception error)when(Environment.TickCount64<deadline&&TransientWindowsRename91(error,path))
                {Thread.Sleep(10);}
            }
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        return values;
    }
    private static bool TransientWindowsRename91(Exception error,string destination)
    {
        // Windows readers/indexers can briefly deny DELETE sharing during an
        // otherwise atomic replace. Retry only that bounded storage operation;
        // never fall back to truncating the committed ledger or swallowing errors.
        if(!OperatingSystem.IsWindows()||error is not(IOException or UnauthorizedAccessException)||
            (error.HResult&0xffff)is not(5 or 32 or 33)||Directory.Exists(destination))return false;
        return !File.Exists(destination)||(File.GetAttributes(destination)&FileAttributes.ReadOnly)==0;
    }
    private static void Validate(JsonNode? value, int depth = 0)
    {
        if (depth > 256) throw new InvalidDataException("Local Soup graph is too deep.");
        if (value is JsonObject obj) foreach (var item in obj) Validate(item.Value, depth + 1);
        else if (value is JsonArray array) foreach (var item in array) Validate(item, depth + 1);
        else if (value is JsonValue scalar)
        {
            var kind = scalar.GetValueKind();
            if (kind == JsonValueKind.Number)
            {
                using var encoded = JsonDocument.Parse(scalar.ToJsonString());
                if (!encoded.RootElement.TryGetDouble(out var number) || !double.IsFinite(number))
                    throw new InvalidDataException("Unsupported or nonfinite local Soup value.");
            }
            if (kind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null))
                throw new InvalidDataException("Unsupported local Soup value.");
        }
    }
}
