using System.Runtime.InteropServices;
using global::Android.Opengl;
using global::Android.Views;

namespace TrainzLab.Platform.Android;

internal sealed class AndroidWindowSurfaceLost98Exception(string message) : IOException(message);

public sealed class AndroidGraphicsContextLostException : IOException
{
    public AndroidGraphicsContextLostException(string operation,int error)
        :base($"{operation} failed: EGL 0x{error:X}. Actual context loss requires verified GPU recipe rebuild; never reuse old names.") { }
}

/// <summary>Real GLES3.1 context, window and lifetime-only 1x1 pbuffer. Normal
/// Android pause/surface recreation retains the context and all real GPU names.
/// The pbuffer is never a game frame or swapped/presented to the user.</summary>
public sealed class AndroidGraphicsSurface : IGraphicsSurface,IDisposable
{
    private readonly int _owner=Environment.CurrentManagedThreadId;
    private EGLDisplay? _display;
    private EGLContext? _context;
    private EGLSurface? _surface;
    private EGLConfig? _config;
    private bool _window,_disposed;
    private bool _contextPublished98;
    private Surface? _rateSurface98;
    private int _frameRateTarget98;

    public void SetFrameRateTarget98(int rate)
    {
        CheckThread();
        if (_frameRateTarget98 == rate) return;
        _frameRateTarget98 = rate;
        ApplyFrameRateTarget98();
    }

    private void ApplyFrameRateTarget98()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30) || _rateSurface98 is not { IsValid: true } surface) return;
        try
        {
            // Android's default compatibility is intended for game surfaces.
            // This is a refresh-rate vote. The existing render limiter caps production.
            surface.SetFrameRate(_frameRateTarget98, 0);
        }
        catch (Java.Lang.IllegalArgumentException error)
        {
            Console.WriteLine("Android display rejected a frame-rate hint: " + error.Message);
        }
    }
    private nint _glesLibrary;
    public long ContextGeneration {get;private set;}
    // fix2: moves (process-wide, never repeats) whenever this surface may change the thread's current
    // EGL binding, so GlesGateway can reuse its last IsCurrent check until the next change.
    private static long _epochSource;
    public long CurrentEpoch {get;private set;}
    private void NextEpoch()=>CurrentEpoch=Interlocked.Increment(ref _epochSource);
    public PixelSize DrawableSize {get;private set;}
    public GraphicsCapabilities Capabilities=>new(GraphicsApi.OpenGles,3,1,true);
    public event Action<long>? ContextCreated;
    public event Action? ContextLost;
    // Build opt-in until root confirms the platform Java-equals/native-handle
    // equivalence and phone lifecycle behavior. Not a cached-current permission.
#if TRAINZLAB_NATIVE_EGL_SELECTORS137
    private static readonly bool NativeSelectors137=true;
#else
    private static readonly bool NativeSelectors137=false;
