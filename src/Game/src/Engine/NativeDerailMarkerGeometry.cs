using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Literal original529ea0 derailed quad. Original source constants:
/// horizontal half-width0.8, lowerZ5.2, upperZ6.8, phase=headerFloat+1.5*clock.
/// Alpha0.6 and white tint are the original colour receiver, not texture edits.</summary>
public static class NativeDerailMarkerGeometry
{
    public static Vector3[] Quad(float clock,uint sourceHeaderWord)
    {
        float phase=clock*1.5f;phase+=BitConverter.UInt32BitsToSingle(sourceHeaderWord);
        float x=NativeBodyTrig.Sin(phase)*.8f,y=NativeBodyTrig.Cos(phase)*.8f;
        return [new(-x,-y,5.2f),new(-x,-y,6.8f),new(x,y,6.8f),new(x,y,5.2f)];
    }
}
