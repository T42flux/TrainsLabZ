"""Claude, 2 December 2026 (user report of the same day): "a few popup menus and the lighter menu behind popups text
that seems wrongly placed. and some outer edge buttons, ect that are either cut off or the wrong size. and also fix
this issue with the dopler efx. when i move around its very wierd and jumps from high to low when zooming in and out
of things with sounds and trains too." Composes over r771. Handoff: CLAUDE-UI-DOPPLER98-HANDOFF.md.

1. Doppler. The original listener setter 0x18cb2c takes the listener position and, separately, the point whose
   movement gives the listener's Doppler velocity. The camera listener update 0x5512d8 passes the camera target's
   position for the second (TrainControls for Chase, VehicleInteriorCameraTarget for Cab, (0,0,0) for the target-less
   roaming cameras); only the static and tracking (Lineside) cameras pass their eye. The port differentiated the eye,
   so every zoom, orbit and free-camera move swung the pitch of every sound by up to the 27.77 m/s cap (about 8%).
   AudioEngine.ListenerAnchor98.cs and TrainzLabWindow.DopplerListener98.cs name the followed point per view;
   Surveyor and the Railyard viewer have no target. The 0x18c698 law and the sources' own Doppler are unchanged.
2. Driver top-bar drop-downs (TrainzLabWindow.DriverDropdowns98.cs). The Main menu, Help and Camera views plates
   painted before the QuickDrive/aux/Find Object windows but their row text after them, so the text floated over the
   QuickDrive window without its lighter plate; and every drop-down's rows were laid out before those windows, so a
   row over a window lost the click to it. The open drop-down now paints plate and rows in a final HUD layer and
   comes last in the hit order (the modal confirm and save-name dialogs still follow it). A drop-down left open when
   a minimized QuickDrive or Find Object window is restored comes back from the HUD backdrop, so its rows take the
   click over that window too. The Main menu drop-down takes the toolbar's scale like Help and Camera views (w/1600
   cancelled the HUD scale and ignored the height).
3. Telemetry below the toolbar (TrainzLabWindow.DriverHudBelowBar98.cs). The SPEED/LIMIT boxes sit at viewport
   fractions 3 px under the original 87-px bar; at HUD scale 1.25 the bar grew past them. They now start no higher
   than the bar's bottom plus that gap; at HUD scale 1 nothing moves.
"""

# ---- 1. Doppler: the listener's velocity follows the camera's target --------------------------------------------
add("AudioEngine.ListenerAnchor98.cs")
add("TrainzLabWindow.DopplerListener98.cs")

edit("AudioEngine.cs", '''        var listener=_listenerMotion93.Advance(_listenerPosition,listenerSeconds97f9);
''', '''        // Claude, 2 Dec 2026: the listener's Doppler velocity follows the point its camera names (original 0x18cb2c).
        var listener=_listenerMotion93.Advance(ListenerMotionPoint98(),ListenerMotionSeconds98(listenerSeconds97f9,seconds));
''')

edit("TrainzLabWindow.FrameAudio98.cs", '''        _audio.SetListener(_camera.Position, _camera.Forward, Vector3.UnitY);
        // build97-fix9: velocities over the simulated step; a free camera moves in real time.
''', '''        _audio.SetListener(_camera.Position, _camera.Forward, Vector3.UnitY);
        // Claude, 2 Dec 2026: the listener's Doppler velocity follows the camera's target (original 0x5512d8), not
        // the eye, so zooming, orbiting and the free camera no longer swing the pitch.
        var anchor98 = DopplerListenerAnchor98();
        _audio.SetListenerMotionAnchor98(anchor98.Kind, anchor98.Point, anchor98.Identity);
        // build97-fix9: velocities over the simulated step; a free camera moves in real time.
''')

edit("SurveyorEnvironmentHost28.cs", '''    {if(_audio is{Enabled:true}){_audio.SetListener(_camera.Position,_camera.Forward,_camera.Up);_audio.Tick(seconds);}}
''', '''    {if(_audio is{Enabled:true}){_audio.SetListener(_camera.Position,_camera.Forward,_camera.Up);
        // Claude, 2 Dec 2026: the Surveyor camera has no target, so its listener has no Doppler speed (original
        // 0x5512d8), and the scenery voices are timed over the Surveyor frame, not a Driver step left from F2.
        _audio.SetListenerMotionAnchor98(AudioEngine.ListenerMotionAnchor98.Fixed);
        _audio.MotionSeconds97f9=_audio.ListenerMotionSeconds97f9=float.NaN;
        _audio.Tick(seconds);}}
''')

