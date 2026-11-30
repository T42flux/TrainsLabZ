using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void LayoutScaledQuickMenu87(float w)
    {
        var g=RemainingUiScale87.QuickMenu(w,ShellUiH,MobileUiMetricWidth87(w),MobileUiMetricHeight87(ShellUiH));
        void Button(string id,(float X,float Y,float W,float H) r)
        {DriverButton(id,"QuickDrive",r.X,r.Y,r.W,r.H,OpenQuickDriveOptions);_shellControls[^1].HitOnly=true;}
        if(_quickDriveMenuOpen)Button("quickdrive-menu-entry",g.Entry);
    }
    private void DrawScaledQuickMenu87(float w)
    {
        var g=RemainingUiScale87.QuickMenu(w,ShellUiH,MobileUiMetricWidth87(w),MobileUiMetricHeight87(ShellUiH));
        float s=g.Scale,d=2.4f*s;
        if(_quickDriveMenuOpen&&_shellControls.FirstOrDefault(c=>c.Id=="quickdrive-menu-entry")is{}entry)
        {
            DrawQuickDriveEntryCentre(entry.X,entry.Y,entry.W,entry.H,d);
            DrawQuickDriveMenuButton922(entry,d);
            _ui!.AndroidText(entry.X+31*s,entry.Y+23*s,entry.Text,Vector4.One,d);
        }
    }
}
