using System.Text.Json;
using OpenTK.Mathematics;
namespace TrainzLab.Engine;

/// <summary>Differential test: this port's logic against the original ARM engine, which
/// was executed on this machine rather than read.
///
/// The expected values are embedded so the check needs no emulator, no assets and no
/// working directory assumptions. They were produced by driving the original functions
/// in tools/research/original-corpus/emu.py and are generated from its output rather
/// than typed, so a transcription slip cannot quietly become the expected answer.
/// Regenerate with `emu.py ladder` and `emu.py curve`, then re-run
/// tools/differential/emit_fixture.py and replace the tables below.
///
/// 0x51fb1c is manager selection priority. 0x115f60 is the inverse arc lookup behind
/// NativeRailCurve.ParameterAt. Addresses are native; the corpus names the second one
/// for its Ghidra address 0x125f60, which is native minus the 0x10000 image base.
/// </summary>
public static class NativeDifferentialCheck
{
    // name, nullManager, pinned, hasDriver, mode, active, hasTask, init, memberFlags, expected
    private static readonly (string Name,bool NullMgr,byte Pinned,bool HasDriver,byte Mode,
        byte Active,byte HasTask,byte Init,byte[]? Flags,int Expected)[] Ladder =
    {
        ("null-manager",        true, 0,false,0,0,0,0,Array.Empty<byte>(),  0),
        ("pinned",              false,1,true, 0,0,0,0,Array.Empty<byte>(),100),
        ("mode-and-active",     false,0,true, 1,1,0,0,Array.Empty<byte>(),  6),
        ("mode-denied-task",    false,0,true, 0,1,1,0,Array.Empty<byte>(),  5),
        ("mode-allows-inactive",false,0,true, 1,0,1,0,Array.Empty<byte>(),  5),
        ("initialization",      false,0,true, 0,0,0,1,Array.Empty<byte>(),  4),
        ("other-driver",        false,0,true, 0,0,0,0,Array.Empty<byte>(),  3),
        ("special-member",      false,0,false,0,0,0,0,new byte[]{0,1},      2),
        ("ordinary-manager",    false,0,false,0,0,0,0,new byte[]{0,0},      1),
        ("empty-list",          false,0,false,0,0,0,0,null,                 1),
    };

    // Distance and the parameter the original returns there. Distances are carried
    // verbatim rather than recomputed from a fraction of length: the parameter is a
    // small number, so a fixture formatted with a fixed number of decimal places loses
    // significant digits and reports a one-ulp port failure that is really a fixture
    // error. Values are generated with %.9g, which round-trips a float.
    private static readonly (float Distance,float Expected)[] ArcSpread =
    {
        (-0.539057314f, 0f),
        (0f, 0f),
        (0.00539057329f, 0.000492289255f),
        (2.69528675f, 0.114195913f),
        (6.73821688f, 0.204248279f),
        (13.4764338f, 0.315704823f),
        (17.9685593f, 0.379999727f),
        (26.9528675f, 0.500000298f),
        (32.343441f, 0.571209192f),
        (40.4293022f, 0.684295774f),
        (48.5151596f, 0.822419763f),
        (53.3666763f, 0.962984264f),
        (53.9003448f, 0.999507725f),
        (53.905735f, 1f),
        (54.4447937f, 1f),
        (107.81147f, 1f),
    };

    // A distance landing exactly on an arc sample, which is where an off-by-one in the
    // binary search shows up, and the parameter the original returns there.
    private static readonly (float Distance,float Expected)[] ArcBoundary =
    {
        (0.0862205699f, 0.00787401572f),   // arc[1]
        (9.42540741f, 0.251968503f),       // arc[32]
        (27.2526741f, 0.503937006f),       // arc[64]
        (46.7218704f, 0.787401557f),       // arc[100]
        (53.8195152f, 0.992125988f),       // arc[126]
    };

    public static int Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var rows=new List<object>();
        int failed=0;

        foreach(var c in Ladder)
        {
            int actual;
            if(c.NullMgr) actual=NativeManagerPriority.Get(null);
            else
            {
                var driver=new NativeManagerPriority.Driver {
                    Active=()=>c.Active,
                    ModeAllowsPriority=()=>c.Mode!=0,
                    HasTask=()=>c.HasTask!=0 };
                var services=new NativeManagerPriority.Services {
                    Pinned=()=>c.Pinned,
                    CurrentDriver=()=>c.HasDriver?driver:null,
                    InitializationEnabled=()=>c.Init,
                    MemberSpecialFlags=()=>c.Flags??Array.Empty<byte>() };
                actual=NativeManagerPriority.Get(services);
            }
            bool ok=actual==c.Expected;
            if(!ok)failed++;
            rows.Add(new{check="ladder",scenario=c.Name,expected=c.Expected,actual,
                ok,source="0x51fb1c"});
            Console.WriteLine($"ladder  {c.Name,-24} expected={c.Expected,-4} actual={actual,-4} {(ok?"ok":"FAIL")}");
        }

        // Built the same way the game builds one, so the arc table matches the one the
        // original was given when these expected values were recorded.
        var curve=NativeRailCurve.FromHermite(
            new Vector3(0f,0f,0f), new Vector3(10f,0f,0f),
            new Vector3(50f,0f,20f), new Vector3(10f,0f,0f));

        foreach(var (distance,expected) in ArcSpread)
        {
            float actual=curve.ParameterAt(distance);
            bool ok=actual==expected;
            if(!ok)failed++;
            rows.Add(new{check="arc-spread",distance,expected,actual,ok,
                source="0x115f60"});
            Console.WriteLine($"arc     distance={distance,-14:G9} expected={expected,-14:G9} actual={actual,-14:G9} {(ok?"ok":"FAIL")}");
        }

        foreach(var (distance,expected) in ArcBoundary)
        {
            float actual=curve.ParameterAt(distance);
            bool ok=actual==expected;
            if(!ok)failed++;
            rows.Add(new{check="arc-boundary",distance,expected,actual,ok,
                source="0x115f60"});
            Console.WriteLine($"arc     boundary={distance,-14:G9} expected={expected,-14:G9} actual={actual,-14:G9} {(ok?"ok":"FAIL")}");
        }

        File.WriteAllText(Path.Combine(outDir,"differential.json"),JsonSerializer.Serialize(new{
            checks=rows.Count,failed,rows,expectedFrom="emulated original ARM engine",
            ladderSource="0x51fb1c manager selection priority",
            arcSource="0x115f60 inverse arc lookup (Ghidra 0x125f60)"},
            new JsonSerializerOptions{WriteIndented=true}));

        Console.WriteLine(failed==0
            ? $"native-differential: PASS ({rows.Count} checks, port matches the original)"
            : $"native-differential: FAIL ({failed} of {rows.Count} checks disagree with the original)");
        return failed==0?0:1;
    }
}
