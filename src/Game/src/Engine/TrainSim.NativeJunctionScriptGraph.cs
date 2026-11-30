using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal NativeJunctionGraphBinding BindSourceJunctionScripts(SceneAssets assets,
        NativeAuthoredRouteBinding route,NativeJunctionController controller)
    {
        BindOriginalPlayerJunctionEvents83(controller);
        return new()
        {
            Sources=NativeCompletionBindings93.ScriptSources(assets,controller),
            Knot=id=>route.Source.Knots[id],ReadBranch=route.Catalog.Branch,
            SelectedPassage=(knot,handle)=>route.Catalog.Neighbour(knot,handle)??uint.MaxValue,
            WriteBranch=route.Catalog.PublishBranch,CycleBranch=id=>route.Catalog.CycleBranch(id),
            Refresh=id=>{controller.Refresh(id,route.Catalog.Branch(id));PublishSourceJunctionChange83(id);},
            DeferBranch=(_,_)=>throw new NotSupportedException("Non-local Junction branch publication requires its original replication owner."),
            ReleaseReference=_=>
            {
                //1a8fb8->14e470 exits before any write for actual local+4=0.
                if(_worldPermission.Active!=0)throw new NotSupportedException("Remote Junction record reference release14e470 requires its replication owner.");
            },
        };
    }
}
