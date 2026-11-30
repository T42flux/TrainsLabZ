namespace TrainzLab.Engine;

internal readonly record struct NativeGameplayMenuGridRect83(float Left,float Top,float Right,float Bottom);

/// <summary>Original376494 settled MenuGameplay rectangle arithmetic.
/// A page has nine items in three rows/columns; off-page items retain their
/// horizontal page offset. Header extent is a declared input, read by the
/// original39f8ec producer, and the original calculation clamps it to64.
/// This component supplies source geometry; it does not reproduce GPU transfer.</summary>
internal static class NativeGameplayMenuGrid83
{
    internal static NativeGameplayMenuGridRect83 Rectangle(int index,int page,int nativeHeight,float headerExtent)
    {
        if(index<0||page<0||nativeHeight<=0)throw new ArgumentOutOfRangeException();
        int group=index/9,within=index-group*9,row=within/3,column=within-row*3;
        float sourceTop=(MathF.Max(headerExtent,64f)/nativeHeight*1.2f)*768f;
        float y=row*180f+sourceTop;
        return new(group-page+(150f+column*245f)/1024f,y/768f,
            group-page+(375f+column*245f)/1024f,(y+160f)/768f);
    }
}
