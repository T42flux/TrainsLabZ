namespace TrainzLab.Engine;

// Focused source contracts callable by the retained acceptance entrypoint. This
// exercises the actual typed policies, never manufactures a live world result.
internal static class IndustryPolicyChecks922
{
    private sealed class Host:IIndustryEffects922
    {
        internal readonly List<string> Calls=[];
        internal bool InputAvailable=true;
        public bool Input(string p){Calls.Add("input:"+p);return InputAvailable;}
        public void Started(string p)=>Calls.Add("started:"+p);public void Output(string p)=>Calls.Add("output:"+p);
        public void Finished(string p)=>Calls.Add("finished:"+p);public void Cancelled(string p)=>Calls.Add("cancelled:"+p);
        public void Enable(string p,bool value)=>Calls.Add("enable:"+p+":"+value);
        public void Frame(string p,float value)=>Calls.Add("frame:"+p+":"+value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public void Loop(string p)=>Calls.Add("loop:"+p);public void Stop(string p)=>Calls.Add("stop:"+p);
        public void Particles(string p)=>Calls.Add("pfx:"+p);public void Post(string a,string b)=>Calls.Add("post:"+a+":"+b);
        public void ReplayStopped()=>Calls.Add("replay");public void Reenter()=>Calls.Add("reenter");
    }
    internal static object Run()
    {
        int checks=0;
        void Check(bool value,string name){checks++;if(!value)throw new InvalidDataException(name);}
        IndustryVehicleContext922 Context(IndustryCommand922 command,string trigger,int relation=1,bool facing=true,bool direction=true,bool stopped=false,float speed=0)
            =>new(command,trigger,relation,facing,direction,stopped,speed);
        foreach(var cls in new[]{"PulpMill","CoalMine","lumber_mill","forestry","steam_filling_station","MultipleIndustry"})
        {
            Check(IndustryPolicies922.HasSourcePolicy(cls),"source class policy missing");
            Check(IndustryPolicies922.Destinations(cls).Length>0,"source destinations missing");
        }
        foreach(bool facing in new[]{false,true})foreach(int relation in new[]{-1,0,1})foreach(bool stopped in new[]{false,true})
        foreach(string trigger in new[]{"goods_out_t0","goods_out_t1","goods_out_t2","goods_out_t3","foreign"})
        {
            int oriented=facing?relation:-relation;bool expected=oriented==-1&&trigger=="goods_out_t0"||oriented==1&&trigger=="goods_out_t3"||stopped&&trigger!="foreign";
            Check(IndustryPolicies922.SupportsStopped("PulpMill",Context(IndustryCommand922.Load,trigger,relation,facing,stopped:stopped))==expected,"Pulp source stop predicate");
            Check(!IndustryPolicies922.SupportsStopped("PulpMill",Context(IndustryCommand922.Unload,trigger,relation,facing,stopped:stopped)),"Pulp wrong command admitted");
        }
        foreach(bool direction in new[]{false,true})foreach(bool facing in new[]{false,true})foreach(int relation in new[]{-1,0,1})
        {
            int oriented=direction?relation:-relation;Check(IndustryPolicies922.SupportsStopped("MultipleIndustry",Context(IndustryCommand922.None,"trig0",relation,facing,direction))==(oriented==1),"classic multi direction is not the obsolete facing inverse");
        }
        foreach(string cls in new[]{"PulpMill","CoalMine","lumber_mill","steam_filling_station","PowerStation"})
        {
            string trigger=cls switch{"PulpMill"=>"woodchips_in","CoalMine"=>"out_load2","lumber_mill"=>"woodchips_t","steam_filling_station"=>"in_load0",_=>"anything"};var command=cls is "CoalMine" or "lumber_mill"?IndustryCommand922.Load:IndustryCommand922.Unload;
            Check(IndustryPolicies922.Reports(cls,Context(command,trigger,speed:-5),true,true).Length==0,"moving lower bound must be strict");
            Check(IndustryPolicies922.Reports(cls,Context(command,trigger,speed:5),true,true).Length==0,"moving upper bound must be strict");
            Check(IndustryPolicies922.Reports(cls,Context(command,trigger,speed:4.99f),true,true).Length==1,"moving source transfer missing");
        }
        var steam=IndustryPolicies922.Reports("steam_filling_station",Context(IndustryCommand922.Load,"out_load0"),false,true);Check(steam.Select(t=>t.Queue).SequenceEqual(new[]{"coal_in_out","water_out"})&&steam.All(t=>t.Side==IndustrySide922.Right),"steam dual queue order/side");
        var multi=IndustryPolicies922.Reports("MultipleIndustry",Context(IndustryCommand922.Load,"trig1"),false,true,(q,loading)=>q is "coal_q" or "water_q");Check(multi.Select(t=>t.Queue).SequenceEqual(new[]{"coal_q","water_q"}),"classic multi must honor source recipe direction and queue order");
        foreach(string cls in new[]{"lumber_mill","CoalMine"})
        {
            var state=new IndustryScriptState922(cls);var h=new Host();state.NotifyStarted(IndustryPolicies922.Process(cls),h);state.NotifyFinished(IndustryPolicies922.Process(cls),h);Check(!h.Calls.Any(c=>c.StartsWith("output:")),"process output must await real animation event");state.Message("Animation-Event","animstop",h);state.Message("Animation-Event","animstop",h);Check(h.Calls.Count(c=>c.StartsWith("output:"))==1&&h.Calls.Count(c=>c.StartsWith("finished:"))==1,"duplicate animation event duplicated process output");
            var restored=new IndustryScriptState922(cls);restored.Restore(state.Capture());Check(System.Text.Json.JsonSerializer.Serialize(restored.Capture())==System.Text.Json.JsonSerializer.Serialize(state.Capture()),"source event state not restored");
        }
        var forest=new IndustryScriptState922("forestry");var fh=new Host();forest.Initialize(fh);forest.NotifyFinished("tree_lopping",fh);Check(forest.WaitingForOutput&&!fh.Calls.Any(c=>c.StartsWith("output:")),"forestry output must wait");forest.Message("Animation-Event","longdrop",fh);forest.Message("Animation-Event","animfin",fh);forest.Message("Animation-Event","animfin",fh);Check(fh.Calls.Count(c=>c=="output:tree_lopping")==1&&fh.Calls.Count(c=>c=="finished:tree_lopping")==1&&fh.Calls.Count(c=>c=="replay")==1,"forestry source event ordering/duplicate guard");
        var pulp=new IndustryScriptState922("PulpMill");Check(pulp.Requirements(_=>1000,_=>true).Length==1&&pulp.Remaining("woodchips_q")==0,"Pulp request threshold must not set remaining until original less-than10condition");pulp.Requirements(_=>0,_=>true);Check(pulp.Remaining("woodchips_q")==242000,"Pulp waybill amount");pulp.NoteUnloaded("woodchips_q",242001);Check(pulp.Remaining("woodchips_q")==-1,"source signed waybill subtraction changed");
        return new{passed=true,checks,qualification="Source policy and callback-state components; no runtime class allowlist expansion or live-world acceptance inferred."};
    }

