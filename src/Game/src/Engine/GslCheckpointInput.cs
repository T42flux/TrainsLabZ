using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Private, bounded local-process transport for large v2 checkpoints.
/// Ordinary frames keep their16MiB limit. The original checkpoint document and
/// all interpreter validation are unchanged; only the transfer is different.</summary>
internal sealed class GslCheckpointInput : IDisposable
{
    internal const int InlineLimitBytes=8*1024*1024;
    internal const int MaximumBytes=256*1024*1024;
    private FileStream? _file;
    private string? _path;
    internal string PropertyJson {get;private set;}="";
    internal static string DirectoryPath=>Path.Combine(Path.GetTempPath(),"trainslabz-vm-checkpoints-v1");

    internal static GslCheckpointInput Prepare(string checkpoint,string? stagingDirectory=null)
    {
        var utf8=new UTF8Encoding(false,true);
        int count=utf8.GetByteCount(checkpoint);
        if(count>MaximumBytes)throw new InvalidDataException("VM checkpoint exceeds its256MiB transport limit.");
        var result=new GslCheckpointInput();
        if(count<=InlineLimitBytes){result.PropertyJson="\"statics\":"+checkpoint;return result;}
        try
        {
            string directory=stagingDirectory??DirectoryPath;
            Directory.CreateDirectory(directory);
            if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("VM checkpoint staging directory is a reparse point.");
            string token=Guid.NewGuid().ToString("N");
            result._path=Path.Combine(directory,token+".json");
            // Keep the writer handle open across the request: other processes
            //may read the committed bytes, but may not replace/write the file.
            result._file=new FileStream(result._path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
            byte[] data=utf8.GetBytes(checkpoint);
            result._file.Write(data);result._file.Flush(true);
            string digest=Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
            result.PropertyJson="\"staticsFile\":"+JsonSerializer.Serialize(new{token,bytes=count,sha256=digest});
            return result;
        }
        catch {result.Dispose();throw;}
    }

    public void Dispose()
    {
        _file?.Dispose();_file=null;
        if(_path is not{} path)return;
        _path=null;
        try{File.Delete(path);}
        catch(IOException e){Console.Error.WriteLine("VM checkpoint temporary-file cleanup failed: "+e.Message);}
        catch(UnauthorizedAccessException e){Console.Error.WriteLine("VM checkpoint temporary-file cleanup failed: "+e.Message);}
    }
}

public sealed partial class GslHost
{
    // Bind once per child, so different C#/Python TEMP/TMP/TMPDIR priorities
    //or later parent environment changes cannot redirect the ticket lookup.
    private readonly string _checkpointInputDirectory=GslCheckpointInput.DirectoryPath;
}
