using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class RoutePreparation926
{
    internal static int Workers => Environment.GetEnvironmentVariable("TRAINZLAB_LOAD_SERIAL926")=="1"
        ?1:Math.Max(1,Math.Min(Environment.ProcessorCount,8));
    private static readonly AsyncLocal<string?> CacheRoot=new();
    internal static bool AllowPreparedGeometry97f11 => CacheRoot.Value is not null;
    internal static string? StateRoot97f11{get;private set;}
    internal static IDisposable Scope(string? stateDirectory,bool allowCache=true)
    {
        var prior=CacheRoot.Value;
        string root=stateDirectory??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TrainzLab");
        if(stateDirectory is not null||StateRoot97f11 is null)StateRoot97f11=root; // build97-fix11 v2: device pack cache
        CacheRoot.Value=allowCache?PlayerDataLayout98.Cache(root, "prepared-routes926"):null;
        return new Restore(()=>CacheRoot.Value=prior);
    }
    private sealed class Restore(Action action):IDisposable{public void Dispose()=>action();}
    private static readonly ConditionalWeakTable<SceneAssets,Key> Keys=new();
    private sealed record Key(string Value);
    private const long MaxEntry=512L*1024*1024,MaxCache=640L*1024*1024; // build97-fix3: Rosworth fits (was 128/384 MB)
    private static string Fingerprint(SceneAssets assets)
        =>Keys.GetValue(assets,a=>
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(Encoding.UTF8.GetBytes("terrain926/2:"+typeof(RoutePreparation926).Module.ModuleVersionId));
            string map=Path.Combine(a.AssetsDir,"maps",a.MapId),catalog=Path.Combine(a.AssetsDir,"catalog");
            var paths=Directory.EnumerateFiles(map,"*",SearchOption.TopDirectoryOnly)
                .Where(p=>Path.GetExtension(p)is ".bin"or".json"or".trk")
                .Concat(Directory.EnumerateFiles(catalog,"*.json"))
                .Append(Path.Combine(catalog,"meshes.bin")).Distinct().Order(StringComparer.Ordinal);
            foreach(string path in paths)
            {
                GpuUploadQueue.CheckColdCancellation922();
                // build94-fix1: key each input by name, size and write time instead of hashing ~60 MB of map/catalogue
                // bytes on every load; replacing any input file still changes the key.
                var info94=new FileInfo(path);
                hash.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(a.AssetsDir,path)));
                hash.AppendData(BitConverter.GetBytes(info94.Length));hash.AppendData(BitConverter.GetBytes(info94.LastWriteTimeUtc.Ticks));
            }
            return new(Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        }).Value;

    internal static (float[] Vertices,uint[] Indices) Terrain(SceneAssets assets,
        Func<(float[] Vertices,uint[] Indices)> build)
    {
        // Editor loads enter Scope(...,allowCache:false). Compiling the editor
        // feature must not disable the existing Driver cache for every route.
        string? directory=CacheRoot.Value;if(directory is null)return build();
        string? path=null,key=null;var timer=Stopwatch.StartNew();
        try
        {
            key=Fingerprint(assets);Directory.CreateDirectory(directory);
            path=Path.Combine(directory,assets.MapId+"-"+key+".terrain926");
            if(File.Exists(path))
            {
                using var file=File.OpenRead(path);using var reader=new BinaryReader(file,Encoding.UTF8,true);
                if(Encoding.ASCII.GetString(reader.ReadBytes(8))!="TERR9261"||Encoding.ASCII.GetString(reader.ReadBytes(64))!=key)throw new InvalidDataException("Prepared terrain identity");
                int nv=reader.ReadInt32(),ni=reader.ReadInt32();
                if(nv<0||ni<0||(long)nv*4+(long)ni*4>MaxEntry||nv%12!=0||ni%3!=0)throw new InvalidDataException("Prepared terrain extent");
                byte[] expected=reader.ReadBytes(32);if(expected.Length!=32)throw new EndOfStreamException();
                var v=new float[nv];var i=new uint[ni];
                using(var zip=new DeflateStream(file,CompressionMode.Decompress,true))
                {zip.ReadExactly(MemoryMarshal.AsBytes(v.AsSpan()));zip.ReadExactly(MemoryMarshal.AsBytes(i.AsSpan()));if(zip.ReadByte()!=-1)throw new InvalidDataException("Prepared terrain trailer");}
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);AppendGeometryBytes(hash, MemoryMarshal.AsBytes(v.AsSpan()));AppendGeometryBytes(hash, MemoryMarshal.AsBytes(i.AsSpan()));
                if(!hash.GetHashAndReset().AsSpan().SequenceEqual(expected)||i.Any(index=>index>=v.Length/12))throw new InvalidDataException("Prepared terrain checksum/index");
                file.Dispose();File.SetLastWriteTimeUtc(path,DateTime.UtcNow);
                Console.WriteLine($"loading: prepared terrain cache hit {assets.MapId}: {timer.Elapsed.TotalMilliseconds:F1} ms");return(v,i);
            }
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException or System.Security.SecurityException or NotSupportedException)
        {Console.WriteLine("loading: prepared terrain cache refused: "+error.Message);if(path is not null)try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}
        var result=build();
        if(path is null||key is null||(long)result.Vertices.Length*4+(long)result.Indices.Length*4>MaxEntry)
        {Console.WriteLine($"loading: prepared terrain cache bypassed {assets.MapId}: output exceeds bounded entry or cache unavailable");return result;}
        string temporary=path+".tmp-"+Guid.NewGuid().ToString("N");
        try
        {
            if(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(directory))!).AvailableFreeSpace<512L*1024*1024)return result;
            GpuUploadQueue.CheckColdCancellation922();using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            AppendGeometryBytes(hash, MemoryMarshal.AsBytes(result.Vertices.AsSpan()));AppendGeometryBytes(hash, MemoryMarshal.AsBytes(result.Indices.AsSpan()));
            using(var file=File.Create(temporary))
            {
                using(var writer=new BinaryWriter(file,Encoding.UTF8,true))
                {writer.Write(Encoding.ASCII.GetBytes("TERR9261"+key));writer.Write(result.Vertices.Length);writer.Write(result.Indices.Length);writer.Write(hash.GetHashAndReset());}
                using(var zip=new DeflateStream(file,CompressionLevel.Fastest,true))
                {zip.Write(MemoryMarshal.AsBytes(result.Vertices.AsSpan()));zip.Write(MemoryMarshal.AsBytes(result.Indices.AsSpan()));}
            }
            GpuUploadQueue.CheckColdCancellation922();File.Move(temporary,path,true);long bytes=0;
            foreach(var cached in new DirectoryInfo(directory).EnumerateFiles("*.terrain926").OrderByDescending(f=>f.LastWriteTimeUtc))
            {bytes+=cached.Length;if(bytes>MaxCache&&cached.FullName!=Path.GetFullPath(path)){bytes-=cached.Length;cached.Delete();}}
            Console.WriteLine($"loading: prepared terrain cache stored {assets.MapId} ({new FileInfo(path).Length} bytes)");
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException)
        {Console.WriteLine("loading: prepared terrain cache write skipped: "+error.Message);}
        finally{if(File.Exists(temporary))try{File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}}
        return result;
    }

    internal static void AppendGeometryBytes(IncrementalHash digest, ReadOnlySpan<byte> bytes)
    {
        // The Android digest bridge allocates a Java byte array per append.
        // Stream the same bytes through SHA-256 in bounded blocks.
        const int blockSize = 1024 * 1024;
        while (bytes.Length > blockSize)
        {
            digest.AppendData(bytes[..blockSize]);
            bytes = bytes[blockSize..];
        }
        digest.AppendData(bytes);
    }

    internal sealed class Joined<T>:IDisposable
    {
        private readonly Task<T> task;
        internal Joined(Func<T> factory)=>task=Workers>1?Task.Run(factory):Task.FromResult(factory());
        internal T Result=>task.GetAwaiter().GetResult();
        public void Dispose(){try{task.GetAwaiter().GetResult();}catch{ /* caller's Result publishes failures; disposal only joins */ }}
    }
}

