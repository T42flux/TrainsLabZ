using global::Android.App;
using global::Android.Content;
using global::Android.Content.PM;
using global::Android.OS;
using global::Android.Views;
using global::Android.Widget;
using System.Text.Json;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;
using TrainzLab.Engine.Android;
using TrainzLab.Platform.Android;
using TrainzLab.Platform.Android.Integration;

namespace TrainzLab.AndroidApplication;

/// <summary>Concrete launcher for the SOURCE-PORTED existing shell. No external
/// presenter or parallel Scene factory. It uses the actual menu/source-session/
/// driving/full-save orchestration in TrainzLabWindow.</summary>
[Activity(Name="org.trainslabz.game.MainActivity",Label="Trainz Simulator HD 64",MainLauncher=true,Exported=true,
    ScreenOrientation=ScreenOrientation.SensorLandscape,
    ConfigurationChanges=ConfigChanges.Orientation|ConfigChanges.ScreenSize)]
public sealed partial class AndroidShellActivity : Activity
{
    public sealed record Bootstrap(int Version,string Mode,string ContentIndex,string ContentSha256,long MaximumContentBytes,
        string? PackageMap=null,string? PackageMapSha256=null);
    private readonly CancellationTokenSource _destroy=new();
    private AndroidGameSurfaceView? _view;
    private AndroidShellFrameConsumer? _consumer;
    private bool _resumed,_destroyed;
    private string _clipboard="";
    private static int _hardlinksUnavailable;
    private TextView? _startupText;
    private BackCallback98? _systemBack98;
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        _localKuidPickerPending98 = state?.GetBoolean(LocalKuidPickerState98) == true;
        _localKuidFolderPending98 = state?.GetBoolean(LocalKuidFolderState98) == true;
        RequestWindowFeature(WindowFeatures.NoTitle);
        Window?.SetFlags(WindowManagerFlags.Fullscreen,WindowManagerFlags.Fullscreen);
        if (!RestoreFatalScreen98(state)) StartGame98();
    }
    private void StartGame98()
    {
        try
        {
            if (_resumed) Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
            ShowStartup98();
            _ = LoadAsync();
        }
        catch (Exception error) { ShowCaughtFailure98("Startup", error); }
    }
    private void ShowStartup98()
    {
        // build94: main menu background + "Scanning installed content..." instead of a white screen with counters.
        var startupRoot94=new global::Android.Widget.FrameLayout(this);
        startupRoot94.SetBackgroundColor(global::Android.Graphics.Color.Rgb(16,38,52));
        try
        {
            using var background94=Assets!.Open("startup/menu_bg.jpg");
            var bitmap94=global::Android.Graphics.BitmapFactory.DecodeStream(background94);
            if(bitmap94 is not null)
            {
                var image94=new global::Android.Widget.ImageView(this);image94.SetImageBitmap(bitmap94);
                image94.SetScaleType(global::Android.Widget.ImageView.ScaleType.CenterCrop!);
                startupRoot94.AddView(image94,new global::Android.Widget.FrameLayout.LayoutParams(-1,-1));
            }
        }
        catch(Java.IO.IOException){}
        _startupText=new TextView(this){Text="Scanning installed content..."};
        _startupText.SetTextColor(global::Android.Graphics.Color.White);
        _startupText.SetShadowLayer(6f,1.5f,1.5f,global::Android.Graphics.Color.Black);
        _startupText.SetTextSize(global::Android.Util.ComplexUnitType.Sp,20f);
        _startupText.Gravity=global::Android.Views.GravityFlags.Center;
        var textLayout94=new global::Android.Widget.FrameLayout.LayoutParams(-1,-2,global::Android.Views.GravityFlags.Bottom|global::Android.Views.GravityFlags.CenterHorizontal);
        textLayout94.BottomMargin=(int)(48*(Resources?.DisplayMetrics?.Density??2f));
        startupRoot94.AddView(_startupText,textLayout94);
        SetContentView(startupRoot94);
    }
    private async Task LoadAsync()
    {
        try
        {
            var assets=new AndroidAssetStorage(Assets!);
            Bootstrap boot;
            using(var input=assets.OpenRead("android-bootstrap.json"))
                boot=await JsonSerializer.DeserializeAsync<Bootstrap>(input,cancellationToken:_destroy.Token)
                    ??throw new InvalidDataException("Missing real packaged content bootstrap.");
            string files=FilesDir?.AbsolutePath??throw new IOException("No application-private storage.");
            if(boot.Version!=1||boot.Mode is not ("external-app-files-v1" or "packaged-v1"))
                throw new InvalidDataException("Unsupported real-content bootstrap mode/version.");
            // Capture Android Context paths on UI before the worker; the worker
            // verifies actual bytes without Android/JNI calls or a corpus copy.
            string? external=boot.Mode=="external-app-files-v1"?GetExternalFilesDir(null)?.AbsolutePath:null;
            if(boot.Mode=="external-app-files-v1"&&external is null)throw new IOException("App-scoped external storage is unavailable.");
            var token=_destroy.Token;
            string? bootIdentity=null;
            try
            {
                // App-process API read, not a phone query by the worker. Unknown
                // or denied identity falls back to full content verification.
                int bootCount=global::Android.Provider.Settings.Global.GetInt(ContentResolver,"boot_count",-1);
                if(bootCount>=0)bootIdentity="android-boot-count-v1:"+bootCount;
            }
            catch(Exception error) when(error is Java.Lang.SecurityException or System.Security.SecurityException)
            {global::Android.Util.Log.Warn("TrainzLab.Startup","Boot identity unavailable; conservative verification: "+error.GetType().Name);}
            var uiProgress=new Progress<VerifiedContentDeployment.Progress>(p=>
            {
                if(_destroyed||_view is not null||_startupText is null)return;
                _startupText.Text="Scanning installed content"+new string('.',1+(int)(p.ElapsedSeconds*2)%3);
            });
            string? lastPhase=null;
            var deploymentOptions=new VerifiedContentDeployment.Options(bootIdentity,p=>
            {
                ((IProgress<VerifiedContentDeployment.Progress>)uiProgress).Report(p);
                if(p.Phase!=lastPhase)
                {lastPhase=p.Phase;global::Android.Util.Log.Info("TrainzLab.Startup",$"{p.Phase}: files={p.CompletedFiles}/{p.TotalFiles} bytes={p.ProcessedBytes}/{p.TotalBytes} elapsed={p.ElapsedSeconds:F3}s");}
            },TryCreateVerifiedHardLink,SameFile);
            var deployment=await Task.Run(()=>
            {
                TrainzLab.Platform.IContentStorage packaged=assets;
                if(boot.PackageMap is not null||boot.PackageMapSha256 is not null)
                {
                    if(boot.Mode!="packaged-v1"||boot.ContentIndex!="content-index.json"||
                        boot.PackageMap!="content-package-map.json"||boot.PackageMapSha256 is null)
                        throw new InvalidDataException("Invalid compact package bootstrap.");
                    byte[] ReadInternal(string name)
                    {
                        using var input=assets.OpenRead(name);using var memory=new MemoryStream();byte[] buffer=new byte[65536];int count;
                        while((count=input.Read(buffer))>0)
                        {token.ThrowIfCancellationRequested();if(memory.Length+count>16*1024*1024)throw new InvalidDataException("Compact metadata exceeds16MiB.");memory.Write(buffer,0,count);}
                        return memory.ToArray();
                    }
                    packaged=new CompactPackageStorage(assets,ReadInternal(boot.ContentIndex),boot.ContentSha256,
                        ReadInternal(boot.PackageMap),boot.PackageMapSha256);
                }
                return boot.Mode=="external-app-files-v1"
                ? VerifiedExternalCorpus.Verify(assets,VerifiedExternalCorpus.EpochRoot(external!,boot.ContentSha256),
                    boot.ContentIndex,boot.ContentSha256,boot.MaximumContentBytes,token)
                : VerifiedContentDeployment.DeployAppFolders(packaged,files,
                    boot.ContentIndex,boot.ContentSha256,boot.MaximumContentBytes,token,deploymentOptions);
            },token);
            if(_destroyed||IsFinishing||_failure98 is not null)return;
            if(deployment.Io is {} io)
                global::Android.Util.Log.Info("TrainzLab.Startup",$"Content only: policy={io.Policy}; sourceRead={io.SourceBytesRead}; existingRead={io.ExistingBytesRead}; filesChecked={io.MetadataFilesChecked}; uniqueBlobs={io.UniqueBlobsCopied}; linkedAliases={io.HardlinkedAliases}; fallbackAliasRead={io.LocalAliasBytesRead}; bufferedFlushes={io.BufferedFileFlushes}; durableReceiptFlushes={io.DurableReceiptFlushes}; elapsed={io.ElapsedSeconds:F3}s");
            AndroidAppContext.Install(deployment.Root);
            // Application-process configuration only; no workstation environment
            // or original application's content/state is touched.
            System.Environment.SetEnvironmentVariable("TRAINZLAB_COMPILED_BRIDGE",deployment.BridgeRoot);
            // Build 98: writable data lives in files/UserData like the original's UserData folder. The older
            // files/state stays where it is; the game copies it into UserData once, verified, and keeps it.
            string userData=Path.Combine(files,"UserData");
            Directory.CreateDirectory(Path.Combine(userData,"logs"));
            System.Environment.SetEnvironmentVariable("TRAINZLAB_LEGACY_STATE",Path.Combine(files,"state"));
            await Task.Run(() => TrainzLab.Assets.AssetLoader.ApplyAndroidLocalContentAtStartup98(deployment.AssetRoot, userData), token);
            if (_destroyed || IsFinishing || _failure98 is not null) return;
            RefreshClipboard();
            var metrics=Resources?.DisplayMetrics??throw new IOException("No Android display metrics.");
            var options=new EngineOptions{AssetsDir=deployment.AssetRoot,StateDir=userData,
                ShellMode=true,Vm=true,ShellWidth=metrics.WidthPixels,ShellHeight=metrics.HeightPixels,
                VmLogPath=Path.Combine(userData,"logs","gameplay.log"),
                PickLocalKuidPackage98=()=>RunOnUiThread(OpenLocalKuidPicker98)};
            AndroidGameSurfaceView? view=null;
            AndroidGraphicsSurface? actualSurface=null;
            var consumer=new AndroidShellFrameConsumer(options,()=>new(
                actualSurface??throw new InvalidOperationException("No actual Android EGL surface."),new AndroidClock(),
                ()=>RunOnUiThread(Finish),
                cursor=>RunOnUiThread(()=>
                {
                    if(_destroyed||view is null)return;
                    if(cursor==CursorState.Grabbed)
                    {
                        if(Build.VERSION.SdkInt<BuildVersionCodes.O)throw new NotSupportedException("Hardware relative pointer capture requires Android26+.");
                        view.RequestPointerCapture();
                    }
                    else if(Build.VERSION.SdkInt>=BuildVersionCodes.O)view.ReleasePointerCapture();
                }),
                ()=>Volatile.Read(ref _clipboard),
                value=>RunOnUiThread(()=>
                {
                    if(_destroyed||view is null||!ReferenceEquals(_view,view))return;
                    RunOptionalInputService98("Clipboard write",()=>
                    {
                        var manager=(ClipboardManager?)GetSystemService(ClipboardService)??throw new IOException("No Android clipboard service.");
                        manager.PrimaryClip=ClipData.NewPlainText("TrainsLabZ",value);_clipboard=value;
                    });
                }),
                interval=>(actualSurface??throw new InvalidOperationException("No EGL surface.")).SetSwapInterval(interval),
                ()=>new Vector2(metrics.Density,metrics.Density),
                size=>RunOnUiThread(()=>view?.Holder?.SetFixedSize(size.X,size.Y)),
                enabled=>RunOnUiThread(()=>
                {
                    if(_destroyed||view is null||!ReferenceEquals(_view,view))return;
                    RunOptionalInputService98("Soft keyboard",()=>view.SetTextInputEnabled(enabled));
                })));
            var attachment=new SurfaceAttachment(consumer,surface=>actualSurface=surface);
            view=AndroidGameSurfaceView.Create(this,attachment);
            view.RelativePointerMoved+=consumer.QueueRelativeMouse;
            view.TextCommitted+=consumer.QueueText;
            view.DeleteTextRequested+=backward=>
            {
                var key=backward?Keys.Backspace:Keys.Delete;
                consumer.QueueKey(key,0,0,true,false);consumer.QueueKey(key,0,0,false,false);
            };
            view.TextDoneRequested+=()=>{consumer.QueueKey(Keys.Enter,0,0,true,false);consumer.QueueKey(Keys.Enter,0,0,false,false);};
            consumer.BindInput(view.PointerQueue);
            view.GraphicsFailed+=Failed;
            _consumer=consumer;_view=view;_startupText=null;SetContentView(view);
            if(_failure98 is not null)return;
            EnsureSystemBack98();
            if(_resumed)view.ActivityResumed();
        }
        catch(System.OperationCanceledException)when(_destroyed){}
        catch(Exception error){if(!_destroyed)ShowCaughtFailure98("Startup",error);}
    }
    private const int LocalKuidPickerRequest98 = 0x4982;
    private const string LocalKuidPickerState98 = "trainz.local-kuid-picker";
    private const int LocalKuidFolderRequest98 = 0x4983;
    private const string LocalKuidFolderState98 = "trainz.local-kuid-folder";
    private bool _localKuidPickerPending98, _localKuidFolderPending98, _localKuidCopying98;

    private void OpenLocalKuidPicker98()
    {
        if (_destroyed || _view is null || _localKuidPickerPending98 || _localKuidFolderPending98 || _localKuidCopying98) return;
        using var choices = new AlertDialog.Builder(this);
        choices.SetTitle("Import local content");
        choices.SetItems(new[] { "Asset package (.tlkuid)", "Prepared folder (package.json)" },
            (sender, choice) => OpenLocalKuidSource98(choice.Which == 1));
        choices.Show();
    }

    private void OpenLocalKuidSource98(bool folder)
    {
        if (_destroyed || _view is null || _localKuidPickerPending98 || _localKuidFolderPending98 || _localKuidCopying98) return;
        try
        {
            using var picker = new Intent(folder ? Intent.ActionOpenDocumentTree : Intent.ActionOpenDocument);
            picker.AddFlags(ActivityFlags.GrantReadUriPermission);
            if (!folder)
            {
                picker.AddCategory(Intent.CategoryOpenable);
                picker.SetType("*/*");
            }
            _localKuidFolderPending98 = folder;
            _localKuidPickerPending98 = !folder;
            StartActivityForResult(picker, folder ? LocalKuidFolderRequest98 : LocalKuidPickerRequest98);
        }
        catch (Exception error) when (error is ActivityNotFoundException or global::Java.Lang.SecurityException)
        {
            _localKuidPickerPending98 = false;
            _localKuidFolderPending98 = false;
            ShowLocalKuidPickerFailure98(error);
        }
    }

    private async void FinishLocalKuidPicker98(Result result, Intent? data, bool folder)
    {
        if (_destroyed || !(folder ? _localKuidFolderPending98 : _localKuidPickerPending98)) return;
        _localKuidFolderPending98 = false;
        _localKuidPickerPending98 = false;
        if (result != Result.Ok) return;
        if (data?.Data is not { } uri)
        {
            ShowLocalKuidPickerFailure98(new IOException("The document picker returned no content URI."));
            return;
        }
        _localKuidCopying98 = true;
        try
        {
            var token = _destroy.Token;
            await Task.Run(() =>
            {
                if (folder) CopyPreparedKuidFolder98(uri, token);
                else CopyLocalKuidDocument98(uri, token);
            }, token);
            if (!_destroyed)
                Toast.MakeText(this, "Asset package queued. Restart TrainzLab to install it.", ToastLength.Long)?.Show();
        }
        catch (System.OperationCanceledException) when (_destroyed) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            global::Java.IO.IOException or global::Java.Lang.SecurityException or global::Java.Lang.IllegalArgumentException)
        {
            if (!_destroyed) ShowLocalKuidPickerFailure98(error);
        }
        finally { _localKuidCopying98 = false; }
    }

    private void CopyPreparedKuidFolder98(global::Android.Net.Uri uri, CancellationToken cancellation)
    {
        if (uri.Scheme != ContentResolver.SchemeContent)
            throw new InvalidDataException("The folder picker did not supply a document tree.");
        var resolver = ContentResolver ?? throw new IOException("The document provider is unavailable.");
        string rootId = global::Android.Provider.DocumentsContract.GetTreeDocumentId(uri)
            ?? throw new IOException("The prepared folder is unavailable.");
        string userData = Path.Combine(FilesDir?.AbsolutePath ?? throw new IOException("No application data folder."), "UserData");
        const string directoryMime = "vnd.android.document/directory";
        var children = new Dictionary<string, Dictionary<string, (string Name, string Id, string Mime)?>>(StringComparer.Ordinal);
        int listed = 0;

        Stream? OpenMember(string path)
        {
            string id = rootId;
            string[] parts = path.Split('/');
            for (int part = 0; part < parts.Length; part++)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!children.TryGetValue(id, out var entries))
                {
                    using var childUri = global::Android.Provider.DocumentsContract.BuildChildDocumentsUriUsingTree(uri, id);
                    using var cursor = resolver.Query(childUri, new[] { "document_id", "_display_name", "mime_type" },
                        null, null, null) ?? throw new IOException("The selected folder cannot be listed.");
                    entries = new(StringComparer.OrdinalIgnoreCase);
                    while (cursor.MoveToNext())
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (++listed > 32768) throw new InvalidDataException("The prepared folder has too many document entries.");
                        string? name = cursor.GetString(1);
                        string? childId = cursor.GetString(0);
                        string? mime = cursor.GetString(2);
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(childId) || string.IsNullOrEmpty(mime)) continue;
                        if (!entries.TryAdd(name, (name, childId, mime))) entries[name] = null;
                    }
                    children.Add(id, entries);
                }
                if (!entries.TryGetValue(parts[part], out var match)) return null;
                if (match is not { } node) throw new InvalidDataException($"Ambiguous prepared member {path}.");
                if (node.Name != parts[part] || (node.Mime == directoryMime) != (part < parts.Length - 1))
                    throw new InvalidDataException($"Unexpected prepared member {path}.");
                id = node.Id;
            }
            using var document = global::Android.Provider.DocumentsContract.BuildDocumentUriUsingTree(uri, id);
            return resolver.OpenInputStream(document);
        }

        TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
    }

    private void CopyLocalKuidDocument98(global::Android.Net.Uri uri, CancellationToken cancellation)
    {
        if (!string.Equals(uri.Scheme, ContentResolver.SchemeContent, StringComparison.Ordinal))
            throw new InvalidDataException("The file picker did not supply a document.");
        string folder = FilesDir?.AbsolutePath ?? throw new IOException("No application data folder.");
        foreach (string component in new[] { "UserData", "editing", "kuid-inbox" })
        {
            folder = Path.Combine(folder, component);
            Directory.CreateDirectory(folder);
            if ((File.GetAttributes(folder) & System.IO.FileAttributes.ReparsePoint) != 0)
                throw new IOException("The local asset inbox uses an unsupported folder alias.");
        }
        string name = Path.Combine(folder, Guid.NewGuid().ToString("N"));
        string temporary = name + ".copying";
        try
        {
            using (var input = ContentResolver?.OpenInputStream(uri) ?? throw new IOException("The document cannot be read."))
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[65536];
                long bytes = 0;
                int count;
                while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    cancellation.ThrowIfCancellationRequested();
                    bytes += count;
                    if (bytes > TrainzLab.Assets.LocalKuidPackage98.MaximumArchiveBytes)
                        throw new InvalidDataException("The asset package exceeds the 256 MiB limit.");
                    output.Write(buffer, 0, count);
                }
                if (bytes < 22) throw new InvalidDataException("The asset package is empty or incomplete.");
                output.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException error) { global::Android.Util.Log.Warn("TrainzLab.Import", error.ToString()); }
            catch (UnauthorizedAccessException error) { global::Android.Util.Log.Warn("TrainzLab.Import", error.ToString()); }
        }
    }

    private void ShowLocalKuidPickerFailure98(Exception error)
    {
        DebugLog.Add(DebugSeverity.Error, "local-asset-import", error.ToString());
        Toast.MakeText(this, "Could not queue the asset package. " + error.Message, ToastLength.Long)?.Show();
    }

    private void RefreshClipboard()
    {
        RunOptionalInputService98("Clipboard read",()=>
        {
            var manager=(ClipboardManager?)GetSystemService(ClipboardService);
            _clipboard=manager?.PrimaryClip is {ItemCount:>0} clip?clip.GetItemAt(0)?.CoerceToText(this)?.ToString()??"":"";
        });
    }
    private static void RunOptionalInputService98(string operation, Action run)
    {
        try { run(); }
        catch(Exception error) when(error is IOException or global::Android.OS.RemoteException or
            global::Java.Lang.SecurityException or global::Java.Lang.IllegalStateException or
            global::Java.Lang.UnsupportedOperationException)
        {
            global::Android.Util.Log.Warn("TrainzLab.Input", operation+": "+error);
        }
    }
    private static bool SameFile(string first,string second)
    {
        var a=global::Android.Systems.Os.Lstat(first)??throw new IOException("Actual source file stat unavailable.");
        var b=global::Android.Systems.Os.Lstat(second)??throw new IOException("Actual alias file stat unavailable.");
        return a.StDev==b.StDev&&a.StIno==b.StIno&&a.StSize==b.StSize;
    }
    private static bool TryCreateVerifiedHardLink(string canonical,string alias,long bytes)
    {
        if(Volatile.Read(ref _hardlinksUnavailable)!=0)return false;
        try
        {
            global::Android.Systems.Os.Link(canonical,alias);
            if(!SameFile(canonical,alias)||new FileInfo(alias).Length!=bytes)
                throw new IOException("Actual hardlink file identity/length mismatch.");
            return true;
        }
        catch(global::Android.Systems.ErrnoException error) when(
            error.Errno==global::Android.Systems.OsConstants.Exdev||error.Errno==global::Android.Systems.OsConstants.Eopnotsupp||
            error.Errno==global::Android.Systems.OsConstants.Enosys||error.Errno==global::Android.Systems.OsConstants.Eperm||
            error.Errno==global::Android.Systems.OsConstants.Eacces)
        {
            if(File.Exists(alias))throw new IOException("Failed hardlink left an ambiguous alias; epoch not publishable.",error);
            // Android policy can deny otherwise optional links. Cache only this
            // capability refusal, never a successful identity check or data hash.
            if(Interlocked.Exchange(ref _hardlinksUnavailable,1)==0)
                global::Android.Util.Log.Info("TrainzLab.Startup",$"Hardlinks unavailable (errno={error.Errno}); aliases use verified local copies.");
            return false; // Real cancellable copy+hash fallback, never a symlink.
        }
    }
    private bool QueueSystemBack98()
    {
        if (_failure98 is not null) return true;
        if(_consumer is not { } consumer||_view?.AcceptsKeyboardInput98!=true)return false;
        consumer.QueueKey(Keys.Escape,0,0,true,false);
        consumer.QueueKey(Keys.Escape,0,0,false,false);
        return true;
    }
    public override void OnBackPressed()
    {
        if(!QueueSystemBack98())base.OnBackPressed();
    }
    private void EnsureSystemBack98()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.Tiramisu || _systemBack98 is not null ||
            OnBackInvokedDispatcher is not { } dispatcher) return;
        var callback = new BackCallback98(() => QueueSystemBack98());
        try
        {
            dispatcher.RegisterOnBackInvokedCallback(global::Android.Window.IOnBackInvokedDispatcher.PriorityDefault, callback);
            _systemBack98 = callback;
        }
        catch
        {
            callback.Dispose();
            throw;
        }
    }
    private void RemoveSystemBack98()
    {
        if(Build.VERSION.SdkInt<BuildVersionCodes.Tiramisu||_systemBack98 is not { } callback)return;
        _systemBack98=null;
        OnBackInvokedDispatcher?.UnregisterOnBackInvokedCallback(callback);
        callback.Dispose();
    }
    private sealed class BackCallback98(Action invoke):Java.Lang.Object,global::Android.Window.IOnBackInvokedCallback
    {
        public void OnBackInvoked()=>invoke();
    }
    public override bool OnKeyDown(Keycode key,KeyEvent? e)
    {
        if(e is null||_consumer is null||_view?.AcceptsKeyboardInput98!=true)return base.OnKeyDown(key,e);
        RefreshClipboard();
        if(TryKey(key,out var mapped))
        {
            _consumer.QueueKey(mapped,e.ScanCode,Modifiers(e),true,e.RepeatCount>0);
            if(e.UnicodeChar>0&&!e.IsCtrlPressed&&!e.IsAltPressed)_consumer.QueueText(e.UnicodeChar);
            return true;
        }
        // Punctuation/non-Latin hardware text is genuine committed input too.
        if(e.UnicodeChar>0&&!e.IsCtrlPressed&&!e.IsAltPressed){_consumer.QueueText(e.UnicodeChar);return true;}
        return base.OnKeyDown(key,e);
    }
    public override bool OnKeyUp(Keycode key,KeyEvent? e)
    {
        if(e is not null&&_consumer is not null&&_view?.AcceptsKeyboardInput98==true&&TryKey(key,out var mapped))
        {_consumer.QueueKey(mapped,e.ScanCode,Modifiers(e),false,false);return true;}
        return base.OnKeyUp(key,e);
    }
    private static KeyModifiers Modifiers(KeyEvent e)=>(e.IsShiftPressed?KeyModifiers.Shift:0)|
        (e.IsCtrlPressed?KeyModifiers.Control:0)|(e.IsAltPressed?KeyModifiers.Alt:0);
    private static bool TryKey(Keycode key,out Keys result)
    {
        if(key>=Keycode.A&&key<=Keycode.Z){result=Keys.A+(key-Keycode.A);return true;}
        if(key>=Keycode.Num0&&key<=Keycode.Num9){result=Keys.D0+(key-Keycode.Num0);return true;}
        result=key switch{Keycode.DpadUp=>Keys.Up,Keycode.DpadDown=>Keys.Down,Keycode.DpadLeft=>Keys.Left,
            Keycode.DpadRight=>Keys.Right,Keycode.Enter=>Keys.Enter,Keycode.Del=>Keys.Backspace,
            Keycode.ForwardDel=>Keys.Delete,Keycode.Escape=>Keys.Escape,
            Keycode.MoveHome=>Keys.Home,Keycode.MoveEnd=>Keys.End,Keycode.PageUp=>Keys.PageUp,Keycode.PageDown=>Keys.PageDown,
            Keycode.F2=>Keys.F2,
            Keycode.Apostrophe=>Keys.Apostrophe,
            Keycode.Space=>Keys.Space,Keycode.Tab=>Keys.Tab,Keycode.ShiftLeft=>Keys.LeftShift,
            Keycode.ShiftRight=>Keys.RightShift,Keycode.CtrlLeft=>Keys.LeftControl,Keycode.CtrlRight=>Keys.RightControl,
            _=>Keys.Unknown};
        return result!=Keys.Unknown;
    }
    protected override void OnResume()
    {
        base.OnResume();
        _resumed = true;
        if (_failure98 is not null) return;
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        _view?.ActivityResumed();
    }
    protected override void OnPause(){_resumed=false;Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);try{_view?.ActivityPaused();}finally{base.OnPause();}}
    protected override void OnDestroy()
    {
        _destroyed=true;RemoveSystemBack98();Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);_destroy.Cancel();
        try{var view=_view;_view=null;if(view is not null){view.GraphicsFailed-=Failed;view.ActivityDestroyed();}}
        finally{_destroy.Dispose();base.OnDestroy();}
    }
    private sealed class SurfaceAttachment:IAndroidFrameConsumer,IAndroidActiveFrameConsumer,
        IAndroidFramePresentationOwner,IAndroidFrameConsumerShutdown,IDisposable
    {
        private readonly AndroidShellFrameConsumer _game;private readonly Action<AndroidGraphicsSurface> _attach;
        public bool PresentsFrames=>true;
        public SurfaceAttachment(AndroidShellFrameConsumer game,Action<AndroidGraphicsSurface> attach){_game=game;_attach=attach;}
        public void ContextCreated(AndroidGraphicsSurface surface){_attach(surface);_game.ContextCreated(surface);}
        public void SurfaceResized(TrainzLab.Platform.PixelSize size)=>_game.SurfaceResized(size);
        public void ActiveChanged(bool active)=>_game.ActiveChanged(active);
        public void Frame(double seconds)=>_game.Frame(seconds);
        public void ContextLost()=>_game.ContextLost();
        public void StopWhileContextCurrent()=>_game.StopWhileContextCurrent();
        public void Dispose()=>_game.Dispose();
    }
}

