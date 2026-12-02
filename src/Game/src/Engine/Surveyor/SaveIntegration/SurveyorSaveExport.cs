using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using TrainzLab.Engine.Surveyor.Native;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend22;
#endif

namespace TrainzLab.Engine.Surveyor.SaveIntegration;

/// <summary>Declared artifact/export filesystem boundary. Fault implementations
/// are TEST FIXTURES, never an emulated original success/resource result.</summary>
public interface ISurveyorSaveArtifactStorage
{
    bool Exists(string path);
    void CreateNewDirectory(string path);
    void WriteNewAndFlush(string path,byte[] bytes);
    IReadOnlyDictionary<string,byte[]> ReadFiles(string directory);
    void PublishNewDirectory(string staging,string destination);
}

/// <summary>Fresh original-format artifact directories ONLY. Does not overwrite
/// installed UserData/content, register native assets, remap IDs or copy original
/// unlink/error behavior. Failure stages are retained, never recursively deleted.</summary>
public sealed class SurveyorSaveArtifactFileSystem : ISurveyorSaveArtifactStorage
{
    public bool Exists(string path)=>File.Exists(path)||Directory.Exists(path);
    private static void NoLinkedAncestors(string path)
    {
        for(var d=new DirectoryInfo(Path.GetFullPath(path));d is not null;d=d.Parent)
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(d))throw new IOException("Export must not traverse a linked directory.");
    }
    public void CreateNewDirectory(string path)
    {
        string parent=Path.GetDirectoryName(Path.GetFullPath(path))!;
        if(!Directory.Exists(parent))throw new DirectoryNotFoundException("Explicit existing export parent required: "+parent);
        NoLinkedAncestors(parent);if(Exists(path))throw new IOException("Preserve existing directory: "+path);Directory.CreateDirectory(path);NoLinkedAncestors(path);
    }
    public void WriteNewAndFlush(string path,byte[] bytes)
    {
        string parent=Path.GetDirectoryName(path)!;NoLinkedAncestors(parent);Directory.CreateDirectory(parent);NoLinkedAncestors(parent);
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);stream.Write(bytes);stream.Flush(true);
    }
    public IReadOnlyDictionary<string,byte[]> ReadFiles(string directory)
    {
        string root=Path.GetFullPath(directory);var files=new Dictionary<string,byte[]>(StringComparer.Ordinal);long total=0;
        void Read(string current)
        {
            NoLinkedAncestors(current);
            foreach(string path in Directory.EnumerateFileSystemEntries(current))
            {
                var attributes=File.GetAttributes(path);if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked original export member is not admitted.");
                if((attributes&FileAttributes.Directory)!=0){Read(path);continue;}
                long length=new FileInfo(path).Length;total+=length;if(length>128*1024*1024||total>512*1024*1024||files.Count>=4096)throw new IOException("Export readback exceeds bounded original bundle limits.");
                files.Add(SurveyorSaveBytes.Clean(Path.GetRelativePath(root,path).Replace('\\','/')),File.ReadAllBytes(path));
            }
        }
        Read(root);return files;
    }
    public void PublishNewDirectory(string staging, string destination)
        => MoveNewDirectory98(staging, destination);

    internal static void MoveNewDirectory98(string staging, string destination)
    {
        string parent = Path.GetDirectoryName(Path.GetFullPath(destination))!;
        ReadOnlySpan<int> retryDelayMs = [15, 40, 100, 200];
        for (int attempt = 0; ; attempt++)
        {
            NoLinkedAncestors(staging);
            NoLinkedAncestors(parent);
            if (File.Exists(destination) || Directory.Exists(destination))
                throw new IOException("Preserve existing output: " + destination);
            try
            {
                Directory.Move(staging, destination);
                return;
            }
            catch (Exception error) when (OperatingSystem.IsWindows() && attempt < retryDelayMs.Length &&
                error is (IOException or UnauthorizedAccessException) &&
                unchecked((uint)error.HResult) is (0x80070005 or 0x80070020 or 0x80070021) &&
                Directory.Exists(staging) && !File.Exists(destination) && !Directory.Exists(destination))
            {
                // A transient reader can hold the staged tree open. Keep the
                // verified staging bytes and retry only the same atomic rename.
                Thread.Sleep(retryDelayMs[attempt]);
            }
        }
    }
}

public sealed record SurveyorSaveArtifactReceipt(string Destination,string BundleFingerprint,SurveyorNativeKuid RouteId,SurveyorNativeKuid SessionId,bool ArtifactOnly=true)
{
    internal string? EnvelopeManifestSha25698 { get; init; }
}
public sealed class SurveyorSaveArtifactException : IOException
{
    public string StagingDirectory {get;}
    public string Destination {get;}
    public string Phase {get;}
    public bool PublicationAttempted {get;}
    public bool DestinationMayExist {get;}
    internal SurveyorSaveArtifactException(string stage,string destination,string phase,bool attempted,bool mayExist,Exception inner)
        :base("Original artifact export failed at "+phase+"; retain staging/destination evidence and do not mark native save complete.",inner)
    {StagingDirectory=stage;Destination=destination;Phase=phase;PublicationAttempted=attempted;DestinationMayExist=mayExist;}
}

