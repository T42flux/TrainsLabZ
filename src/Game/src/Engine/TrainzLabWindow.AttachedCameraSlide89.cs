using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private TrainSim? _attachedCameraWorld89;
    private uint _attachedCameraManager89;
    private TrainVehicle[] _attachedCameraMembers89=[];
    private float[] _attachedCameraCentres89=[];
    private NativeAttachedCameraSlide89.State _attachedCameraState89;
    private int _attachedCameraFrame89=-1;
    private bool _preservePickedChaseOrbit89;
    private string? _pickedCameraVehicleKey89;
    private float _driverCameraSeconds89;

    private void AdvanceDriverCamera89(float seconds)
    {
        TickSourceManagerCameras89(seconds);
        AdvanceDriverCameraPresentation98(seconds);
    }

    private void AdvanceDriverCameraPresentation98(float seconds)
    {
        _driverCameraSeconds89=seconds;
        try{UpdateDriverCamera();}
        finally{_driverCameraSeconds89=0;}
    }

    private Vector3 AttachedCameraPoint89(TrainVehicle selected,IReadOnlyList<TrainVehicle> members,float seconds)
        =>SourceManagerCameraPoint89(selected,members);

    private void SelectPickedCarCamera89(Action selection,string? vehicleKey89=null)
    {
        bool preserve=_driverCameraMode=="Chase view";
        Vector3 offset=_driverCameraOffset,travel=_driverChaseTravel;
        bool previous=_preservePickedChaseOrbit89;
        string? previousKey=_pickedCameraVehicleKey89;
        _preservePickedChaseOrbit89=preserve;
        _pickedCameraVehicleKey89=vehicleKey89;
        try
        {
            selection();
            if(vehicleKey89 is null||_activeSelectedVehicleKey==vehicleKey89)ClearSourceMapObjectCamera89();
            if(preserve){_driverCameraOffset=offset;_driverChaseTravel=travel;}
            SelectDriverCamera("Chase view");
        }
        finally{_preservePickedChaseOrbit89=previous;_pickedCameraVehicleKey89=previousKey;}
    }
}