// Appended to AndroidShellActivity.cs by android_fatal_screen98.py before source pinning.
public sealed partial class AndroidShellActivity
{
    private const int FatalLogRequest98 = 0x4981;
    private const string FatalState98 = "trainz.fatal.";
    private AndroidFatalReport98? _failure98;
    private Button? _exportLogs98, _exitFailure98;
    private TextView? _exportStatus98;
    private bool _pickingFatalLog98;

    private void Failed(Exception error) => ShowCaughtFailure98("Game or graphics", error);

    private void ShowCaughtFailure98(string phase, Exception error)
    {
        global::Android.Util.Log.Error("TrainzLab", error.ToString());
        if (_destroyed || IsFinishing || _failure98 is not null) return;

        _failure98 = AndroidFatalReport98.FromException(phase, error);
        _startupText = null;
        var view = _view;
        _view = null;
        _consumer = null;
        Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        if (view is not null)
        {
            view.GraphicsFailed -= Failed;
            try { view.ActivityDestroyed(); }
            catch (Exception cleanup) { global::Android.Util.Log.Error("TrainzLab", cleanup.ToString()); }
        }
        ShowFatalScreen98();
    }

    private ISharedPreferences? CrashPreferences98() => GetSharedPreferences("trainz-fatal98", FileCreationMode.Private);

