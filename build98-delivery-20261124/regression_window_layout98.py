"""Show the stock window without activating it during parallel functional checks."""
from pathlib import Path

SURVEYOR_GROUPS = {"sv96", "svfix4"}
SHELL_FIXTURE_FOCUS = 'if(Get(window,"_shellFocus") is false)Call(window,"ShellFocusChanged",true,false);'

SURVEYOR_FOCUS_SNAPSHOT = '''
    private static readonly System.Reflection.FieldInfo SurveyorFocusSnapshot =
        typeof(OpenTK.Windowing.Desktop.NativeWindow).GetField("_isFocused",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("OpenTK no longer exposes its window focus snapshot.");

'''
WINDOW_ACTIVATION_PROTECTION = '''\
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    private delegate nint ActivationCallback(int code, nint window, nint detail);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetWindowsHookExW(int hook, ActivationCallback callback, nint module, uint thread);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint CallNextHookEx(nint hook, int code, nint window, nint detail);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool UnhookWindowsHookEx(nint hook);

    private static readonly ActivationCallback SurveyorActivationCallback = (code, window, detail) =>
        code == 5 /* HCBT_ACTIVATE */ ? 1 : CallNextHookEx(0, code, window, detail);

    public sealed class SurveyorActivationGuard : IDisposable
    {
        private readonly nint hook = SetWindowsHookExW(5 /* WH_CBT */, SurveyorActivationCallback, 0, GetCurrentThreadId());

        public SurveyorActivationGuard()
        {
            if (hook == 0) throw new InvalidOperationException("Cannot protect the private Surveyor fixture thread.");
        }

        public void Dispose() => UnhookWindowsHookEx(hook);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetWindowLongPtrW(nint window, int index, nint value);

    private static void ProtectSurveyorWindow(nint handle)
    {
        const int extendedStyle = -20;
        const int noActivate = 0x08000000;
        nint style = GetWindowLongPtrW(handle, extendedStyle);
        SetWindowLongPtrW(handle, extendedStyle, style | noActivate);
        if ((GetWindowLongPtrW(handle, extendedStyle) & noActivate) == 0)
            throw new InvalidOperationException("Cannot mark the private Surveyor window as nonactivating.");
    }

'''
SURVEYOR_FOCUS_DISPATCH = '''\
    public static void RunSurveyorInput(TrainzLabWindow window, Action dispatch)
    {
        nint foreground = GetForegroundWindow();
        if (foreground != 0 && GetWindowThreadProcessId(foreground, out uint owner) != 0 &&
            owner == Environment.ProcessId)
            throw new InvalidOperationException(foreground == FindWindowW(null, window.Title)
                ? "The private Surveyor game window became foreground."
                : "Another window owned by the private Surveyor fixture became foreground.");

        // Poll native events before this scope. Only the owned fixture update
        // uses logical focus, and the OpenTK snapshot is restored afterwards.
        bool previous = window.IsFocused;
        SurveyorFocusSnapshot.SetValue(window, true);
        try { dispatch(); }
        finally { SurveyorFocusSnapshot.SetValue(window, previous); }
    }
'''
STOCK_FOREGROUND_CHECK = '''\
    public static void RequireBackground()
    {
        nint foreground = GetForegroundWindow();
        if (foreground != 0 && GetWindowThreadProcessId(foreground, out uint owner) != 0 &&
            owner == Environment.ProcessId)
            throw new InvalidOperationException("A window owned by the private stock fixture became foreground.");
    }
'''


def surveyor_nonactivating_input(name, source):
    if name == "sv96":
        check = 'Check("editor window focused for camera input",window.IsFocused);'
        foreground = 'window.Focus();\n    Until(()=>window.IsFocused,180); ' + check
    else:
        check = 'if(!window.IsFocused)throw new InvalidOperationException("The test window did not obtain input focus.");'
        foreground = 'window.Focus();\n   Until(()=>window.IsFocused,180);\n   ' + check
    assert source.count(foreground) == 1, name
    source = source.replace(foreground, 'FunctionalWindowLayout98.RunSurveyorInput(window,()=>{' + check + '});')

    create = '   window=new(new EngineOptions{'
    assert source.count(create) == 1, name
    source = source.replace(create, '   using var activationGuard = new FunctionalWindowLayout98.SurveyorActivationGuard();\n' + create)

    update = 'Call(window,"OnUpdateFrame",new FrameEventArgs(.05));'
    assert source.count(update) == 1, name
    return source.replace(update, SHELL_FIXTURE_FOCUS +
        'FunctionalWindowLayout98.RunSurveyorInput(window,()=>{' + update + '});')


def nonactivating_stock_window(name, source):
    # Reuse the fixture layout already exercised by the paired functional
    # windows, keeping the legacy probes' viewport at its authored size.
    existing = Path(__file__).with_name("Build98RouteGeometryFramesR558.generated.cs").read_text(encoding="utf-8-sig")
    layout_start = existing.index("static class FunctionalWindowLayout98")
    layout_end = existing.index("static class Build98LocalAddonsProbe", layout_start)
    layout = existing[layout_start:layout_end]
    layout = layout.replace("0x40 | 0x10 | 0x04)", "0x40 | 0x10 | 0x04 | 0x01)")

    options = "ShellMode=true,ShellWidth=1258,ShellHeight=720,"
    assert source.count(options) == 1, name
    source = source.replace(options, "Hidden=FunctionalWindowLayout98.Enabled," + options)
    owner = "w" if name == "smoke" else "window"
    show = f"{owner}.Context.MakeCurrent();"
    assert source.count(show) == 1, name
    source = source.replace(show, f"FunctionalWindowLayout98.Show({owner});" + show)

    # These groups use direct or routed test input on their own game window.
    # Keep shell-only fixture input active without requesting OS focus.
    onload = f'Call({owner},"OnLoad");loaded=true;'
    assert source.count(onload) == 1, name
    source = source.replace(onload, onload + f'Call({owner},"ShellFocusChanged",true,false);')
    if name == "derail":
        # The delay check needs authoritative world steps after each host poll.
        # Drive those fixture frames without activating the window.
        poll = "GLFW.PollEvents();"
        assert source.count(poll) == 1, name
        source = source.replace(poll, poll + SHELL_FIXTURE_FOCUS)
    if name in SURVEYOR_GROUPS:
        source = surveyor_nonactivating_input(name, source)
        protection = SURVEYOR_FOCUS_SNAPSHOT + WINDOW_ACTIVATION_PROTECTION + SURVEYOR_FOCUS_DISPATCH
        protect = "ProtectSurveyorWindow"
    else:
        create = f"{owner}=new(new EngineOptions{{"
        assert source.count(create) == 1, name
        source = source.replace(create,
            "using var activationGuard = new FunctionalWindowLayout98.StockActivationGuard();" + create)
        source = source.replace(onload, onload + "FunctionalWindowLayout98.RequireBackground();")
        protection = WINDOW_ACTIVATION_PROTECTION.replace("Surveyor", "Stock") + STOCK_FOREGROUND_CHECK
        protect = "ProtectStockWindow"
    show_method = "    public static void Show"
    assert layout.count(show_method) == 1
    layout = layout.replace(show_method, protection + "\n" + show_method)
    arrangement = "        int half ="
    assert layout.count(arrangement) == 1
    layout = layout.replace(arrangement, f"        {protect}(handle);\n" + arrangement)
    return "using System.Runtime.InteropServices;\n" + source + "\n" + layout
