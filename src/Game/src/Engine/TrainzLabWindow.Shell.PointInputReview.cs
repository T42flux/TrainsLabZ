using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildPointInputReviewScenario(string map)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new ShellStep{Name=name,Run=run,Done=done,MaxFrames=max});
        NativePointControl? point=null;int acknowledged=0;sbyte wanted=0;
        Step("load real point/VM input world",()=>BeginShellLoad(_shellMenu!.Sessions(map).First()));
        Step("wait for point world",null,()=>_shellState==ShellStateKind.Driver,4800);
        Step("wait for initial VM frames",()=>acknowledged=_gslHost?.FramesAcknowledged??0,
            ()=>_gslHost is {Available:true} h&&h.FramesAcknowledged>=acknowledged+3,1800);
        Step("point input uses a global position on a trailing approach",()=>
        {
            var owner=_nativeSession!.Junctions!;
            RecordShellCheck("all original point records have one current input owner",
                ReferenceEquals(owner,_network!.JunctionController)&&
                owner.MappedVertices.Count()==owner.Records.Count,null);
            point=owner.MappedVertices.Where(v=>!_sim!.IsVertexLockedByAnyTrain(v))
                .Select(v=>owner.TryGetPointControl(v,out var p,out _)?p:null).First(p=>p is not null);
            sbyte before=owner.Branch(point!.Knot);int publications=owner.BranchPublications;
            int trailing=point.Positions[0].Edge;
            bool ok=ToggleJunctionSwitch(point.Vertex,trailing,out string reason);
            wanted=(sbyte)((before+1)%point.Positions.Count);
            RecordShellCheck("keyboard switch cycles native point exactly once from a trailing arm",
                ok&&owner.Branch(point.Knot)==wanted&&owner.BranchPublications==publications+1,reason);
            acknowledged=_gslHost!.FramesAcknowledged;
        });
        Step("wait for updated point VM readback",null,
            ()=>_gslHost!.FramesAcknowledged>=acknowledged+4,1800);
        Step("VM readback cannot revert player throw",()=>
        {
            var owner=_nativeSession!.Junctions!;
            var feeds=new SimGslState{Sim=_sim}.GslJunctions;
            RecordShellCheck("VM feed carries global native point byte",
                feeds.Single(j=>j.Node==point!.Vertex).Direction==wanted,null);
            RecordShellCheck("player point remains selected after multiple VM exchanges",
                owner.Branch(point!.Knot)==wanted,null);
        });
        Step("real pointer drag cancels and tap commits one global point",()=>
        {
            var owner=_nativeSession!.Junctions!;var p=point!;
            _camera!.Position=_network!.Vertex(p.Vertex)+new Vector3(30,35,30);
            _camera.LookAt(_network.Vertex(p.Vertex));
            _junctionOverlayVisible=true;
            _junctionOverlay!.Build(_network,_sim,ActiveShellTrain(),_camera,ClientSize.X,ClientSize.Y,true);
            var arrow=_junctionOverlay.Arrows.First(a=>a.Vertex==p.Vertex&&!a.Selected);
            Vector2 hit=arrow.HitPoint/MathF.Max(.1f,_ui!.Scale);
            sbyte before=owner.Branch(p.Knot);int publications=owner.BranchPublications;
            _uiPressedControl=null;
            HandleUiPointer(hit,true,true);HandleUiPointer(hit+new Vector2(25,0),false,true);
            HandleUiPointer(hit,false,false);
            RecordShellCheck("drag does not change native point or publish a throw",
                owner.Branch(p.Knot)==before&&owner.BranchPublications==publications,null);
            HandleUiPointer(hit,true,true);HandleUiPointer(hit,false,false);
            wanted=arrow.PointState!.Value;
            RecordShellCheck("actual release on arrow commits exactly its displayed native point",
                owner.Branch(p.Knot)==wanted&&owner.BranchPublications==publications+1,null);
            acknowledged=_gslHost!.FramesAcknowledged;
        });
        Step("wait for tapped point VM readback",null,
            ()=>_gslHost!.FramesAcknowledged>=acknowledged+4,1800);
        Step("tapped point survives VM frames",()=>RecordShellCheck(
            "tap remains selected after multiple VM exchanges",
            _nativeSession!.Junctions!.Branch(point!.Knot)==wanted,null));
    }
}
