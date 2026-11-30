namespace TrainzLab.Engine;

public static class DriverConfirmLayout92
{
    public static float Scale(float width,float height,float metricHeight)
        =>MathF.Max(.05f,MathF.Min(metricHeight/720f,MathF.Min((width-32)/900f,(height-32)/600f)));
}
