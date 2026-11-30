using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    /// <summary>Actual normal-session/Scene regression, including the 15 model
    /// identities not referenced by the ten native-query consist assets. Those
    /// single-car test lists are fixtures, not claimed original saved consists.</summary>
    private void BuildSpawnedBogieScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        var rows=new List<object>();
        var selected=new HashSet<string>(StringComparer.Ordinal);
        var selectedBones=new HashSet<string>(StringComparer.Ordinal);
        // Independent basis evaluation from the retained original SKEL values;
        // do not call the production matrix converter as its own expectation.
        static Vector3 SourceBonePoint(Vector3 gl,TrainzLab.Assets.VehicleBoneBinding? bone)
        {
            if(bone is null)return gl;
            var r=bone.NativeRotation;var t=bone.NativeTranslation;
            float x=gl.X,y=-gl.Z,z=gl.Y;
            float nx=(r[0]*x+r[1]*y)+r[2]*z+t.X;
            float ny=(r[3]*x+r[4]*y)+r[5]*z+t.Y;
            float nz=(r[6]*x+r[7]*y)+r[8]*z+t.Z;
            return new(nx,nz,-ny);
        }
        static Matrix4 SourceBoneMatrix(TrainzLab.Assets.VehicleBoneBinding? bone)
        {
            Vector3 o=SourceBonePoint(Vector3.Zero,bone);
            return new(new Vector4(SourceBonePoint(Vector3.UnitX,bone)-o,0),
                new Vector4(SourceBonePoint(Vector3.UnitY,bone)-o,0),
                new Vector4(SourceBonePoint(Vector3.UnitZ,bone)-o,0),new Vector4(o,1));
        }
        // Frozen pre-append identities: extending the catalog must not silently
        // reduce or replace the independently verified original68 coverage.
        var original68=("-1:100039 -1:101221 -1:100062 -1:100059 -1:100058 -1:100029 -1:100106 -1:100108 -1:100107 -1:100758 -1:100090 -1:100049 -1:100763 -1:100030 -1:100820 -1:101251 -1:101246 -1:101248 -1:101242 -1:101249 -1:100018 -1:100816 -1:100814 -1:100815 -1:100817 -1:100770 -1:100048 -1:100828 -1:101292 -1:100861 -1:100812 -1:101222 -1:100754 -1:101153 -1:101154 523:400 -1:100007 -1:100778 -1:101060 -18:1100 -1:100086 -1:100012 -1:100017 -1:100046 -1:100929 -1:1 -1:100160 -1:100066 -1:101224 -1:100131 -1:101220 -1:100087 -1:100092 -1:100871 -1:100085 -1:100043 -1:100135 -1:100159 -1:100163 -1:100161 -1:100162 -1:100117 -1:100118 -1:101229 37319:10000 37319:10005 37319:10009 37319:10010").Split(' ').ToHashSet(StringComparer.Ordinal);
        var routes=new[]{"outback-australia","british-midlands","usa-city-and-country"};
        foreach(string map in routes)
        {
            List<QuickDriveSavedConsist> cases=[];
            Step("load spawned-bogie route "+map,()=>BeginShellLoad(_shellMenu!.Sessions(map).First()));
            Step("wait for spawned-bogie route "+map,done:()=>_shellState==ShellStateKind.Driver,max:4800);
            Step("pause and resolve every model "+map,()=>
            {
                PauseShell("spawned-bogie regression");EnsureQuickDriveSavedConsists();
                // The interactive catalogue is cached across map changes;
                // independently exercise this map's source-part validator.
                var validated=QuickDriveVehicleTemplates.Load(_scene!.Assets,
                    Path.Combine(_scene.Assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json"));
                cases=BuildQuickDriveNewTrainRows().ToList();
                var used=cases.SelectMany(c=>c.Vehicles).Select(c=>c.Kuid).ToHashSet(StringComparer.Ordinal);
                // The fixture exercises the same factory, native admission and
                // actual Scene renderer for every remaining installed model.
                foreach(var template in _quickDriveVehicleTemplates!.Values.Where(t=>original68.Contains(t.Kuid)).OrderBy(t=>t.Kuid,StringComparer.Ordinal))
                    if(!used.Contains(template.Kuid))cases.Add(new("fixture:"+template.Kuid,template.Name,
                        new[]{new QuickDriveSavedVehicle(template.Kuid,true)},new string('0',64)));
                RecordShellCheck(map+": all68 model templates load in declared GL attachment space",
                    original68.Count==68&&original68.All(validated.ContainsKey)&&cases.Count==25&&
                    cases.SelectMany(c=>c.Vehicles).Select(c=>c.Kuid).ToHashSet(StringComparer.Ordinal).SetEquals(original68),null);
                foreach(var template in _quickDriveVehicleTemplates.Values.Where(t=>!original68.Contains(t.Kuid)).OrderBy(t=>t.Kuid,StringComparer.Ordinal))
                    cases.Add(new("appended-model:"+template.Kuid,template.Name,
                        new[]{new QuickDriveSavedVehicle(template.Kuid,true)},new string('0',64)));
                RecordShellCheck(map+": added34 source models separately extend original68 coverage",
                    validated.Count==102&&_quickDriveVehicleTemplates.Count==102&&cases.Count==59&&
                    cases.Skip(25).SelectMany(c=>c.Vehicles).Select(c=>c.Kuid).Distinct().Count()==34,null);
                RecordShellCheck(map+": all134 source bone occurrences retain original part identities",
                    validated.Values.Sum(t=>t.Parts.Count(p=>p.BoneBinding is not null))==134,null);
            });
            // Ten original-query lists plus fifteen explicit single-car fixtures.
            // Additional34 models are independently identified positives.
            for(int ci=0;ci<59;ci++)
            foreach(bool forward in new[]{true,false})
            {
                int ordinal=ci;bool facing=forward;
                Step(map+": spawn and measure "+ordinal+" "+facing,()=>
                {
                    if(ordinal>=cases.Count)throw new InvalidDataException("Model regression case coverage changed.");
                    var source=cases[ordinal];NativeQuickDrivePlacementPlan? plan=null;
                    var route=_sim!.AuthoredGeometry!.Route;
                    foreach(var key in route.Source.Links.Keys.OrderByDescending(key=>route.Route.TryLength((int)key,out float len)?len:0))
                    {
                        if(!route.Route.TryLength((int)key,out float length))continue;
                        try{plan=NativeQuickDrivePlacement.Prepare(_sim,_scene!.Assets,source,_quickDriveVehicleTemplates!,
                            new((int)key,length*.75f,false),facing);break;}
                        catch(InvalidDataException){ }
                    }
                    if(plan is null)throw new InvalidDataException("No genuine rail placement fits "+source.Name);
                    if(!_sim.TryAdmitQuickDrivePlacement(plan,out string reason))throw new InvalidDataException(reason);
                    _nativeSession!.Readback.PublishControlInputs();_nativeSession.Readback.Publish(0);
                    float maxAttachment=0,maxLocal=0,maxBone=0;int bogies=0,cars=0,boneParts=0;
                    foreach(var car in plan.Train.Vehicles)
                    {
                        cars++;selected.Add(map+"|"+car.Spec.Traincar+"|"+facing);
                        var instance=_scene!.Consists[car.SourceConsistIndex];
                        int start=instance.VehiclePartStarts[car.SourceVehicleIndex],count=instance.VehiclePartCounts[car.SourceVehicleIndex];
                        var bodyPart=instance.Parts.Skip(start).Take(count).First(p=>!p.IsBogey);
                        Matrix4 body=(bodyPart.BoneMatrix*bodyPart.LocalModel).Inverted()*bodyPart.Model;
                        var template=_quickDriveVehicleTemplates![car.Spec.Traincar];
                        for(int p=0;p<count;p++)
                        {
                            var draw=instance.Parts[start+p];var original=template.Parts[p];
                            maxLocal=MathF.Max(maxLocal,(draw.LocalModel.Row3.Xyz-original.Offset).Length);
                            Matrix4 sourceBone=SourceBoneMatrix(original.BoneBinding);
                            foreach(var point in new[]{Vector3.Zero,Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ,new Vector3(.37f,-.19f,.23f)})
                                maxBone=MathF.Max(maxBone,(Vector3.TransformPosition(point,draw.BoneMatrix)-SourceBonePoint(point,original.BoneBinding)).Length);
                            if(original.BoneBinding is not null)
                            {boneParts++;selectedBones.Add(map+"|"+car.Spec.Traincar+"|"+p+"|"+facing);}
                            if(!draw.IsBogey)continue;
                            bogies++;
                            Vector3 expected=Vector3.TransformPosition(original.Offset,body);
                            // The physical pivot retains its original attachment;
                            // a child draw is displaced from it by original SKEL.
                            Matrix4 physicalPivot=sourceBone.Inverted()*draw.Model;
                            maxAttachment=MathF.Max(maxAttachment,(physicalPivot.Row3.Xyz-expected).Length);
                            if(!float.IsFinite(draw.WorldMin.Y)||!float.IsFinite(draw.WorldMax.Y)||draw.WorldMin.Y>draw.WorldMax.Y)
                                throw new InvalidDataException("Invalid actual bogie draw bounds "+car.SourceKey);
                        }
                    }
                    rows.Add(new{map,source=source.Kuid,source.Name,original68=ordinal<25,forward=facing,cars,bogies,boneParts,maxAttachment,maxLocal,maxBone,
                        nativeActors=plan.Train.Vehicles.All(c=>_scene!.NativePublishedPose(c.SourceConsistIndex,c.SourceVehicleIndex)is not null)});
                    RecordShellCheck(map+": "+source.Name+" "+facing+" actual bogie frames retain original local attachments",
                        maxAttachment<.001f&&maxLocal==0&&plan.Train.Vehicles.All(c=>_scene!.NativePublishedPose(c.SourceConsistIndex,c.SourceVehicleIndex)is not null),
                        "cars="+cars+" bogieChunks="+bogies+" maxAttachmentMetres="+maxAttachment.ToString("R"));
                    RecordShellCheck(map+": "+source.Name+" "+facing+" actual child bone frames match raw original SKEL",
                        maxBone<.00001f,"boneParts="+boneParts+" maxBoneMetres="+maxBone.ToString("R"));
                    if(!_sim.TryDeleteQuickDrivePlacement(plan.Train.Vehicles.ToArray(),plan.Train,out reason))throw new InvalidDataException(reason);
                });
            }
            Step("all spawned frames covered "+map,()=>
            {
                RecordShellCheck(map+": every original68 identity rendered in both facings",
                    original68.All(k=>selected.Contains(map+"|"+k+"|True")&&selected.Contains(map+"|"+k+"|False")),null);
                RecordShellCheck(map+": additional34 identities rendered in both facings",
                    selected.Count(k=>k.StartsWith(map+"|",StringComparison.Ordinal))==204,null);
                RecordShellCheck(map+": every134 source bone occurrence rendered in both facings",
                    selectedBones.Count(k=>k.StartsWith(map+"|",StringComparison.Ordinal))==268,null);
            });
        }
        Step("write spawned-bogie render metrics",()=>
        {
            string path=Path.Combine(_options.StateDir??".","spawned-bogie-models.json");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path,JsonSerializer.Serialize(new{schema="spawned-bogie-render-acceptance/1",
                source="unchanged ten native-query lists plus15 original model fixtures, separately34 appended single-car fixtures",rows},
                new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