    private string? ReadCrashAcknowledgment98()
    {
        try { return CrashPreferences98()?.GetString("acknowledged", null); }
        catch (Exception error)
        {
            global::Android.Util.Log.Warn("TrainzLab", "Crash acknowledgment unavailable: " + error);
            return null;
        }
    }

    private AndroidFatalReport98? ReadPreviousCrash98()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.R) return null;
        try
        {
            if (GetSystemService(ActivityService) is not ActivityManager manager) return null;
            var previous = manager.GetHistoricalProcessExitReasons(PackageName, 0, 8)
                ?.FirstOrDefault(exit => exit.ProcessName == PackageName);
            if (previous is null) return null;
            string? kind = (ApplicationExitInfoReason)previous.Reason switch
            {
                ApplicationExitInfoReason.CrashNative => "Native crash",
                ApplicationExitInfoReason.Crash => "Unhandled application exception",
                _ => null
            };
            return AndroidFatalReport98.FromPreviousExit(kind, previous.Timestamp, previous.Pid,
                previous.Status, previous.Description, ReadCrashAcknowledgment98());
        }
        catch (Exception error)
        {
            global::Android.Util.Log.Warn("TrainzLab", "Android exit history unavailable: " + error);
            return null;
        }
    }

    private void LeaveFatalScreen98()
    {
        if (_failure98?.PreviousExit is not { } key)
        {
            Finish();
            return;
        }
        try
        {
            using var editor = CrashPreferences98()?.Edit();
            if (editor?.PutString("acknowledged", key)?.Commit() != true)
                global::Android.Util.Log.Warn("TrainzLab", "Could not acknowledge the previous crash in app preferences.");
        }
        catch (Exception error) { global::Android.Util.Log.Warn("TrainzLab", "Could not acknowledge the previous crash: " + error); }
        _failure98 = null;
        _exportLogs98 = _exitFailure98 = null;
        _exportStatus98 = null;
        try { RemoveSystemBack98(); }
        catch (Exception cleanup) { global::Android.Util.Log.Error("TrainzLab", cleanup.ToString()); }
        StartGame98();
    }

    private bool RestoreFatalScreen98(Bundle? state)
    {
        string? previous = state?.GetString(FatalState98 + "previous");
        if (state?.GetString(FatalState98 + "phase") is { } phase &&
            state.GetString(FatalState98 + "details") is { } details &&
            (previous is null || previous != ReadCrashAcknowledgment98()))
        {
            _failure98 = new AndroidFatalReport98(phase, state.GetLong(FatalState98 + "utc"), details,
                state.GetString(FatalState98 + "summary") ?? "", previous);
            _pickingFatalLog98 = state.GetBoolean(FatalState98 + "picking");
        }
        else _failure98 = ReadPreviousCrash98();
        if (_failure98 is null) return false;
        ShowFatalScreen98();
        return true;
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        if (_failure98 is { } report)
        {
            outState.PutString(FatalState98 + "phase", report.Phase);
            outState.PutLong(FatalState98 + "utc", report.UnixMilliseconds);
            outState.PutString(FatalState98 + "details", report.Details);
            outState.PutString(FatalState98 + "summary", report.Summary);
            outState.PutString(FatalState98 + "previous", report.PreviousExit);
            outState.PutBoolean(FatalState98 + "picking", _pickingFatalLog98);
        }
        outState.PutBoolean(LocalKuidPickerState98, _localKuidPickerPending98);
        outState.PutBoolean(LocalKuidFolderState98, _localKuidFolderPending98);
        base.OnSaveInstanceState(outState);
    }

    private void ShowFatalScreen98()
    {
        var report = _failure98!;
        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.SetBackgroundColor(global::Android.Graphics.Color.Black);
        var panel = new LinearLayout(this) { Orientation = Orientation.Vertical };
        panel.SetGravity(GravityFlags.Center);
        int padding = (int)MathF.Ceiling(20 * (Resources?.DisplayMetrics?.Density ?? 1));
        panel.SetPadding(padding, padding, padding, padding);
        scroll.AddView(panel, new FrameLayout.LayoutParams(-1, -2));

        TextView AddText(string value, float size, global::Android.Graphics.Color color)
        {
            var label = new TextView(this) { Text = value, TextSize = size, Gravity = GravityFlags.Center };
            label.SetTextColor(color);
            panel.AddView(label, new LinearLayout.LayoutParams(-1, -2));
            return label;
        }
        Button AddButton(string label, Action action)
        {
            var button = new Button(this) { Text = label, Enabled = !_pickingFatalLog98 };
            button.SetAllCaps(false);
            button.SetTextColor(global::Android.Graphics.Color.White);
            button.BackgroundTintList = global::Android.Content.Res.ColorStateList.ValueOf(
                global::Android.Graphics.Color.Rgb(54, 54, 54));
            button.Click += (_, _) => action();
            panel.AddView(button);
            return button;
        }
        AddText("×", 62, global::Android.Graphics.Color.Rgb(232, 55, 54)).ImportantForAccessibility = ImportantForAccessibility.No;
        var title = AddText("Fatal Error", 24, global::Android.Graphics.Color.White);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.P) title.AccessibilityHeading = true;
        AddText(report.Explanation, 16, global::Android.Graphics.Color.White);
        if (!string.IsNullOrWhiteSpace(report.Summary))
            AddText(report.Summary, 14, global::Android.Graphics.Color.Rgb(204, 204, 204));
        _exportLogs98 = AddButton("Export Game Logs", ChooseFatalLogDestination98);
        _exitFailure98 = AddButton(report.PreviousExit is null ? "Close Game" : "Continue", LeaveFatalScreen98);
        _exportStatus98 = AddText("", 14, global::Android.Graphics.Color.White);
        _exportStatus98.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        SetContentView(scroll);
        try { EnsureSystemBack98(); }
        catch (Exception error) { global::Android.Util.Log.Warn("TrainzLab", "Fatal screen Back callback unavailable: " + error); }
    }

    private void SetFatalExportStatus98(bool busy, string message)
    {
        if (_exportLogs98 is { } export) export.Enabled = !busy;
        if (_exitFailure98 is { } exit) exit.Enabled = !busy;
        if (_exportStatus98 is { } status) status.Text = message;
    }

    private void ChooseFatalLogDestination98()
    {
        if (_failure98 is null || _pickingFatalLog98) return;
        try
        {
            using var picker = new Intent(Intent.ActionCreateDocument);
            picker.AddCategory(Intent.CategoryOpenable);
            picker.SetType("text/plain");
            picker.PutExtra(Intent.ExtraTitle, "TrainzLab-game-logs.txt");
            _pickingFatalLog98 = true;
            SetFatalExportStatus98(true, "");
            StartActivityForResult(picker, FatalLogRequest98);
        }
        catch (Exception error)
        {
            _pickingFatalLog98 = false;
            ReportFatalExportError98(error);
        }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode is LocalKuidPickerRequest98 or LocalKuidFolderRequest98)
        {
            FinishLocalKuidPicker98(resultCode, data, requestCode == LocalKuidFolderRequest98);
            return;
        }
        if (requestCode != FatalLogRequest98 || !_pickingFatalLog98) return;
        _pickingFatalLog98 = false;
        if (_destroyed || _failure98 is not { } report) return;
        if (resultCode != Result.Ok)
        {
            SetFatalExportStatus98(false, "");
            return;
        }
        if (data?.Data is not { Scheme: ContentResolver.SchemeContent } uri)
        {
            ReportFatalExportError98(new IOException("The document picker returned no content URI."));
            return;
        }
        _ = SaveFatalLogs98(report, uri);
    }

    private void ReportFatalExportError98(Exception error)
    {
        global::Android.Util.Log.Warn("TrainzLab", "Game log export failed: " + error);
        SetFatalExportStatus98(false, "Couldn’t export game logs. Choose Export Game Logs to try again.");
    }

    private async Task SaveFatalLogs98(AndroidFatalReport98 report, global::Android.Net.Uri uri)
    {
        try
        {
            SetFatalExportStatus98(true, "Saving game logs…");
            var resolver = ContentResolver ?? throw new IOException("Android document storage is unavailable.");
            string? files = FilesDir?.AbsolutePath;
            string version = typeof(AndroidShellActivity).Assembly.GetName().Version?.ToString() ?? "unknown";
            var token = _destroy.Token;
            await Task.Run(async () =>
            {
                using var output = resolver.OpenOutputStream(uri, "wt") ?? throw new IOException("The document provider returned no writable stream.");
                await report.WriteAsync(output, files, version, token);
            }, token);
            if (!_destroyed) SetFatalExportStatus98(false, "Game logs exported.");
        }
        catch (Exception error)
        {
            if (!_destroyed) ReportFatalExportError98(error);
        }
    }
}

