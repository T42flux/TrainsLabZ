using System.Text.Json;

namespace TrainzLab.Engine;

internal static class NativeAudioCheck
{
    public static void Run(List<TrainAudioCheck.CheckResult> checks)
    {
        void Check(string name,bool ok,string detail)=>checks.Add(new("native","ARM playback",name,ok,detail));
        string researchRoot=Program.ResolveJaLabDir(RuntimePaths.Assets(null));
        string Oracle(string relative)=>Path.Combine(researchRoot,"out",relative);
        using var wheels=JsonDocument.Parse(File.ReadAllText(Oracle("record91/research/wheel-oracle.json")));
        foreach(var row in wheels.RootElement.GetProperty("rows").EnumerateArray())
        {
            float speed=row.GetProperty("speedMps").GetSingle();
            bool enabled=row.GetProperty("enabled").GetBoolean(),derailed=row.GetProperty("derailed").GetBoolean(),existing=row.GetProperty("existing").GetBoolean();
            var command=NativeWheelAudio.Evaluate(speed,enabled,derailed,existing);
            var gains=row.GetProperty("gains").EnumerateArray().Select(x=>x.GetSingle()).ToArray();
            var release=row.GetProperty("releaseMs").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            bool ok=command.Active==row.GetProperty("active").GetBoolean() && command.Start==row.GetProperty("allocated").GetBoolean() &&
                (gains.Length==0 || gains.All(g=>Math.Abs(g-command.Gain)<1e-7)) &&
                (release.Length==0 ? command.ReleaseMs==0 : release.Single()==command.ReleaseMs);
            Check($"between-wheel {speed:R} m/s enabled {enabled} derail {derailed} existing {existing}",ok,"original 0x5299e8 executed");
        }
        using var distanceOracle=JsonDocument.Parse(File.ReadAllText(Oracle("record91/research/distance-oracle.json")));
        foreach(var row in distanceOracle.RootElement.GetProperty("rows").EnumerateArray())
        {
            var parameters=row.GetProperty("alParameters").EnumerateArray().ToArray();
            float reference=row.GetProperty("reference").GetSingle();
            Check($"backend reference {reference} ignores second argument {row.GetProperty("ignoredSecondArgument")}",
                parameters.Single(p=>p.GetProperty("param").GetString()=="0x1020").GetProperty("value").GetSingle()==Math.Max(1,reference) &&
                parameters.Single(p=>p.GetProperty("param").GetString()=="0x1023").GetProperty("value").GetSingle()==NativeWheelAudio.MaxDistance,
                "original distance setter and OpenAL consumer executed");
        }
        using var clatterBackend=JsonDocument.Parse(File.ReadAllText(Oracle("record91/research/clatter-backend.json")));
        foreach(var row in clatterBackend.RootElement.GetProperty("rows").EnumerateArray())
        {
            var ops=row.GetProperty("ops").EnumerateArray().ToArray();
            var distances=ops.Where(o=>o.GetProperty("slotOffset").GetString()=="0x24").ToArray();
            Check($"clatter spatial setter {row.GetProperty("kind")} {row.GetProperty("ops").GetArrayLength()} operations",
                distances.Length>0 && distances.All(o=>o.GetProperty("argFloats")[0].GetSingle()==30 &&
                    o.GetProperty("argFloats")[1].GetSingle()==400),"native callers supply 30/400; backend ignores 400");
        }
        string path=Oracle("record86/research/playback-oracle.json");
        if(!File.Exists(path)){Check("original playback oracle present",false,path);return;}
        using var doc=JsonDocument.Parse(File.ReadAllText(path));var root=doc.RootElement;
        foreach(var row in root.GetProperty("subvoices").EnumerateArray())
        {
            string band=row.GetProperty("band").GetString()!;
            float speed=row.GetProperty("speedMps").GetSingle();bool existing=row.GetProperty("existing").GetBoolean();
            var value=NativeTrackAudio.UpdateBand(speed,band=="slow"?NativeTrackAudio.Slow:NativeTrackAudio.Medium,existing);
            var gains=row.GetProperty("gain").EnumerateArray().Select(x=>x.GetSingle()).ToArray();
            var hz=row.GetProperty("hz").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            bool gain=gains.Length==0?value.Gain is null:value.Gain is float g&&Math.Abs(g-gains[^1])<1e-6;
            Check($"{band} {speed:R} m/s existing={existing}",value.Active==row.GetProperty("active").GetBoolean()
                &&gain&&(hz.Length==0||value.FrequencyHz==hz[^1]),$"gain {value.Gain}, Hz {value.FrequencyHz}");
        }
        foreach(var row in root.GetProperty("fades").EnumerateArray())
        {
            bool fadeIn=row.GetProperty("direction").GetString()=="in";
            int duration=row.GetProperty("durationMs").GetInt32();
            var fade=new NativeSoundFade{Gain=fadeIn?0:1,RemainingMs=duration,FadeIn=fadeIn};int frame=0;
            foreach(var expected in row.GetProperty("frames").EnumerateArray())
            {
                fade.Step(expected.GetProperty("dtMs").GetInt32());
                Check($"fade {(fadeIn?"in":"out")} {duration} ms frame {frame++}",
                    Math.Abs(fade.Gain-expected.GetProperty("gain").GetSingle())<1e-6&&
                    fade.RemainingMs==expected.GetProperty("remainingMs").GetInt32(),$"gain {fade.Gain}, remaining {fade.RemainingMs}");
            }
        }
        foreach(var row in root.GetProperty("joints").EnumerateArray())
        {
            float speed=row.GetProperty("speedMps").GetSingle(),distance=0;int bucket=0,rotation=0,frame=0;
            foreach(var expected in row.GetProperty("frames").EnumerateArray())
            {
                var actual=NativeTrackAudio.TickJoint(ref distance,ref bucket,ref rotation,speed,expected.GetProperty("dt").GetSingle());
                Check($"joint {speed} m/s frame {frame++}",actual.Play==expected.GetProperty("play").GetBoolean()&&
                    actual.Variant==expected.GetProperty("variant").GetInt32()&&Math.Abs(actual.Gain-expected.GetProperty("gain").GetSingle())<1e-6&&
                    bucket==expected.GetProperty("bucket").GetInt32()&&rotation==expected.GetProperty("rotation").GetInt32()&&
                    Math.Abs(distance-expected.GetProperty("distance").GetSingle())<1e-5,$"distance {distance}, bucket {bucket}, rotation {rotation}");
            }
        }
        var al=root.GetProperty("alParameters").EnumerateArray().ToArray();
        Check("OpenAL pitch divides frequency by 22050",Math.Abs(NativeTrackAudio.Pitch(46050)-al.Single(x=>x.GetProperty("param").GetString()=="0x1003").GetProperty("value").GetSingle())<1e-6,"original alSourcef captured");
        Check("OpenAL multiplies gain by fade",Math.Abs(.4f*.5f-al.Single(x=>x.GetProperty("param").GetString()=="0x100a").GetProperty("value").GetSingle())<1e-6,"original alSourcef captured");
        string enginePath=Oracle("record86/research/engine-scheduler-oracle.json");
        using var engine=JsonDocument.Parse(File.ReadAllText(enginePath));
        foreach(var row in engine.RootElement.EnumerateArray())
        {
            int state=row.GetProperty("state").GetInt32(),notch=row.GetProperty("current").GetInt32(),desired=row.GetProperty("desired").GetInt32();
            var action=NativeEngineSchedule.Next(state,notch,desired,row.GetProperty("now").GetDouble(),row.GetProperty("deadline").GetDouble());
            var calls=row.GetProperty("calls").EnumerateArray().ToArray();
            bool ok=calls.Length==0?action is null:action is {} a&&a.State==calls[0][0].GetInt32()&&a.Notch==calls[0][1].GetInt32();
            Check($"engine state {state} notch {notch} desired {desired} deadline {row.GetProperty("deadline")}",ok,"original Update and SetState executed");
        }
        using var inputs=JsonDocument.Parse(File.ReadAllText(Oracle("record87/research/engine-input-oracle.json")));
        foreach(var row in inputs.RootElement.GetProperty("rows").EnumerateArray())
        {
            float throttle=row.GetProperty("throttle").GetSingle();
            float input=NativeEngineSchedule.Input(throttle);
            Check($"diesel input {throttle:R}",Math.Abs(input-row.GetProperty("input").GetSingle())<1e-7 &&
                NativeEngineSchedule.Target(input)==row.GetProperty("index").GetInt32(),"original input branch and mapper executed");
        }
        foreach(var row in inputs.RootElement.GetProperty("mapper").EnumerateArray())
        {
            float input=row.GetProperty("input").GetSingle();
            Check($"diesel threshold boundary {input:R}",NativeEngineSchedule.Target(input)==row.GetProperty("index").GetInt32(),"adjacent IEEE float values from original mapper");
        }
        using var flags=JsonDocument.Parse(File.ReadAllText(Oracle("record87/research/track-flags-oracle.json")));
        foreach(var row in flags.RootElement.GetProperty("rows").EnumerateArray())
        {
            bool silent=row.GetProperty("silent").GetBoolean();float speed=row.GetProperty("speedMps").GetSingle();
            float distance=0;int bucket=0,rotation=0,frame=0;
            foreach(var expected in row.GetProperty("frames").EnumerateArray())
            {
                var joint=NativeTrackAudio.TickJoint(ref distance,ref bucket,ref rotation,speed,expected.GetProperty("dt").GetSingle(),!silent);
                Check($"silent rail {silent} {speed} m/s frame {frame++}",joint.Play==expected.GetProperty("play").GetBoolean() &&
                    bucket==expected.GetProperty("bucket").GetInt32() && rotation==expected.GetProperty("rotation").GetInt32() &&
                    Math.Abs(distance-expected.GetProperty("distance").GetSingle())<1e-5,"original is_silent clatter path executed");
            }
        }
    }
}