#endif
    private nint _nativeContext137,_nativeSurface137;
    public bool IsCurrent
    {
        get
        {
            if(NativeSelectors137)
            {
                if(_disposed||Environment.CurrentManagedThreadId!=_owner ||
                    _context is null||_surface is null||_nativeContext137==0||_nativeSurface137==0)return false;
                // Real EGL selectors run on THIS calling thread on EVERY check.
                return eglGetCurrentContext137()==_nativeContext137 &&
                    eglGetCurrentSurface137(EGL14.EglDraw)==_nativeSurface137;
            }
            return _context is not null&&_context.Equals(EGL14.EglGetCurrentContext())&&
                _surface is not null&&_surface.Equals(EGL14.EglGetCurrentSurface(EGL14.EglDraw));
        }
    }
    private static nint NativeHandle137(EGLObjectHandle? value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if(RuntimeInformation.ProcessArchitecture!=Architecture.Arm64||IntPtr.Size!=8)
            throw new PlatformNotSupportedException("Native EGL selector137 opt-in is qualified for Android AArch64 only.");
        // NativeHandle is the long wrapped EGL handle, NOT Java.Lang.Object.Handle
        // (jobject) and NOT the obsolete32-bit getHandle(). Preserve opaque bits.
        nint handle=unchecked((nint)value.NativeHandle);
        if(handle==0)throw new InvalidOperationException("Valid EGL object has a null native handle.");
        return handle;
    }
    [DllImport("libEGL.so",EntryPoint="eglGetCurrentContext",ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
    private static extern nint eglGetCurrentContext137();
    [DllImport("libEGL.so",EntryPoint="eglGetCurrentSurface",ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
    private static extern nint eglGetCurrentSurface137(int readdraw);

    public void Attach(Surface window)
    {
        CheckThread();
        if(!window.IsValid)throw new AndroidWindowSurfaceLost98Exception("Android retired the window before EGL attachment.");
        bool created=false,existingContext=_context is not null;
        try
        {
            if(_context is null)
            {
                _display=EGL14.EglGetDisplay(EGL14.EglDefaultDisplay);
                if(_display is null||_display.Equals(EGL14.EglNoDisplay))Fail("eglGetDisplay");
                int[] major=new int[1],minor=new int[1];
                if(!EGL14.EglInitialize(_display,major,0,minor,0))Fail("eglInitialize");
                string extensions=EGL14.EglQueryString(_display,EGL14.EglExtensions)??"";
                if(!(major[0]>1||major[0]==1&&minor[0]>=5)&&!extensions.Split(' ').Contains("EGL_KHR_create_context"))
                    throw new NotSupportedException("Explicit GLES3.1 needs EGL1.5 or EGL_KHR_create_context.");
                if(!EGL14.EglBindAPI(EGL14.EglOpenglEsApi))Fail("eglBindAPI");
                int[] attributes=[EGL14.EglRenderableType,0x0040,EGL14.EglSurfaceType,EGL14.EglWindowBit|EGL14.EglPbufferBit,
                    EGL14.EglRedSize,8,EGL14.EglGreenSize,8,EGL14.EglBlueSize,8,EGL14.EglAlphaSize,8,
                    EGL14.EglDepthSize,24,EGL14.EglStencilSize,8,EGL14.EglNone];
                EGLConfig[] configs=new EGLConfig[1];int[] count=new int[1];
                if(!EGL14.EglChooseConfig(_display,attributes,0,configs,0,1,count,0)||count[0]==0)Fail("eglChooseConfig GLES3.1 window+pbuffer");
                _config=configs[0];
                // EGL_CONTEXT_MAJOR_VERSION_KHR / EGL_CONTEXT_MINOR_VERSION_KHR.
                _context=EGL14.EglCreateContext(_display,_config,EGL14.EglNoContext,[0x3098,3,0x30FB,1,EGL14.EglNone],0);
                if(_context is null||_context.Equals(EGL14.EglNoContext))Fail("eglCreateContext GLES3.1");
                if(NativeSelectors137)_nativeContext137=NativeHandle137(_context);
                created=true;
            }
            DestroySurfaceOnly();
            _surface=EGL14.EglCreateWindowSurface(_display,_config,window,[EGL14.EglNone],0);
            if(_surface is null||_surface.Equals(EGL14.EglNoSurface))FailWindow98("eglCreateWindowSurface");
            if(NativeSelectors137)_nativeSurface137=NativeHandle137(_surface);
            _window=true;MakeCurrent();SetSwapInterval(1);RefreshSize();
            _rateSurface98 = window;
            ApplyFrameRateTarget98();
            if(created)
            {
                _contextPublished98=true;
                ContextGeneration++;
                ContextCreated?.Invoke(ContextGeneration);
            }
        }
        catch(AndroidWindowSurfaceLost98Exception error)
        {
            if(existingContext) RetainContextWithoutWindow98();
            else
            {
                bool published=_contextPublished98;
                Detach();
                if(published)throw new IOException("The Android window was lost during game initialization.",error);
            }
            throw;
        }
        catch
        {
            if(!existingContext)Detach();
            throw;
        }
    }
    public void SuspendWindow()
    {
        CheckThread();
        if(_context is null||!_window)return;
        RetainContextWithoutWindow98();
    }
    private void RetainContextWithoutWindow98()
    {
        DestroySurfaceOnly();
        _surface=EGL14.EglCreatePbufferSurface(_display,_config,[EGL14.EglWidth,1,EGL14.EglHeight,1,EGL14.EglNone],0);
        if(_surface is null||_surface.Equals(EGL14.EglNoSurface))Fail("eglCreatePbufferSurface for retained context");
        if(NativeSelectors137)_nativeSurface137=NativeHandle137(_surface);
        _window=false;MakeCurrent();DrawableSize=default;
    }
    private void DestroySurfaceOnly()
    {
        _rateSurface98 = null;
        _nativeSurface137=0; // Fail closed before unbind/destroy or any exception.
        NextEpoch();
        if(_display is null)return;
        if(!EGL14.EglMakeCurrent(_display,EGL14.EglNoSurface,EGL14.EglNoSurface,EGL14.EglNoContext))Fail("eglMakeCurrent release surface");
        if(_surface is not null&&!_surface.Equals(EGL14.EglNoSurface))
        {
            if(!EGL14.EglDestroySurface(_display,_surface))
            {
                int error = EGL14.EglGetError();
                // A window EGL already discarded still needs its managed handle released.
                if(!_window || error != EGL14.EglBadSurface) Fail("eglDestroySurface",error);
            }
            _surface.Dispose();
        }
        _surface=null;
        _window=false;DrawableSize=default;
    }
    public void RefreshSize()
    {
        CheckThread();
        if(!_window){DrawableSize=default;return;}
        int[] w=new int[1],h=new int[1];
        if(!EGL14.EglQuerySurface(_display,_surface,EGL14.EglWidth,w,0)||!EGL14.EglQuerySurface(_display,_surface,EGL14.EglHeight,h,0))FailWindow98("eglQuerySurface");
        DrawableSize=new(w[0],h[0]);
    }
    public void MakeCurrent()
    {
        CheckThread();
        NextEpoch();
        if(_display is null||_context is null||_surface is null)throw new InvalidOperationException("No retained EGL context/surface.");
        if(!EGL14.EglMakeCurrent(_display,_surface,_surface,_context))
        {
            if(_window)FailWindow98("eglMakeCurrent window");
            else Fail("eglMakeCurrent");
        }
    }
    public void SetSwapInterval(int interval)
    {CheckThread();if(!IsCurrent)throw new InvalidOperationException("EGL must be current.");if(!EGL14.EglSwapInterval(_display,interval))Fail("eglSwapInterval");}
    public void SwapBuffers()
    {
        CheckThread();if(!_window||!IsCurrent)throw new InvalidOperationException("Only a current real window surface may present game frames.");
        if(!EGL14.EglSwapBuffers(_display,_surface))FailWindow98("eglSwapBuffers");
    }
    public nint GetProcAddress(string name)
    {
        CheckThread();if(!IsCurrent)throw new InvalidOperationException("EGL must be current for symbol resolution.");
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        nint p=eglGetProcAddress(name);
        if(p==0){if(_glesLibrary==0)_glesLibrary=NativeLibrary.Load("libGLESv2.so");NativeLibrary.TryGetExport(_glesLibrary,name,out p);}
        return p;
    }
    [DllImport("libEGL.so",CallingConvention=CallingConvention.Cdecl)]
    private static extern nint eglGetProcAddress([MarshalAs(UnmanagedType.LPUTF8Str)]string name);
    public void Detach()
    {
        CheckThread();
        NextEpoch();
        _nativeContext137=0;_nativeSurface137=0; // Before release/dispose/event callbacks.
        bool had=_context is not null&&!_context.Equals(EGL14.EglNoContext);
        if(_display is not null&&!_display.Equals(EGL14.EglNoDisplay))
        {
            EGL14.EglMakeCurrent(_display,EGL14.EglNoSurface,EGL14.EglNoSurface,EGL14.EglNoContext);
            if(_surface is not null&&!_surface.Equals(EGL14.EglNoSurface))EGL14.EglDestroySurface(_display,_surface);
            if(had)EGL14.EglDestroyContext(_display,_context);
            EGL14.EglTerminate(_display);EGL14.EglReleaseThread();
        }
        _surface?.Dispose();_context?.Dispose();_config?.Dispose();_display?.Dispose();
        _surface=null;_context=null;_config=null;_display=null;_window=false;DrawableSize=default;
        bool published=_contextPublished98;
        _contextPublished98=false;
        if(published)ContextLost?.Invoke();
    }
    private static void FailWindow98(string operation)
    {
        int error=EGL14.EglGetError();
        if(error is EGL14.EglBadSurface or EGL14.EglBadNativeWindow)
            throw new AndroidWindowSurfaceLost98Exception($"{operation} lost the Android window surface: EGL 0x{error:X}.");
        Fail(operation,error);
    }
    private void Fail(string operation) => Fail(operation,EGL14.EglGetError());
    private static void Fail(string operation,int error)
    {
        if(error==EGL14.EglContextLost)throw new AndroidGraphicsContextLostException(operation,error);
        throw new IOException($"{operation} failed: actual EGL 0x{error:X}.");
    }
    private void CheckThread()
    {
        ObjectDisposedException.ThrowIf(_disposed,this);
        if(Environment.CurrentManagedThreadId!=_owner)throw new InvalidOperationException("EGL requires its owner thread.");
    }
    public void Dispose()
    {
        if(_disposed)return;CheckThread();
        try{Detach();}finally{if(_glesLibrary!=0)NativeLibrary.Free(_glesLibrary);_glesLibrary=0;_disposed=true;}
    }
}