internal sealed record AndroidFatalReport98(string Phase, long UnixMilliseconds, string Details, string Summary, string? PreviousExit)
{
    private const int MaxDetails = 32768;
    private const int MaxGameLogBytes = 256 * 1024;

    internal string Explanation => PreviousExit is not null
        ? "Android recorded a crash in the previous run. You can export the game logs or continue."
        : Phase == "Startup"
            ? "Trainz Simulator HD couldn’t start. Export the game logs for details."
            : "Trainz Simulator HD had to stop. Export the game logs for details.";

    internal static AndroidFatalReport98 FromException(string phase, Exception error)
    {
        var root = error.GetBaseException();
        return new(phase, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Limit(error.ToString(), MaxDetails),
            Limit(root.Message, 500), null);
    }

    internal static AndroidFatalReport98? FromPreviousExit(string? kind, long time, int pid, int status,
        string? description, string? acknowledged)
    {
        if (kind is null || time <= 0 || time > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds() || pid <= 0) return null;
        string key = FormattableString.Invariant($"{pid}:{time}");
        if (key == acknowledged) return null;
        string details = FormattableString.Invariant($"Android exit reason: {kind}\nExit status: {status}\nProcess ID: {pid}");
        if (!string.IsNullOrWhiteSpace(description)) details += "\n" + Limit(description, 4096);
        return new("Previous run", time, details, kind, key);
    }

