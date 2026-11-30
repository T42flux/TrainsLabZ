using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The existing earned-award overlay, plus its original two-slot sibling.
/// Coordinates are native atlas units; paint and input use these same rectangles.</summary>
internal static class NativeDialogFooter926
{
    internal readonly record struct Plan(Vector4 Plate,Vector4 First,Vector4 Second,float Density,bool Pair);
    internal static Plan AtPlate(float x,float y,float density,bool pair)
    {
        if(!float.IsFinite(density)||density<=0)throw new ArgumentOutOfRangeException(nameof(density));
        return pair
            ?new(new(x,y,120*density,52*density),new(x+40*density,y+16*density,28*density,28*density),new(x+78*density,y+16*density,28*density,28*density),density,true)
            // Keep the single disc on the raised flat, not over its shoulder.
            // The old +16 placed the centre at32, left of the40-unit cap.
            :new(new(x,y,80*density,52*density),new(x+36*density,y+12*density,32*density,32*density),default,density,false);
    }
    internal static Plan AtFrame(Vector4 frame,float density,bool pair)
        =>AtPlate(frame.X+frame.Z-(pair?128:88)*density,frame.Y+frame.W-64*density,density,pair);
}

public sealed partial class TrainzLabWindow
{
    // Build93 changes standard tick/cross footers, NOT Settings, the compact
    // arrow popup, or genuine multi-choice/save-before-exit decisions.
    private static NativeDialogFooter926.Plan Build93Footer(NativeDialogFooter926.Plan plan,string first)
        =>plan.Pair&&(first is "quick-ok" or "hud-find-accept" or "save-name-accept" or "saved-delete-confirm" or "quick-route-delete-confirm")
            ?NativeDialogFooter926.AtPlate(plan.Plate.X+40*plan.Density,plan.Plate.Y,plan.Density,false):plan;
    private void DrawNativeDialogFooterPlate926(float x,float y,float width,float density)
        =>DrawFooterPlate97f10(x,y,width,density); // build97-fix10: same 9-slice, seamless edges, band snapped to its frame
    private void ApplyNativeDialogFooterHits926(NativeDialogFooter926.Plan plan,string first,string? second=null)
    {
        bool pair=plan.Pair;plan=Build93Footer(plan,first);
        if(pair&&!plan.Pair&&second is not null)_shellControls.RemoveAll(c=>c.Id==second);
        void Place(string id,Vector4 box)
        {
            var control=_shellControls.FirstOrDefault(c=>c.Id==id);
            if(control is null)return;
            control.X=box.X;control.Y=box.Y;control.W=box.Z;control.H=box.W;
        }
        Place(first,plan.First);if(plan.Pair&&second is not null)Place(second,plan.Second);
    }
    private void DrawNativeDialogFooter926(NativeDialogFooter926.Plan plan,string first,string? second=null,int firstRow=64,int secondRow=96)
    {
        plan=Build93Footer(plan,first);
        DrawNativeDialogFooterPlate926(plan.Plate.X,plan.Plate.Y,plan.Plate.Z,plan.Density);
        NativeStandardDialogButton(first,plan.First.X,plan.First.Y,plan.First.Z,firstRow);
        if(plan.Pair&&second is not null)NativeStandardDialogButton(second,plan.Second.X,plan.Second.Y,plan.Second.Z,secondRow);
    }
}