    internal static object RunProcesses(string assetsDirectory)
    {
        int checks=0;var rows=new List<object>();
        void Check(bool value,string name){checks++;if(!value)throw new InvalidDataException(name);}
        static uint N(System.Text.Json.JsonElement value,string key){if(!value.TryGetProperty(key,out var n))return 0;return n.ValueKind==System.Text.Json.JsonValueKind.Array?n[0].GetUInt32():n.GetUInt32();}
        var source=NativeIndustrySource83.InspectInputs922(Path.Combine(assetsDirectory,"maps/rosworth-vale-sp2"),false);
        foreach(var industry in source.Industries.Where(i=>i.ClassName is "PulpMill" or "lumber_mill" or "CoalMine" or "forestry" or "steam_filling_station" or "MultipleIndustry"))
        {
            var capacity=industry.Config.GetProperty("queues").EnumerateObject().ToDictionary(q=>q.Name,q=>N(q.Value,"size"),StringComparer.Ordinal);
            var quantities=industry.Config.GetProperty("queues").EnumerateObject().ToDictionary(q=>q.Name,q=>N(q.Value,"initial-count"),StringComparer.Ordinal);
            // Source steam refill starts at80k/100k; a train must first take
            // water to make space for its25k recipe. Model that actual quantity.
            if(industry.ClassName=="steam_filling_station")quantities["water_out"]=0;
            var initial=new Dictionary<string,uint>(quantities);var effects=new List<IndustryRuntime922.Effect>();int replay=0,reenter=0;
            var runtime=new IndustryRuntime922(industry,assetsDirectory,q=>quantities[q],q=>capacity[q],(q,n)=>quantities[q]=n,effects.Add,()=>replay++,()=>reenter++);
            string process=IndustryPolicies922.Process(industry.ClassName);runtime.Tick(0,0);runtime.Processes.Enable(process,false);
            for(int frame=1;frame<=150;frame++)runtime.Tick(frame*.1,frame);
            var saved=runtime.Capture();var restoredQuantities=new Dictionary<string,uint>(quantities);var restored=new IndustryRuntime922(industry,assetsDirectory,q=>restoredQuantities[q],q=>capacity[q],(q,n)=>restoredQuantities[q]=n,_=>{},()=>{},()=>{},false);restored.Restore(saved);
            for(int frame=151;frame<=1200;frame++){runtime.Tick(frame*.1,frame);restored.Tick(frame*.1,frame);}
            var recipe=industry.Config.GetProperty("processes").GetProperty(process);var expected=initial.ToDictionary(q=>q.Key,q=>(long)q.Value,StringComparer.Ordinal);
            foreach(var key in new[]{"inputs","outputs"})if(recipe.TryGetProperty(key,out var values))foreach(var amount in values.EnumerateObject())expected[amount.Value.GetProperty("queue").GetString()!]+=(key=="inputs"?-1:1)*(long)N(amount.Value,"amount");
            Check(expected.All(q=>quantities[q.Key]==q.Value),industry.ClassName+" real source recipe quantities");
            Check(quantities.All(q=>restoredQuantities[q.Key]==q.Value),industry.ClassName+" mid-process restore quantity continuity");
            Check(System.Text.Json.JsonSerializer.Serialize(runtime.Capture())==System.Text.Json.JsonSerializer.Serialize(restored.Capture()),industry.ClassName+" exact logical animation/process continuation");
            Check(runtime.Processes.Capture().Processes.All(p=>p.Phase==0),industry.ClassName+" actual source event completes process");
            Check(quantities.All(q=>q.Value<=capacity[q.Key]),"source queue capacity overflow");
            rows.Add(new{industry.ClassName,industry.RecordId,quantities,effects=effects.Count,replay,reenter});
        }
        Check(rows.Count==7,"all seven original new-class industry instances exercised");
        return new{passed=true,checks,instances=rows,qualification="Actual source recipe queues, strict source KIN/event arithmetic and mid-process save/restore components. No live-world actor/visual/vehicle loading acceptance inferred."};
    }
}