    private static string Limit(string value, int length) => value.Length <= length ? value : value[..length] + "…";

    internal async Task WriteAsync(Stream output, string? files, string version, CancellationToken token)
    {
        using var writer = new StreamWriter(output, new System.Text.UTF8Encoding(false), leaveOpen: true);
        token.ThrowIfCancellationRequested();
        await writer.WriteLineAsync("Trainz Simulator HD 64 " + version);
        await writer.WriteLineAsync("Failure time (UTC): " + DateTimeOffset.FromUnixTimeMilliseconds(UnixMilliseconds).ToString("O"));
        await writer.WriteLineAsync("Phase: " + Phase);
        await writer.WriteLineAsync(Details.AsMemory(), token);
        await writer.WriteLineAsync("\n--- gameplay.log ---");
        await writer.WriteLineAsync((await ReadLogTailAsync(files, token)).AsMemory(), token);
        await writer.FlushAsync(token);
    }

    private static async Task<string> ReadLogTailAsync(string? files, CancellationToken token)
    {
        try
        {
            if (files is null) return "Gameplay log unavailable.";
            string root = Path.Combine(files, "UserData");
            string logs = Path.Combine(root, "logs");
            string path = Path.Combine(logs, "gameplay.log");
            if (new DirectoryInfo(root).LinkTarget is not null || new DirectoryInfo(logs).LinkTarget is not null ||
                new FileInfo(path).LinkTarget is not null)
                return "Gameplay log unavailable.";

            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            long length = input.Length;
            int count = (int)Math.Min(length, MaxGameLogBytes);
            input.Seek(length - count, SeekOrigin.Begin);
            var bytes = new byte[count];
            int read = await input.ReadAtLeastAsync(bytes, count, false, token);
            int start = 0;
            if (length > count)
            {
                while (start < read && (bytes[start] & 0xc0) == 0x80) start++;
            }
            string text = System.Text.Encoding.UTF8.GetString(bytes, start, read - start);
            return length > count ? "(Last 256 KiB)\n" + text : text;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return "Gameplay log unavailable (" + error.GetType().Name + ").";
        }
    }
}
