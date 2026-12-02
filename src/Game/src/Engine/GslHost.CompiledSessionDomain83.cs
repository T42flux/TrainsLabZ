using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceConsistController83(string SessionId,int RuleIndex,int X,int Y,int Width,int Height,
    string CatalogSha256,JsonElement Catalog);

public sealed partial class GslHost
{
    public SourceConsistController83? DirectConsistController83 {get;private set;}
    private CompiledSessionEffectResult83 ApplyCompiledSessionDomain83(CompiledSessionEffectRequest83 request)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No actual native session world.");
        var p=request.Properties;
        if(request.ClassName=="DriverCommandRule")
        {
            if(!world.DriverCommandAssets.Initialized)throw new InvalidOperationException("The world's installed command catalogue is not initialized.");
            var selected=new List<string>();
            if(CompiledSessionProperties83.Find(p,"commands")is{}commands)
                foreach(var row in commands.EnumerateObject().Where(x=>int.TryParse(x.Name,out _)).OrderBy(x=>int.Parse(x.Name)))
                    if(row.Value.TryGetProperty("kuid",out var kuid))selected.Add(CompiledSessionProperties83.Scalar(kuid));
            if(selected.Count==0&&!CompiledSessionProperties83.Flag(p,"drivercommandrule.modified"))selected.AddRange(DriverCommandAssetAvailability.OriginalDefaults);
            world.DriverCommandAssets.Restore(selected.Where(world.DriverCommandAssets.IsInstalled).Distinct(StringComparer.Ordinal).ToArray());
            compiledSessionsBaseCalls83++;return new(true);
        }
        if(request.ClassName=="DriverSetupRule")
            return request.SourceProgramSha25698 == HighlandDriverSetup98.ProgramSha
                ? BeginHighlandDriverSetup98(request)
                : BeginDirectDriverSetup83(request);
        if(request.ClassName=="DriverScheduleRule")
        {
            var owner=DriversInProcess83;
            var selector=CompiledSessionProperties83.Find(p,"s_driver")??throw new InvalidDataException("No authored schedule driver selector.");
            string name=CompiledSessionProperties83.Text(selector,"t_driver");
            var driver=owner.Drivers.FirstOrDefault(item=>item.Name==name)
                ??throw new InvalidDataException("Authored schedule requires an actual driver named "+name);
            if(driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))
                throw new InvalidDataException("The schedule driver has no valid train: "+name);
            var mutation=SourceDriverSchedule98.SelectEdit(p,driver.Commands.Count>0);
            if(mutation!=DriverScheduleEdit98.None)
            {
                var source=CompiledSessionProperties83.Find(p,"driver-commands")??JsonSerializer.SerializeToElement(new{});
                owner.ApplyAuthoredSchedule98(driver,DecodeInProcessQueue83(source),CompiledSessionProperties83.Flag(source,"drivercommands.repeat"),
                    mutation,()=>EndInProcessDriverQueue83(driver));
            }
            compiledSessionsBaseCalls83++;return new(true);
        }
        if(request.ClassName=="ConsistDataHandler")
        {
            string path=ResolveCompiledSessionsCatalogue()??throw new InvalidDataException("No source session catalogue.");
            string root=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"..",".."));
            byte[] raw=File.ReadAllBytes(Path.Combine(root,"catalog","quickdrive_consists.json"));
            using var document=JsonDocument.Parse(raw);
            int x=checked((int)CompiledSessionProperties83.Number(p,"xpos",50)),y=checked((int)CompiledSessionProperties83.Number(p,"ypos",100)),
                width=checked((int)CompiledSessionProperties83.Number(p,"xsize",240)),height=checked((int)CompiledSessionProperties83.Number(p,"ysize",200));
            if(width<=0||height<=0)throw new InvalidDataException("Invalid original ConsistData browser dimensions.");
            DirectConsistController83=new(request.SessionId,request.RuleIndex,x,y,width,height,
                Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),document.RootElement.Clone());
            compiledSessionsBaseCalls83++;return new(true);
        }
        throw new InvalidDataException("No direct native session domain owner for "+request.ClassName);
    }
}