public static partial class SplineBuilder
{
    [ThreadStatic] private static RoadBatch926? _roadBatch926;
    private sealed class RoadBatch926(SplineBuildStats owner,TerrainData terrain):IDisposable
    {
        private sealed record Job(Action<SplineBuildStats> Work,int Material,Vector3 Origin,int RowIndex);
        private readonly List<Job> jobs=[];
        internal void Add(Action<SplineBuildStats> work,int material,Vector3 origin)
        {jobs.Add(new(work,material,origin,owner.CorridorRows.Count));if(jobs.Count>=Math.Max(2,RoutePreparation926.Workers*2))Flush();}
        internal void Flush()
        {
            if(jobs.Count==0)return;var results=new SplineBuildStats[jobs.Count];
            System.Threading.Tasks.Parallel.For(0,jobs.Count,new ParallelOptions{MaxDegreeOfParallelism=RoutePreparation926.Workers,CancellationToken=GpuUploadQueue.ColdToken926},
                ()=>terrain.IndexHeightSamples20261106(),(i,_,scope)=>
                {GpuUploadQueue.CheckColdCancellation922();var stats=new SplineBuildStats();jobs[i].Work(stats);results[i]=stats;return scope;},scope=>scope.Dispose());
            int inserted=0;
            for(int i=0;i<jobs.Count;i++)
            {
                var job=jobs[i];var stats=results[i];var src=stats.CompletedRoadPiece926(job.Material);
                var dst=owner.BentBucket(job.Material,job.Origin);uint start=(uint)(dst.V.Count/8);
                dst.V.AddRange(src.V);foreach(uint index in src.I)dst.I.Add(index+start);
                owner.RoadTerrainPartitionedFaces+=stats.RoadTerrainPartitionedFaces;
                owner.RoadTerrainFallbackFaces+=stats.RoadTerrainFallbackFaces;
                if(stats.RoadTerrainFallbackMaxAreaM2>owner.RoadTerrainFallbackMaxAreaM2)
                {owner.RoadTerrainFallbackMaxAreaM2=stats.RoadTerrainFallbackMaxAreaM2;owner.RoadTerrainFallbackMaxPosition=stats.RoadTerrainFallbackMaxPosition;}
                owner.CorridorBentChecked+=stats.CorridorBentChecked;owner.CorridorBentInside+=stats.CorridorBentInside;
                owner.CorridorRows.InsertRange(job.RowIndex+inserted,stats.CorridorRows);inserted+=stats.CorridorRows.Count;
            }
            jobs.Clear();
        }
        public void Dispose()=>Flush();
    }
}

