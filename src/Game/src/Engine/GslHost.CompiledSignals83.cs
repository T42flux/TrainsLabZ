using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Wiring for the compiled signal runtime.
///
/// <para>The mode is an explicit, default-OFF runtime flag:
/// <c>TRAINZLAB_COMPILED_SIGNALS=verify|own</c>. With no value (or <c>off</c>) the
/// host behaves exactly as before: the reference backend performs every body and
/// no compiled code touches the world.</para>
///
/// <para>The optional <c>TRAINZLAB_COMPILED_SIGNAL_SUMMARY</c> path receives the
/// counter document, so a refused or partial run still leaves exact numbers
/// instead of an unverifiable claim.</para>
/// </summary>
public sealed partial class GslHost
{
    private CompiledSignalRuntime83? compiledSignalRuntime83;
    private bool compiledSignalInit83;
    private int compiledSignalBoundCount83=-1;
    private string compiledSignalBridgeDir83="";
    private string compiledSignalMapDir83="";

    /// <summary>Typed original config soups (scripted rawConfig + default
    /// originalConfig) used by the compiled owners. Null when the sources are
    /// missing/invalid; own mode then refuses instead of guessing.</summary>
    internal CompiledSignalConfigSet83? CompiledSignalConfigs83 {get;private set;}

    /// <summary>Diagnostic traversal trace: TRAINZLAB_COMPILED_SIGNAL_TRACE=&lt;file&gt;
    /// and TRAINZLAB_COMPILED_SIGNAL_TRACE_INDEX=&lt;comma indices&gt;. Read-only
    /// evidence for the traversal differential; it never changes a decision.</summary>
    private string compiledSignalTracePath83="";
    private HashSet<int> compiledSignalTraceIndices83=new();
    internal bool CompiledSignalTraceEnabled83=>compiledSignalTracePath83.Length>0;
    internal bool CompiledSignalTraceWanted83(int index)=>compiledSignalTraceIndices83.Contains(index);
    private readonly object compiledSignalTraceLock83=new();
    internal void TraceCompiledSignal83(string line)
    {
        if(compiledSignalTracePath83.Length==0)return;
        try
        {
            lock(compiledSignalTraceLock83)
                File.AppendAllText(compiledSignalTracePath83,line+"\n");
        }
        catch(IOException){}catch(UnauthorizedAccessException){}
    }

    /// <summary>The armed compiled runtime, or null when the mode is OFF.</summary>
    public CompiledSignalRuntime83? CompiledSignalRuntime83=>compiledSignalRuntime83;

    /// <summary>Host start records the two source directories the compiled config
    /// owner reads (the same ones the sidecar was started from).</summary>
    internal void BindCompiledSignalSourceDirs83(string bridgeDir,string mapDir)
    {
        compiledSignalBridgeDir83=bridgeDir??"";
        compiledSignalMapDir83=mapDir??"";
    }

    private void InitializeCompiledSignals83()
    {
        if(compiledSignalInit83)return;
        compiledSignalInit83=true;
        string? raw=Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNALS");
        if(string.IsNullOrWhiteSpace(raw))return;
        if(!Enum.TryParse(raw.Trim(),true,out CompiledSignalMode83 mode))
        {
            LogLine83("unknown mode '"+raw.Trim()+"'; staying OFF");
            return;
        }
        if(mode==CompiledSignalMode83.Off)
        {
            LogLine83("mode Off; the reference backend owns every signal body");
            return;
        }
        try
        {
            CompiledSignalConfigs83=CompiledSignalConfigLoader83.Load(
                compiledSignalBridgeDir83,compiledSignalMapDir83);
            LogLine83("config soups: "+CompiledSignalConfigs83.ScriptedCount+
                " scripted + "+CompiledSignalConfigs83.DefaultCount+" default assets");
        }
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or
            InvalidDataException or JsonException or FormatException)
        {
            CompiledSignalConfigs83=null;
            LogLine83("config soups refused: "+e.GetType().Name+": "+e.Message);
        }
        string? trace=Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_TRACE");
        if(!string.IsNullOrWhiteSpace(trace))
        {
            compiledSignalTracePath83=Path.GetFullPath(trace);
            string? indices=Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_TRACE_INDEX");
            if(!string.IsNullOrWhiteSpace(indices))
                foreach(string part in indices.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
                    if(int.TryParse(part,out int index))compiledSignalTraceIndices83.Add(index);
            if(compiledSignalTraceIndices83.Count==0)
                compiledSignalTraceIndices83=Enumerable.Range(0,8).ToHashSet();
            try
            {
                string? directory=Path.GetDirectoryName(compiledSignalTracePath83);
                if(!string.IsNullOrEmpty(directory))Directory.CreateDirectory(directory);
                File.WriteAllText(compiledSignalTracePath83,"");
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
            LogLine83("traversal trace -> "+compiledSignalTracePath83);
        }
        string? summary=Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_SUMMARY");
        compiledSignalRuntime83=new CompiledSignalRuntime83(mode,summary);
        LogLine83("compiled-signals: mode "+mode+" armed; scope binds when signals register");
    }

    /// <summary>Run compiled bodies for this frame before the reference request, so
    /// both backends observe the same world point. Returns true when the compiled
    /// owner has taken the whole batch (own mode); the caller then skips the
    /// reference request entirely.</summary>
    internal bool StepCompiledSignalsBeforeReference83(float dt)
    {
        InitializeCompiledSignals83();
        if(compiledSignalRuntime83 is not{} runtime)return false;
        if(compiledSignalBoundCount83!=Signals.Count)
        {
            runtime.BindScope(this,_defaultSignalBindings83,CompiledSignalConfigs83);
            compiledSignalBoundCount83=Signals.Count;
            LogLine83(runtime.Describe());
        }
        return runtime.BeforeReference(this,dt,LogLine83);
    }

    /// <summary>Compare against, or account for, the reference backend's reply for
    /// the same frame. Verify mode never writes an aspect or a lamp.</summary>
    internal void StepCompiledSignalsAfterReference83()
    {
        if(compiledSignalRuntime83 is not{} runtime)return;
        runtime.AfterReference(this,LogLine83);
        if(NativeSignalBatches%30==0)runtime.WriteSummary();
    }

    /// <summary>Own-mode publication into the same engine stores the reference
    /// reply feeds: the per-signal aspect/lamp view and the retained schedule
    /// readback. Only the compiled owner of the whole batch may call this.</summary>
    internal void ApplyCompiledSignalFrame83(IReadOnlyList<GslSignalState> states,
        IReadOnlyDictionary<int,GslNativeSignalSchedule> schedules,int refreshes)
    {
        if(states.Count!=Signals.Count)
            throw new InvalidDataException("Compiled signal publication is not the registered population.");
        _states=states.ToArray();
        NativeSignalSchedules=schedules;
        NativeSignalRefreshes+=refreshes;
    }

    /// <summary>The shared original RNG, transferred to the compiled owner for the
    /// synchronous batch exactly as the reference request transfers it.</summary>
    private NativeSessionRandom? compiledSignalRandom83;
    internal void SetCompiledSignalRandom83(NativeSessionRandom random)
        =>compiledSignalRandom83=random;
    /// <summary>One shared original RNG word for a committed refresh body's jitter.</summary>
    internal uint NextCompiledSignalRandomWord83()
        =>compiledSignalRandom83?.NextWord()??0u;

    private void LogLine83(string text)
    {
        if(_logPath.Length>0)Log(_logPath,"compiled-signals: "+text);
    }
}
