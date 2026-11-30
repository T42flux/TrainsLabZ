using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void ToggleQuickDriveMenu()
    {
        bool open=!_quickDriveMenuOpen;
        CloseDriverToolbarMenus();
        _driverRosterOpen=false;
        if(open && !_quickDriveMinimized){CompleteQuickDriveWindow83();_quickDriveOpen=false;}
        CloseDriverCommandMenu();CancelFreeCameraGesture();
        _quickDriveMenuOpen=open;
    }

    private void OpenQuickDriveOptions()
    {
        if(!_quickDriveOpen&&!_quickDriveMinimized)BeginEnvironmentDraft92();
        if(!_quickDriveOpen&&!_quickDriveMinimized&&_sim is {} world)
            _quickDriveControlMode=world.NativeDriverMode;
        CloseDriverToolbarMenus();
        _driverRosterOpen=false;
        CloseDriverCommandMenu();CancelFreeCameraGesture();
        PrepareQuickDriveWindow83(ShellUiW,ShellUiH);
        InitializeQuickDriveHelp115();
        _quickDriveOpen=true;
        _quickDriveMinimized=false;
    }

    // All toolbar buttons transfer ownership atomically. Clearing just the
    // four older flags leaves the rule/book dropdown painted underneath.
    private void CloseDriverToolbarMenus()
    {CloseSourceMiscTools83();_driverMenuOpen=_driverCameraOpen=_driverToolsOpen=_driverHelpOpen=_quickDriveMenuOpen=false;}

    private void ToggleDriverToolbarMenu(string menu)
    {
        bool open=menu switch
        {
            "main"=>!_driverMenuOpen,"camera"=>!_driverCameraOpen,
            "tools"=>!_driverToolsOpen,"help"=>!_driverHelpOpen,
            _=>false,
        };
        CloseDriverToolbarMenus();
        _driverRosterOpen=false;
        CloseDriverCommandMenu();CancelFreeCameraGesture();
        switch(menu)
        {
            case "main":_driverMenuOpen=open;break;
            case "camera":_driverCameraOpen=open;break;
            case "tools":_driverToolsOpen=open;break;
            case "help":_driverHelpOpen=open;break;
        }
    }

    private void CloseQuickDrive()
    {
        ResetQuickDriveDateInput98();
        _environmentDraft92=null;
        CloseQuickDriveNested111();
        CompleteQuickDriveWindow83();
        _quickDriveOpen=_quickDriveMinimized=false;
        _quickDriveWasOpen=false;
    }

    private void MinimizeQuickDrive()
    {
        ResetQuickDriveDateInput98();
        CompleteQuickDriveWindow83();
        CloseDriverToolbarMenus();
        _quickDriveMinimized=true;
        _quickDriveTipOpen=false;
    }

    private void LayoutQuickDriveMenu(float w)
    {
        if(RemainingMobileScale87){LayoutScaledQuickMenu87(w);return;}
        if(_quickDriveMenuOpen)
        {
            // Original clip33.0s, actual3200x1440 frame (game3020x1440):
            // rule-menu outer2580,86..3020,226; entry2610,90..3000,192.
            DriverButton("quickdrive-menu-entry","QuickDrive",w*2610/3020f,ShellUiH*90/1440f,
                w*390/3020f,ShellUiH*102/1440f,OpenQuickDriveOptions);
            _shellControls[^1].HitOnly=true;
        }
    }

    // The button strip has an alpha-zero centre. Fill only its transparent
    // face with the original opaque menu-panel texture, retaining one rim.
    private void DrawQuickDriveEntryCentre(float x,float y,float w,float h,float density)
    {
        if(Art("hud_elements.png") is not UiImage im)return;
        _ui!.ImageRegion(im,x,y,w,h,5,37,118,34,Vector4.One);
    }

    private void DrawQuickDriveMenu(float w)
    {
        if(RemainingMobileScale87){DrawScaledQuickMenu87(w);return;}
        float density=2.4f*ShellUiH/1440f;
        if(_quickDriveMenuOpen && _shellControls.FirstOrDefault(c=>c.Id=="quickdrive-menu-entry") is {} entry)
        {
            DrawQuickDriveEntryCentre(entry.X,entry.Y,entry.W,entry.H,density);
            DrawQuickDriveMenuButton922(entry,density);
            // One button skin beneath the QuickDrive label.
            // Native14px face: ink2645,117..2801,145, left aligned.
            _ui!.AndroidText(w*2641/3020f,ShellUiH*113/1440f,entry.Text,Vector4.One,density);
        }
    }
}