edit("RailyardPreview.cs", '''            audio.SetListener(Camera.Position,Camera.Forward,Vector3.UnitY);
            audio.Tick(seconds);
''', '''            audio.SetListener(Camera.Position,Camera.Forward,Vector3.UnitY);
            // Claude, 2 Dec 2026: the Railyard orbit camera's target is the parked vehicle, so rotating or zooming
            // gives its listener no Doppler speed (original 0x5512d8).
            audio.SetListenerMotionAnchor98(AudioEngine.ListenerMotionAnchor98.Fixed);
            audio.Tick(seconds);
''')

# ---- 2. Driver top-bar drop-downs: plate and rows above the windows, toolbar scale ---------------------------------
add("TrainzLabWindow.DriverDropdowns98.cs")

# The roster, Tools/QuickDrive menus and HUD windows move from after the layer loop to the start of its new layer 2
# (same order, still after every layer 0/1 painter); the open Main menu, Help or Camera views drop-down follows them.
edit("TrainzLabWindow.DriverUi.cs", '''        sample?.Part("HUD toolbar controls");
        DrawDriverRoster(w,h);
        // Preserve the toolbar's established final opaque plate/text pass.
        DrawToolbarMenuSurface(w,h);
        // The rule-menu entry owns the foreground over every ordinary HUD painter.
        // Keep its single bordered entry; telemetry retains its own plate.
        DrawQuickDriveMenu(w);
        // MSG-01 is a user-invoked overlay; draw it above the HUD but below the
        // modal confirm dialog. Its plate is the original hud_ai_messagebar art.
        DrawPlayerMessageWindow(w,h);
        DrawSourceVehicleDetails78(w,h);
        DrawSourceAchievements78(w,h);
        DrawMinimizedWindows98();
        DrawWaybillWindow98(w,h);
        DrawSourceSessionBrowser83(w,h);
        sample?.Part("HUD roster and browser");
''', '''        // Claude, 2 Dec 2026: the roster, the Tools and QuickDrive menus and the HUD windows now paint at the start of
        // layer 2 above, in the same order, followed by the open toolbar drop-down.
''')

edit("TrainzLabWindow.DriverUi.cs", '''        for(int layer92=0;layer92<2;layer92++)
        {
        if(layer92==1)
        {
        if(_driverMenuOpen)
        {
            float ms=w/1600f;NativeDriverMenu98(14*ms,46*ms,202*ms,246*ms);
            _ui!.Rect(15*ms,136*ms,200*ms,ms,new(.08f,.16f,.19f,1));
            _ui.Rect(15*ms,231*ms,200*ms,ms,new(.08f,.16f,.19f,1));
        }
        if(_driverHelpOpen)NativeDriverMenu98(w-253.5f*toolbarScale,48*toolbarScale,241.5f*toolbarScale,(DriverHelpLabels97.Length*CameraMenuRow97+13.2f)*toolbarScale); // build97
        if(_driverCameraOpen)NativeDriverMenu98(w-250*toolbarScale,48*toolbarScale,238*toolbarScale,(5*CameraMenuRow97+13.2f)*toolbarScale); // build97: original position/size
''', '''        // Claude, 2 Dec 2026: layer 2 is the open Main menu, Help or Camera views drop-down. The original's popup
        // menus sit above every window, so the plate and its rows now paint together after the QuickDrive, aux and
        // Find Object dialogs (layer 1) and the HUD windows; the plate used to paint under those dialogs and only the
        // row text above them (DriverHudLayer98). Everything else keeps its order.
        for(int layer92=0;layer92<3;layer92++)
        {
        if(layer92==2)
        {
        sample?.Part("HUD toolbar controls");
        DrawDriverRoster(w,h);
        // Preserve the toolbar's established final opaque plate/text pass.
        DrawToolbarMenuSurface(w,h);
        // The rule-menu entry owns the foreground over every ordinary HUD painter.
        // Keep its single bordered entry; telemetry retains its own plate.
        DrawQuickDriveMenu(w);
        // MSG-01 is a user-invoked overlay; draw it above the HUD but below the
        // modal confirm dialog. Its plate is the original hud_ai_messagebar art.
        DrawPlayerMessageWindow(w,h);
        DrawSourceVehicleDetails78(w,h);
        DrawSourceAchievements78(w,h);
        DrawMinimizedWindows98();
        DrawWaybillWindow98(w,h);
        DrawSourceSessionBrowser83(w,h);
        sample?.Part("HUD roster and browser");
        if(_driverMenuOpen)
        {
            // Claude, 2 Dec 2026: the toolbar's scale, as LayoutDriverMenus places the rows.
            float ms=DriverToolbarScale;NativeDriverMenu98(14*ms,46*ms,202*ms,246*ms);
            _ui!.Rect(15*ms,136*ms,200*ms,ms,new(.08f,.16f,.19f,1));
            _ui.Rect(15*ms,231*ms,200*ms,ms,new(.08f,.16f,.19f,1));
        }
        if(_driverHelpOpen)NativeDriverMenu98(w-253.5f*toolbarScale,48*toolbarScale,241.5f*toolbarScale,(DriverHelpLabels97.Length*CameraMenuRow97+13.2f)*toolbarScale); // build97
        if(_driverCameraOpen)NativeDriverMenu98(w-250*toolbarScale,48*toolbarScale,238*toolbarScale,(5*CameraMenuRow97+13.2f)*toolbarScale); // build97: original position/size
        }
        if(layer92==1)
        {
''')