public static class SurveyorSaveExport
{
    private static void Verify(SurveyorSavePlan plan,IReadOnlyDictionary<string,byte[]> actual,SurveyorNativeCatalog originalCatalog
#if TRAINZLAB_SURVEYOR_90S1
        ,SurveyorBoardSave22? construction22=null
#endif
        )
    {
#if TRAINZLAB_SURVEYOR_90S1
        if(construction22 is not null){construction22.VerifyReadback(actual);actual=SurveyorBoardConstruction22.NativeFiles(actual);}
#endif
        plan.VerifyReadbackBytes98(actual);
        if(SurveyorSaveBytes.BundleHash(actual)!=plan.ResultFingerprint)throw new IOException("Original export bundle fingerprint mismatch.");
        var decoded=new SurveyorNativeRoute(actual,originalCatalog,plan.RouteOnly98);
        if(decoded.RouteId!=plan.RouteId||decoded.SessionId!=plan.SessionId||decoded.SessionConfig.ReadKuid("map-kuid")!=decoded.RouteId)throw new IOException("Original export content/map-link identity readback mismatch.");
    }
    /// <summary>Owner thread, no await/background save. Revalidate actual current
    /// source/participants before staging and immediately before no-replace move.
    /// Receipt is artifact evidence ONLY, never native assetdb/OSdurability proof.</summary>
    public static SurveyorSaveArtifactReceipt ExportNew(SurveyorSaveSession session,SurveyorSavePlan plan,SurveyorNativeCatalog originalCatalog,string freshDestination,CancellationToken cancellation=default,ISurveyorSaveArtifactStorage? artifactStorage=null
#if TRAINZLAB_SURVEYOR_90S1
        ,SurveyorBoardSave22? construction22=null
#endif
        )
    {
        var storage=artifactStorage??new SurveyorSaveArtifactFileSystem();string destination=Path.GetFullPath(freshDestination),parent=Path.GetDirectoryName(destination)??throw new ArgumentException("Export parent missing.");
        session.VerifyStillCurrent(plan);cancellation.ThrowIfCancellationRequested();_=plan.ReadOriginalBundle(originalCatalog);
        if(storage.Exists(destination))throw new IOException("Do not overwrite an existing original export.");
        var files=plan.EncodeFiles();if(files.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=files.Count)throw new IOException("Original export has case-aliased filesystem members.");
#if TRAINZLAB_SURVEYOR_90S1
        if(construction22 is not null){plan.VerifyBoardConstruction98(construction22);if(files.ContainsKey(SurveyorBoardConstruction22.RelativeFile))throw new IOException("Construction dependency is not a native file participant.");files=files.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);((Dictionary<string,byte[]>)files).Add(SurveyorBoardConstruction22.RelativeFile,construction22.Encode());}
#endif
        string stage=Path.Combine(parent,".surveyor-compose-"+Guid.NewGuid().ToString("N")),phase="create-stage";bool attempted=false;
        try
        {
            storage.CreateNewDirectory(stage);
            foreach(var pair in files.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                cancellation.ThrowIfCancellationRequested();phase="write:"+pair.Key;
                storage.WriteNewAndFlush(Path.Combine(stage,pair.Key.Replace('/',Path.DirectorySeparatorChar)),pair.Value);
            }
            phase="staged-readback";Verify(plan,storage.ReadFiles(stage),originalCatalog
#if TRAINZLAB_SURVEYOR_90S1
                ,construction22
#endif
                );
            phase="final-owner-guard";session.VerifyStillCurrent(plan);cancellation.ThrowIfCancellationRequested();
#if TRAINZLAB_SURVEYOR_90S1
            if (construction22 is not null) plan.VerifyBoardConstruction98(construction22);
#endif
            phase="publish-new-directory";attempted=true;storage.PublishNewDirectory(stage,destination);
            phase="published-readback";Verify(plan,storage.ReadFiles(destination),originalCatalog
#if TRAINZLAB_SURVEYOR_90S1
                ,construction22
#endif
                );
            phase="published-owner-guard";session.VerifyStillCurrent(plan);
#if TRAINZLAB_SURVEYOR_90S1
            if (construction22 is not null) plan.VerifyBoardConstruction98(construction22);
#endif
            return new(destination,plan.ResultFingerprint,plan.RouteId,plan.SessionId);
        }
        catch(Exception error)
        {
            bool mayExist=attempted;try{mayExist|=storage.Exists(destination);}catch{mayExist=true;}
            throw new SurveyorSaveArtifactException(stage,destination,phase,attempted,mayExist,error);
        }
    }
}
