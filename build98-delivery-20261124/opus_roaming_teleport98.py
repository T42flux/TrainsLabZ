"""Keep an explicit world camera pose in the active continuous map controller."""

edit("ContinuousMapController93.cs", """    public void ReadNativeRequest(){if(Active){_requested=Math.Clamp(_native.DesiredDollyDistance,NativeRoamingCamera.MinimumDollyDistance,
        _native.AllowLargeDollyRange?NativeRoamingCamera.LargeMaximumDollyDistance:NativeRoamingCamera.NormalMaximumDollyDistance);OwnsGesture=true;}}
""", """    public void ReadNativeRequest() => ReadNativeRequest(userGesture: true);
    
    public void AdoptWorldPose()
    {
        ReadNativeRequest(userGesture: false);
        PreferredAngle(_native.Pitch);
    }

    private void ReadNativeRequest(bool userGesture)
    {
        if (!Active) return;
        _requested = Math.Clamp(_native.DesiredDollyDistance, NativeRoamingCamera.MinimumDollyDistance,
            _native.AllowLargeDollyRange ? NativeRoamingCamera.LargeMaximumDollyDistance : NativeRoamingCamera.NormalMaximumDollyDistance);
        if (userGesture) OwnsGesture = true;
    }
""")

edit("TrainzLabWindow.CameraOwner.cs", """        AdoptFreeCameraPose();
        if(FreeCameraActive)AdoptNativeRoamingPose(target);
""", """        AdoptFreeCameraPose();
        if (FreeCameraActive)
        {
            AdoptNativeRoamingPose(target);
            _continuousMap93?.AdoptWorldPose();
        }
""")
