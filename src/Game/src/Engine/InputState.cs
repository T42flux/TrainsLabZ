using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed class InputState
{
    public bool Forward { get; private set; }
    public bool Backward { get; private set; }
    public bool Left { get; private set; }
    public bool Right { get; private set; }
    public bool Up { get; private set; }
    public bool Down { get; private set; }
    public bool Boost { get; private set; }

    public void Update(KeyboardState keys)
    {
        Forward = keys.IsKeyDown(Keys.W);
        Backward = keys.IsKeyDown(Keys.S);
        Left = keys.IsKeyDown(Keys.A);
        Right = keys.IsKeyDown(Keys.D);
        Up = keys.IsKeyDown(Keys.E);
        Down = keys.IsKeyDown(Keys.Q);
        Boost = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
    }
}
