using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

/// <summary>Actual logical vehicle+8d8 CString value. Fresh native construction,
/// source setter and original archive load are distinct provenance transitions.
/// Missing historical/unconverted values remain unavailable.</summary>
public sealed class NativeRunningNumber126
{
    public const string ConstructorOrigin="native-ctor-526af0";
    public const string ArchiveOrigin="native-archive-867570";
    public enum SetResult { Applied, PermissionDenied, SourceArgumentNotExtracted }
    public sealed class Snapshot
    {
        public int Version {get;set;}
        public byte[]? Bytes {get;set;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public string? Origin {get;set;}
        public bool Valid()=>Bytes is{} b&&(Version==1?Origin is null&&b.Length<=8&&b.All(c=>c==32||c is>=48 and<=57):
            Version==2&&(Origin==ConstructorOrigin?b.Length==0:Origin==ArchiveOrigin&&b.Length<65536&&!b.Contains((byte)0)));
    }
    private byte[]? value;
    private string? origin;
    public bool Known=>value is not null;
    public static NativeRunningNumber126 FromOriginalConstructor()=>new(){value=[],origin=ConstructorOrigin};
    public bool TryRead(out string? number)
    {number=value is null?null:Encoding.UTF8.GetString(value);return value is not null;}
    public byte[]? ReadBytes()=>value?.ToArray();
    public SetResult SetExtracted(ReadOnlyMemory<byte>? bytes,bool permissionActive,bool authorised)
    {
        if(permissionActive&&!authorised)return SetResult.PermissionDenied;
        if(bytes is not{} extracted)return SetResult.SourceArgumentNotExtracted;
        var source=extracted.Span;int length=Math.Min(8,source.Length);
        int nul=source[..length].IndexOf((byte)0);if(nul>=0)length=nul;
        var result=source[..length].ToArray();
        for(int i=0;i<result.Length;i++)if(result[i]<48||result[i]>57)result[i]=32;
        value=result;origin=null;return SetResult.Applied;
    }
    /// <summary>The existing native permission predicate precedes argument extraction.</summary>
    public SetResult SetRequest(JsonElement? argument,bool permissionActive,bool authorised)
    {
        if(permissionActive&&!authorised)return SetResult.PermissionDenied;
        if(argument is not{} a||a.ValueKind!=JsonValueKind.String)return SetResult.SourceArgumentNotExtracted;
        return SetExtracted(Encoding.UTF8.GetBytes(a.GetString()!),false,false);
    }
    /// <summary>867570 takes a PRESENT original CString field. It does not call
    ///536798. Strict preparation rejects native read-error3/4 before publishing.</summary>
    public void LoadOriginalArchiveField(ReadOnlySpan<byte> field,out int consumed)
    {
        var proposed=NativeRunningNumberArchive129.ReadPresent(field,out consumed);
        value=proposed;origin=ArchiveOrigin;
    }
    public byte[] SaveOriginalArchiveField()
        =>value is{} b?NativeRunningNumberArchive129.Write(b):throw new InvalidOperationException("Unconverted original RunningNumber field is unavailable.");
    public Snapshot? Capture()=>value is null?null:new(){Version=origin is null?1:2,Bytes=value.ToArray(),Origin=origin};
    public void Restore(Snapshot? saved)
    {
        if(saved is not null&&!saved.Valid())throw new InvalidDataException("Invalid original RunningNumber value/provenance.");
        value=saved?.Bytes!.ToArray();origin=saved?.Origin;
    }
}
