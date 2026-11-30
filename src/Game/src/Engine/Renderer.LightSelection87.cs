using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private readonly HeadlightSelection _headlights=new();
    private readonly record struct HeadlightUniforms(string Position,string Direction,string Power,string Range,string Cone);
    private static readonly HeadlightUniforms[] HeadlightNames=CreateHeadlightNames();
    private static HeadlightUniforms[] CreateHeadlightNames()
    {
        var names=new HeadlightUniforms[64];
        for(int i=0;i<names.Length;i++)names[i]=new($"uHeadlightPosition[{i}]",$"uHeadlightDirection[{i}]",
            $"uHeadlightPower[{i}]",$"uHeadlightRangeScale[{i}]",$"uHeadlightConeScale[{i}]");
        return names;
    }

    private void BindHeadlights(IReadOnlyList<SignalLampDraw>? lamps)
    {
        // A scene's renderer is an owning-context consumer, not a source of
        // callbacks. Rebuild current selections; retain capacity, not old lights.
        try
        {
            _headlights.Fill(lamps);
            if(_headlights.Values.Count>64)throw new InvalidDataException("OpenGL light adapter exceeds its64-light uniform capacity.");
            _shader.SetInt("uHeadlightCount",_headlights.Values.Count);
            for(int i=0;i<_headlights.Values.Count;i++)
            {
                var light=_headlights.Values[i];var names=HeadlightNames[i];
                _shader.SetVector3(names.Position,light.SurfacePosition??light.Center);
                _shader.SetVector3(names.Direction,light.SurfaceFacing??light.Facing!.Value);
                _shader.SetFloat(names.Power,light.SurfacePower);
                _shader.SetFloat(names.Range,light.SurfaceRangeScale);
                _shader.SetFloat(names.Cone,light.SurfaceConeScale);
            }
        }
        finally{_headlights.Clear();}
    }
}

/// <summary>Same first qualifying surface per key/order as GroupBy+First,
/// without per-frame grouping objects, result arrays or query adapters.</summary>
internal sealed class HeadlightSelection
{
    internal readonly List<SignalLampDraw> Values=[];
    private readonly HashSet<string> _keys=new(StringComparer.Ordinal);
    internal void Fill(IReadOnlyList<SignalLampDraw>? lamps)
    {
        Clear();
        if(lamps is null)return;
        if(lamps is SignalLampDraw[] array){foreach(var light in array)Add(light);}
        else if(lamps is List<SignalLampDraw> list){foreach(var light in list)Add(light);}
        else foreach(var light in lamps)Add(light);
    }
    private void Add(SignalLampDraw light)
    {
        if(light.Headlight&&light.SurfaceLight&&light.SurfacePower>0&&light.Facing is not null&&
            _keys.Add(light.SurfaceId??light.Center.ToString()))Values.Add(light);
    }
    internal void Clear(){Values.Clear();_keys.Clear();}
}