public sealed partial class TrainzLabWindow
{
    // Ordered readiness transitions, rather than one final multi-second UI call.
    // No physics, session clock or fake world frame is advanced while loading.
    private bool AdvanceStartup926(ShellLoad load,Scene prepared)
    {
        var assets=prepared.Assets;var watch=Stopwatch.StartNew();
        using var names = PreparedGeometry97f11.ShareMapNames(assets);
        switch(load.StartupPhase926)
        {
            case 0:
                _scene=prepared;_scene.SurveyorScenery?.AdoptForDesktopPublication();DebugLog.Map=assets.MapId;
                ApplyUserNativeScenery93(_scene);
                using(new LoadTiming("world start debug route")){RefreshDebugRoute();}
                _renderer = load.TakePreparedRenderer97f11() ?? new Renderer { StructuresOnly = _options.StructuresOnly };
                ApplyAdvancedRenderSettings136();
                using(new LoadTiming("world start junction overlay")){InitJunctionOverlay();}
                using(new LoadTiming("world start environment")){InitEnvironmentFromSource();}
                load.RendererMs926=watch.Elapsed.TotalMilliseconds;
                _camera=new Camera(_scene.TerrainCentre+new Vector3(900f,760f,900f),0f,-.5f){Near=_options.CameraNear};
                _camera.LookAt(_scene.TerrainCentre);_cameraService.Adopt(_camera);ResetFreeCameraState();
#if TRAINZLAB_SURVEYOR_90S1
                if(EnterLoadedSurveyor90())return false;
#endif
                break;
            case 1:
                if (OperatingSystem.IsWindows() && _browserPendingRestore is null &&
                    load.Session?.Id == RosworthFreeDrive922.SessionId && PreparedGeometry97f11.IsImmutableDriver(assets))
                    NativeSessionTriggers.PrepareMapRanges98(assets,load.Cancel.Token);
                _consistIndex=_scene!.Consists.Count>0?Math.Clamp(_options.Consist,0,_scene.Consists.Count-1):0;
                TeleportToConsist();_sim=_scene.ViewerSim;_network=_sim?.Network;
                using(new LoadTiming("world start driver assignments")){InitDriverAssignments();}
                ResetDriverChase();
                if (assets.MapId == NativeRouteContent111.Rosworth && PreparedGeometry97f11.IsImmutableDriver(assets))
                    load.PrepareLighting97f11(_scene);
                using(new LoadTiming("world start identity pool")){SeedIdentityPoolFromArtifact();}
                break;
            case 2:
                try
                {
                    using var timing = new LoadTiming("world start audio");
                    _audio = load.TakePreparedAudio97f11();
                    if (_audio is null) _audio = new AudioEngine(_options.AssetsDir);
                    else _audio.ActivateAudio97f11();
                    _audio.BindPreparedVehicleAudio98(assets.PreparedVehicles98);
                    _audio.BindNorthbayJunctionAudio98(assets);
                    _audio.SetMasterVolume(_shellSettings.SoundVolume);
                    _audio.SetSpatialSound(_shellSettings.Sound3D);
                }
                catch(Exception e){DebugLog.Add(DebugSeverity.Warning,"shell-audio","audio unavailable: "+e.Message);}
                using(new LoadTiming("world start turntables")){InitTurntableRuntime();}
                _sourceDriverContext83=load.Session?.RouteQuickDrive115==true||load.Session?.AuthoredProfileId is not null||_browserPendingRestore is not null||_options.VmStaticsPath is not null;
                break;
            case 3:
                using(new LoadTiming("world start script host")){if(_options.Vm)StartGslHost();}
                using(new LoadTiming("world start horns")){RefreshTrainHorns();}
                break;
            case 4:
                using(new LoadTiming("world start native world")){StartNativeNormalWorld(NativeNormalSessionOrigin.Fresh);}
                break;
            case 5:
                RequireUserPairedSceneryConsumers93();
                // Native completion seals the user lease; it does not register
                // rules. This existing API resolves the verified base selection
                // through the user context to its projected GUID/profile data.
                if(_browserPendingRestore is null||_gslHost is not{IsInProcess83:true}||assets.RouteQuickDrive115 is not null)
                    using(new LoadTiming("world start session profile")){RegisterSelectedAuthoredProfile();}
                ApplyUserOverlayAfterRegistration93();
#if TRAINZLAB_SURVEYOR_90S1
                ApplyClassicLocalSessionEnvironment98();
#endif
                _gslHost?.AdoptGameplayAchievements83();using(new LoadTiming("world start settings")){ApplyShellSettings();}
                if (_browserPendingRestore is null && _driverCameraMode == "Chase view")
                {
                    UpdateDriverCamera();
                    PublishCameraOwner();
                }
                // Same eventual audio owners, at their real readiness boundary.
                // Restores wait until their checkpoint replaces the constructor state.
                if(_browserPendingRestore is null&&_audio is not null&&_sim is not null&&_camera is not null)
                {
                    if(_trainAudio is not null){_trainAudio.Suppressed=NativeAudioOwner?.Ownership.LegacySuppressed??NativeAudioClasses.None;_trainAudio.Update(0f,_sim,_camera.Position);}
                    _audio.SetListener(_camera.Position,_camera.Forward,Vector3.UnitY);_audio.Tick(0f);
                    DebugLog.Add(DebugSeverity.Info,"shell-load","ready world audio serviced before Driver reveal; no simulation step");
                }
                break;
            default:
                load.CompleteLighting97f11();
                load.CompleteFirstWorld97f11();
                if (assets.MapId == NativeRouteContent111.Rosworth && PreparedGeometry97f11.IsImmutableDriver(assets) &&
                    _camera is { } firstCamera)
                    _renderer?.BeginInitialSceneryView97f11(firstCamera);
                return true;
        }
        if (load.StartupPhase926 >= 1 && assets.MapId == "rosworth-vale-sp2" &&
            PreparedGeometry97f11.IsImmutableDriver(assets) && _renderer is { } renderer && _camera is { } camera &&
            ClientSize.X > 0 && ClientSize.Y > 0)
        {
            using var timing = new LoadTiming("initial scenery admission");
            load.RoamingApproach97f11 ??= PreviewRoamingApproach97f11(camera);
            if (load.StartupPhase926 == 1 && load.Session?.Id == RosworthFreeDrive922.SessionId &&
                _browserPendingRestore is null && !FreeCameraActive)
                load.FleetApproach98 = TryPreviewRosworthFleetView98(prepared, camera);
            float aspect = ClientSize.X / (float)ClientSize.Y;
            renderer.PrepareInitialScenery97f11(prepared, camera, aspect, load.RoamingApproach97f11,
                load.StartupPhase926 > 1 ? load.FleetApproach98 : null);
            if (load.StartupPhase926 == 1 && OperatingSystem.IsWindows() && _browserPendingRestore is null &&
                load.Session?.Id == RosworthFreeDrive922.SessionId && prepared.Boards97f1 is { } boards)
                renderer.PrepareInitialTerrainBoards98(boards, camera, aspect, load.Cancel.Token);
        }
        // The scene's main upload queue has drained. Only the texture work
        // overlaps these phases. Fleet placement still waits for Driver Setup.
        PrewarmLoadingRosworthFleet98(load, prepared);
        load.StartupPhase926++;load.Stage="Preparing world "+load.StartupPhase926+"/6";
        DebugLog.Add(DebugSeverity.Info,"shell-load",$"startup phase {load.StartupPhase926}/6: {watch.Elapsed.TotalMilliseconds:F1} ms");
        return false;
    }
}
