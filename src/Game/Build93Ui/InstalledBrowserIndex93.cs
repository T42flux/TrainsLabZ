using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Derived installed browser catalogue. Never imports or rewrites content,
/// stock admission, saves or source identities. One bounded worker publishes a
/// complete immutable generation only after atomic disk replacement succeeds.</summary>
internal sealed class InstalledBrowserIndex93 : IDisposable
{
    internal sealed record Row(string Kind,string Id,string Route,string Name,string SourceIdentity);
    internal sealed record Inventory(string Installation,string Stamp,Row[] Rows);
    private sealed record Document(int Version,DateTimeOffset Completed,Inventory Inventory);
    private readonly object _gate=new();
    private readonly string _path,_installation;
    private readonly Func<CancellationToken,Inventory> _scan;
    private readonly CancellationTokenSource _cancel=new();
    private Document? _current;
    private Task<string>? _pending;
    private DateTimeOffset _retryAfter;
    private int _days;
    private bool _disposed;
    internal string Status { get { lock(_gate)return _status; } }
    private string _status="Installed catalogue has not been scanned.";
    internal InstalledBrowserIndex93(string state,string installation,int days,Func<CancellationToken,Inventory> scan)
    {
        _installation=Path.GetFullPath(installation);_path=Path.Combine(Path.GetFullPath(state),"installed-browser-index93.json");_scan=scan;SetInterval(days);
        try
        {
            if(File.Exists(_path))
            {
                if(new FileInfo(_path).Length>4*1024*1024)throw new InvalidDataException("Installed index exceeds its bounded size.");
                var doc=JsonSerializer.Deserialize<Document>(File.ReadAllBytes(_path))??throw new InvalidDataException("Empty installed index.");
                Validate(doc.Inventory);
                if(doc.Version!=1||doc.Completed>DateTimeOffset.UtcNow.AddDays(1))throw new InvalidDataException("Unsupported installed index or future scan time.");
                _current=doc;_status="Installed catalogue loaded ("+doc.Inventory.Rows.Length+" rows).";
            }
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {_status="Derived installed index will be rebuilt: "+error.Message;}
    }
    internal void SetInterval(int days)
    {
        if(days<0||days>30)throw new ArgumentOutOfRangeException(nameof(days));
        lock(_gate){_days=days;_retryAfter=default;}
    }
    internal bool Due(DateTimeOffset now)
    {
        lock(_gate)return !_disposed&&_days!=0&&now>=_retryAfter&&(_current is null||now>=_current.Completed.AddDays(_days));
    }
    internal void Poll(DateTimeOffset now){if(Due(now))_ = RebuildAsync(now);}
    internal Row? Find(string kind,string id,string sourceIdentity)
    {
        lock(_gate)return _current?.Inventory.Rows.FirstOrDefault(r=>r.Kind==kind&&r.Id==id&&r.SourceIdentity==sourceIdentity);
    }
    internal Task<string> RebuildAsync(DateTimeOffset now)
    {
        lock(_gate)
        {
            if(_disposed)return Task.FromResult("Installed catalogue owner is closed.");
            if(_pending is{IsCompleted:false})return _pending;
            _status="Scanning installed browser catalogue…";
            return _pending=Task.Run(()=>Build(now));
        }
    }
    private string Build(DateTimeOffset now)
    {
        string? stage=null;
        try
        {
            var inventory=_scan(_cancel.Token);_cancel.Token.ThrowIfCancellationRequested();Validate(inventory);
            // Detach caller arrays before publication; snapshots never expose a
            // writable array. Failed scans retain BOTH last good disk and RAM.
            var next=new Document(1,now,inventory with{Rows=inventory.Rows.ToArray()});
            byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(next);
            if(bytes.Length>4*1024*1024)throw new InvalidDataException("Derived installed index exceeds publication bound.");
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);stage=_path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var file=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(bytes);file.Flush(true);}
            lock(_gate)
            {
                _cancel.Token.ThrowIfCancellationRequested();
                File.Move(stage,_path,true);stage=null;_current=next;_retryAfter=default;
                return _status="Installed catalogue rebuilt ("+inventory.Rows.Length+" rows).";
            }
        }
        catch(Exception error)when(error is not OutOfMemoryException)
        {
            lock(_gate){_retryAfter=now.AddMinutes(5);return _status="Installed catalogue scan failed; previous index retained: "+error.Message;}
        }
        finally{if(stage is not null)try{File.Delete(stage);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    private void Validate(Inventory data)
    {
        if(data is null||data.Installation!=_installation||data.Stamp is null||data.Stamp.Length!=64||!data.Stamp.All(Uri.IsHexDigit)||data.Rows is null||data.Rows.Length>8192)
            throw new InvalidDataException("Invalid installed catalogue generation.");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in data.Rows)
            if(row is null||row.Kind is not("route" or "session")||string.IsNullOrWhiteSpace(row.Id)||row.Id.Length>512||row.Route is null||row.Name is null||row.Name.Length>4096||row.SourceIdentity is null||row.SourceIdentity.Length>512||!ids.Add(row.Kind+":"+row.Id))
                throw new InvalidDataException("Invalid or duplicate installed catalogue row.");
    }
    public void Dispose(){lock(_gate){if(_disposed)return;_disposed=true;_cancel.Cancel();}}
}

/// <summary>Reads only registered installed JSON metadata through the existing
/// ShellMenuModel admission owner. No recursive archive scanner/importer.</summary>
internal static class InstalledBrowserInventory93
{
    internal static InstalledBrowserIndex93.Inventory Scan(string installation,CancellationToken cancel)
    {
        string root=Path.GetFullPath(installation);
        long bytesRead=0;
        var inputs=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"manifest.json","catalog/authored_sessions.json","catalog/authored_session_placements.json","catalog/m5/compiled-sessions.json"};
        byte[] manifest=Read("manifest.json");
        using(var document=JsonDocument.Parse(manifest))
        {
            var maps=document.RootElement.GetProperty("maps");if(maps.GetArrayLength()>256)throw new InvalidDataException("Installed map count exceeds bound.");
            foreach(var map in maps.EnumerateArray())
            {
                string path=map.GetProperty("path").GetString()??throw new InvalidDataException("Missing registered path.");
                inputs.Add(path);string dir=Path.GetDirectoryName(path)??"";
                inputs.Add(Path.Combine(dir,"source_session.json"));inputs.Add(Path.Combine(dir,"session_catalog.json"));inputs.Add(Path.Combine(dir,"import_coverage.json"));
            }
        }
        string Stamp()
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach(string input in inputs.OrderBy(x=>x,StringComparer.Ordinal))
            {cancel.ThrowIfCancellationRequested();hash.AppendData(Encoding.UTF8.GetBytes(input+"\0"));string path=Safe(input);hash.AppendData(File.Exists(path)?SHA256.HashData(Read(input)):Encoding.UTF8.GetBytes("missing"));}
            return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        }
        string before=Stamp();
        if(!manifest.SequenceEqual(Read("manifest.json")))throw new IOException("Installed registration changed during scan.");
        cancel.ThrowIfCancellationRequested();var menu=new ShellMenuModel(root);
        var rows=new List<InstalledBrowserIndex93.Row>();
        foreach(var route in menu.Routes)
        {
            cancel.ThrowIfCancellationRequested();rows.Add(new("route",route.Id,route.Id,route.Name,route.SourceIdentity??""));
            foreach(var session in menu.Sessions(route.Id))rows.Add(new("session",session.Id,route.Id,session.Name,session.SourceIdentity));
            if(rows.Count>8192)throw new InvalidDataException("Installed browser row count exceeds bound.");
        }
        if(before!=Stamp())throw new IOException("Installed metadata changed during scan; retry without partial publication.");
        return new(root,before,rows.ToArray());
        string Safe(string relative)
        {
            if(relative.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||Path.IsPathRooted(relative))throw new InvalidDataException("Unsupported registered metadata path.");
            string path=Path.GetFullPath(Path.Combine(root,relative));
            if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Registered metadata escapes installation.");
            for(string? at=path;at is not null&&at.Length>root.Length;at=Path.GetDirectoryName(at))
                if((File.Exists(at)||Directory.Exists(at))&&(File.GetAttributes(at)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked installed metadata is not scanned.");
            return path;
        }
        byte[] Read(string relative)
        {
            cancel.ThrowIfCancellationRequested();string path=Safe(relative);
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length>32*1024*1024)throw new InvalidDataException("Installed metadata exceeds32MiB bound.");
            bytesRead+=stream.Length;if(bytesRead>256L*1024*1024)throw new InvalidDataException("Registered scan metadata exceeds256MiB total read bound.");
            byte[] bytes=new byte[checked((int)stream.Length)];stream.ReadExactly(bytes);return bytes;
        }
    }
}