edit("TrainzLabWindow.DriverUi.cs", '''            if(DriverOverlayControl92(c)!=(layer92==1))continue;
''', '''            if(DriverHudLayer98(c)!=layer92)continue; // Claude, 2 Dec 2026: layer 2 = the open drop-down's rows
''')

edit("TrainzLabWindow.DriverUi.cs", '''            float ms=w/1600f;
            DriverButton("overlay-main-block92","",14*ms,46*ms,202*ms,246*ms,()=>{});
''', '''            // Claude, 2 Dec 2026: the Main menu drop-down hangs from the toolbar, so it takes the toolbar's scale as the
            // Help and Camera views drop-downs do. w/1600 cancelled the HUD scale and ignored the window height, so at
            // HUD scale 1.25 (or in a wide or short window) it overlapped the bar and no longer matched its button.
            float ms=DriverToolbarScale;
            DriverButton("overlay-main-block92","",14*ms,46*ms,202*ms,246*ms,()=>{});
''')

# The open drop-down comes last in the hit order (before the modal confirm and save-name dialogs) in both layouts.
edit("TrainzLabWindow.DriverUi.cs", '''            LayoutSourceSessionBrowser83(w,h);
            if(DriverConfirmOpen)LayoutDriverConfirm(w,h);
''', '''            LayoutSourceSessionBrowser83(w,h);
            RaiseDriverToolbarDropdowns98(); // Claude, 2 Dec 2026: the open drop-down takes clicks over the windows
            if(DriverConfirmOpen)LayoutDriverConfirm(w,h);
''')
edit("TrainzLabWindow.DriverUi.cs", '''        LayoutSourceSessionBrowser83(w,h);
        if(DriverConfirmOpen)LayoutDriverConfirm(w,h);
''', '''        LayoutSourceSessionBrowser83(w,h);
        RaiseDriverToolbarDropdowns98(); // Claude, 2 Dec 2026: the open drop-down takes clicks over the windows
        if(DriverConfirmOpen)LayoutDriverConfirm(w,h);
''')

# ---- 3. Telemetry boxes stay below the toolbar at HUD scales above 1 ------------------------------------------------
add("TrainzLabWindow.DriverHudBelowBar98.cs")

edit("TrainzLabWindow.DriverTelemetry.cs", '''            h*(DriverHudBox1TopNative/DriverReferenceH)-DriverHudBox1TopNative*scale,scale);
''', '''            // Claude, 2 Dec 2026: never above the toolbar's bottom (TrainzLabWindow.DriverHudBelowBar98.cs).
            MathF.Max(h*(DriverHudBox1TopNative/DriverReferenceH),s_driverHudTopFloor98)-DriverHudBox1TopNative*scale,scale);
''')

edit("TrainzLabWindow.DriverUi.cs", '''        float s=DriverDp;
        float toolbarScale=DriverToolbarScale;
        if(!TryDrawRootMapTransitionLayer93(w,h))DrawDriverMap(w,h);
''', '''        float s=DriverDp;
        float toolbarScale=DriverToolbarScale;
        UpdateDriverHudTopFloor98(w,h); // Claude, 2 Dec 2026: the telemetry boxes stay below the toolbar
        if(!TryDrawRootMapTransitionLayer93(w,h))DrawDriverMap(w,h);
''')
