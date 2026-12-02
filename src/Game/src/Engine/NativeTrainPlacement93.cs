using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

/// <summary>Native editor placement planner. Uses the original front-plane/
/// coupler/contact law (51ff94/541af8), native traversal and admitted model spans.
/// It does not call Driver QuickDrive, spawn owners or assign script identities.</summary>
public static class NativeTrainPlacement93
{
    public static IReadOnlyList<NativeTrainVehicleEdit93> Plan(NativeEditorTrain93 template,NativeAuthoredRouteBinding actualRoute,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> actualModels,NativeTrackCoordinate clickedFrontPlane,byte layer,bool reverse,string? firstName=null,bool physicalEnds98=false,int? grabbedOrdinal98=null)
    {
        if(template.Vehicles.Count==0)throw new InvalidDataException("An empty native record is not a train template.");
        var rows=template.Vehicles;var spans=new List<NativeVehicleTrackOffsets>();var slack=new List<float>();
        foreach(var car in rows)
        {
            string key=$"{car.Resource.User}:{car.Resource.Content}";if(!actualModels.TryGetValue(key,out var model)||model.Spec.Traincar!=key||model.Spec.Source=="fallback"||model.Spec.Engine is null)throw new InvalidDataException("Native train template has no admitted actual model/physics: "+key);
            if (model.PreparedResource98 is { } prepared && prepared != car.Resource)
                throw new InvalidDataException("Native train placement requires its exact prepared model revision: " + car.Resource);
            var s=model.Offsets;if(!new[]{s.FrontCoupler,s.RearCoupler,s.Bogie0,s.Bogie1}.All(float.IsFinite)||s.FrontCoupler+s.RearCoupler<=0)throw new InvalidDataException("Actual train model has invalid source contact spans.");spans.Add(s);slack.Add(model.Spec.MaxCouplerGap);
        }
        var route=actualRoute.Route;
        NativeTrackCoordinate Walk(NativeTrackCoordinate c,float delta){var r=NativeTrackTraversal.Advance(route,c,delta);if(!r.Completed)throw new InvalidDataException("Native train does not fit the actual connected current source route.");return r.Coordinate;}
        bool Inverted(int i) => physicalEnds98 && (rows[i].Reversed ^ reverse);
        float Front(int i) => Inverted(i) ? spans[i].RearCoupler : spans[i].FrontCoupler;
        float Rear(int i) => Inverted(i) ? spans[i].FrontCoupler : spans[i].RearCoupler;
        var reference = Walk(clickedFrontPlane, 0);
        var coordinates = new NativeTrackCoordinate[rows.Count];
        int anchor = grabbedOrdinal98 ?? 0;
        coordinates[anchor] = grabbedOrdinal98.HasValue ? reference : Walk(reference, -Front(0));
        // Keep the grabbed vehicle on the picked rail. Walking through the
        // head and back can choose a different branch at a turnout.
        for (int i = anchor - 1; i >= 0; i--)
        {
            var front = Walk(coordinates[i + 1], Front(i + 1));
            var gap = Walk(front, slack[i + 1] * .5f);
            coordinates[i] = Walk(gap, Rear(i));
        }
        for (int i = anchor + 1; i < rows.Count; i++)
        {
            var rear = Walk(coordinates[i - 1], -Rear(i - 1));
            var gap = Walk(rear, -slack[i] * .5f);
            coordinates[i] = Walk(gap, -Front(i));
        }
        if (grabbedOrdinal98.HasValue)
        {
            Walk(coordinates[0], Front(0));
            Walk(coordinates[^1], -Rear(rows.Count - 1));
        }
        var edits=new List<NativeTrainVehicleEdit93>();
        for(int i=0;i<rows.Count;i++)
        {
            var source=rows[i];bool reversed=source.Reversed^reverse;var c=coordinates[i];
            if(reversed){if(!route.TryLength(c.Edge,out float length))throw new InvalidDataException("Current native vehicle coordinate lost its owning curve.");c=c with{Distance=length-c.Distance,Flipped=!c.Flipped};}
            edits.Add(DescribeAt98(route, i==0&&firstName is not null?firstName:source.Name, i, layer, c, reversed)
                with { RunningNumber98 = source.RunningNumber98 });
        }
        return edits.AsReadOnly();
    }

    internal static NativeTrainVehicleEdit93 DescribeAt98(NativeAuthoredTrackRoute route, string name, int ordinal,
        byte layer, NativeTrackCoordinate c, bool reversed)
    {
        var sample=route.Sample(c);var p=sample.Position;var sector=sample.Sector;var tangent=route.Tangent(c);float yaw=MathF.Atan2(-tangent.X,-tangent.Y);
            // Native output keeps sector/local binary32 coordinates. Requests
            // are canonicalized without converting through a global-first float.
            int sx=(short)sector,sy=(short)(sector>>16);double x=p.X,y=p.Y;
            while(x<0){sx--;x+=720;}while(x>=720){sx++;x-=720;}while(y<0){sy--;y+=720;}while(y>=720){sy++;y-=720;}
            if(sx<short.MinValue||sx>short.MaxValue||sy<short.MinValue||sy>short.MaxValue)throw new InvalidDataException("Native train placement exceeded signed sectors.");
            var position=SurveyorNativeCoordinate.FromLocal((short)sx,(short)sy,(float)x,(float)y,p.Z);
        return new(ordinal,name,layer,c,position,BitConverter.SingleToUInt32Bits(yaw),reversed);
    }
}
