#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly NativeSticks98 _svSticks98=new();
    private bool _svNativeStickTerrain98;

    private sealed class NativeSticks98
    {
        internal readonly int?[] Contacts=new int?[3];
        internal readonly Vector2[] Axes=new Vector2[3];
        internal (float Width,float Height) Viewport;
        internal void Reset()
        {
            Array.Clear(Contacts);
            Array.Clear(Axes);
        }
    }

    // Original IThumbStick activation reads the applied navigation preference.
    // Pointer leases and world strokes can block input without removing the pads.
    private bool SurveyorAnalogVisible98=>SurveyorOriginalActive93&&EditorCompassOwner93&&
        ReadAppliedSurveyorThumbsticks93()&&!_svMenuOpen93&&!_shellSettingsOpen&&!_driverSettingsOpen&&
        !AchievementsOwnsInput98&&!SourceHelpOwnsInput78&&!_surveyorNavigationHelp93&&
        !SurveyorDialogBlocksWorld97f11&&_surveyorDesktop90 is { KeywordPane98:false };

    private bool SurveyorAnalogAllowed98=>SurveyorAnalogVisible98&&UiThumbsticksAllowed93;

    private static Vector2 NativeStickAxis98(Vector4 box,Vector2 point)
    {
        // ang1gs IThumbStick input at 0x6ae084.
        float x=((point.X-box.X)-box.Z*.5f)/((box.Z-box.Z/3f)*.5f);
        float y=((point.Y-box.Y)-box.W*.5f)/((box.W-box.Z/3f)*.5f);
        float length=MathF.Sqrt((y*y)+(x*x));
        if(length>1f)
        {
            float inverse=1f/length;
            x*=inverse;
            y*=inverse;
        }
        return new(Math.Clamp(x,-1f,1f),Math.Clamp(y,-1f,1f));
    }

    private static Vector4 NativeStickBox98(int index,float width,float height,float density)
    {
        // Constructor 0x18a220 describes 144x144 move/look and a 64x144 zoom control.
        float x=index switch { 0=>48*density, 1=>width-192*density, _=>width-272*density };
        return new(x,height-284*density,(index==2?64:144)*density,144*density);
    }

    private bool ProcessSurveyorAnalog98()
    {
        var sticks=_svSticks98;
        if(!SurveyorAnalogAllowed98||_ui is null||_pointerRouter.Cancelled)
        {
            sticks.Reset();
            return false;
        }
        var viewport=(ShellUiW,ShellUiH);
        if(sticks.Viewport!=viewport)
        {
            sticks.Reset();
            sticks.Viewport=viewport;
        }
        float density=SurveyorOriginalDensity93(viewport.Item1);
        float scale=MathF.Max(.1f,_ui.Scale);
        bool consumed=sticks.Contacts.Any(id=>id.HasValue);
        foreach(var sample in _pointerRouter.TouchFrame136)
        {
            if(sample.Phase==PlatformPointerPhase.Cancel)
            {
                sticks.Reset();
                continue;
            }
            Accept(sample.PointerId,sample.Phase==PlatformPointerPhase.Down,
                sample.Phase==PlatformPointerPhase.Up,new(sample.X/scale,sample.Y/scale));
        }
        if(!_pointerRouter.IsTouch)
            Accept(int.MinValue,_pointerRouter.Pressed,!_pointerRouter.Down,UiPointer);
        if(consumed)
        {
            _shellClickConsumed=true;
            _uiPressedControl=_uiPressActivatedControl=null;
        }
        return consumed;

        void Accept(int pointerId,bool pressed,bool released,Vector2 point)
        {
            int slot=Array.IndexOf(sticks.Contacts,(int?)pointerId);
            if(slot<0&&pressed&&UiControlAt(point) is null)
            {
                for(int i=0;i<sticks.Contacts.Length;i++)
                {
                    if(sticks.Contacts[i].HasValue||!InsideSurveyorArrow97f11(point,
                        NativeStickBox98(i,viewport.Item1,viewport.Item2,density)))continue;
                    sticks.Contacts[i]=pointerId;
                    slot=i;
                    break;
                }
            }
            if(slot<0)return;
            consumed=true;
            if(released)sticks.Contacts[slot]=null;
            else sticks.Axes[slot]=NativeStickAxis98(NativeStickBox98(slot,viewport.Item1,viewport.Item2,density),point);
        }
    }

    private (Vector2 Move,Vector2 Look,float Zoom) SurveyorAnalogAxes98(float seconds)
    {
        if(!SurveyorAnalogAllowed98)return default;
        var sticks=_svSticks98;
        float damping=MathF.Pow(.25f,seconds);
        var movement=FilterNativeStick98(0,sticks.Axes[0]);
        var look=FilterNativeStick98(1,sticks.Axes[1]);
        var zoom=FilterNativeStick98(2,sticks.Axes[2]);
        for(int i=0;i<sticks.Contacts.Length;i++)
            if(!sticks.Contacts[i].HasValue)
                sticks.Axes[i]*=damping;
        return (new(movement.X,-movement.Y),look,-zoom.Y);
    }

    private static Vector2 FilterNativeStick98(int index,Vector2 axis)
    {
        // Native 0x6ad5e4 uses strict bounds, including at the exact threshold.
        float x=index==2?1f:.15f;
        float y=index==1?.6f:index==2?.3f:.15f;
        return new(-x<axis.X&&axis.X<x?0f:axis.X,-y<axis.Y&&axis.Y<y?0f:axis.Y);
    }

    private static (Vector2 Pan,float Yaw,float Inclination,float Zoom) NativeStickStep98(
        Vector2 move,Vector2 look,float zoom,float compassSpeed,float seconds,float yaw,float inclination)
    {
        // 0x470250 reads the same compass-speed/ slot written by 0x1bced8.
        float span=((compassSpeed+compassSpeed+10f)*.75f)*seconds;
        float incline=Math.Clamp(inclination+(seconds*look.Y)*.3f,0f,MathF.PI);
        return (new((move.X*MathF.Abs(move.X))*span,(move.Y*MathF.Abs(move.Y))*span),
            yaw+look.X*seconds,incline,(seconds*zoom)*10f);
    }

    private static Vector2 NativeStickPan98(Vector2 position,Vector2 movement,float yaw)
    {
        // The original roaming receiver rotates the local input before adding
        // it to the target. Native positive north is negative Z in the renderer.
        var (sin,cos)=MathF.SinCos(yaw);
        return new(position.X+(cos*movement.X-sin*movement.Y),
            position.Y+(sin*movement.X+cos*movement.Y));
    }

    private float? SurveyorAnalogHeight98(float x,float z)
        => (_surveyorEditor90?.TerrainForDesktop.Current.Terrain ?? _scene?.Assets.Terrain)
            ?.SampleNativeSurveyorHeight98(x,z);

    private void DrawSurveyorAnalog98()
    {
        if(!SurveyorAnalogVisible98||_ui is null||Art("hud_touch-interface.png") is not { } texture)return;
        float width=ShellUiW,height=ShellUiH,density=SurveyorOriginalDensity93(width);
        var sticks=_svSticks98;
        for(int index=0;index<3;index++)
        {
            var box=NativeStickBox98(index,width,height,density);
            Vector2 axis=sticks.Axes[index];
            bool zoom=index==2,held=sticks.Contacts[index].HasValue;
            _ui.ImageRegion(texture,box.X,box.Y,box.Z,box.W,
                index==1?128:0,zoom?128:0,zoom?57:128,128,Vector4.One);
            float knob=box.Z/3f;
            float radius=held?knob:knob*.75f;
            float x=box.X+box.Z*.5f+(zoom?0:(box.Z-knob)*axis.X*.5f);
            float y=box.Y+box.W*.5f+(box.W-knob)*axis.Y*.5f;
            float drawWidth=zoom?box.Z:radius*2;
            _ui.ImageRegion(texture,x-drawWidth/2,y-radius,drawWidth,radius*2,
                zoom?129:58,zoom?224:189,zoom?47:67,zoom?31:67,Vector4.One);
        }
    }
}
#endif
