namespace TrainzLab.Engine;

/// <summary>Original6117e8 target descriptor side bytes. Both bytes are used
/// directly by614ae8/61341c's line transition admission; the requested end is
/// not a request to alter the point or reverse the target vehicle.</summary>
public sealed record NativeDriverVehicleTargetDescriptor83(byte FrontAllowed,byte RearAllowed)
{
    public static NativeDriverVehicleTargetDescriptor83 Create(bool facing,byte lineDirection,
        bool? requestedEnd,bool frontOccupied,bool rearOccupied)
    {
        if(lineDirection>1)throw new InvalidDataException("Vehicle target source line direction is not binary.");
        //58f588's no-bool wrapper selects the one free physical end. Two
        //occupied endpoints are the source's named impossible coupling case.
        if(requestedEnd is null)
        {
            if(frontOccupied&&rearOccupied)throw new InvalidOperationException("The source vehicle has no free coupling endpoint.");
            if(!frontOccupied&&!rearOccupied)return new(1,1);
            requestedEnd=frontOccupied;
        }
        bool side=requestedEnd.Value^!facing^(lineDirection==0);
        return new((byte)(side?1:0),(byte)(side?0:1));
    }
    public bool Allows(bool advancing)=>advancing?FrontAllowed!=0:RearAllowed!=0;
}
