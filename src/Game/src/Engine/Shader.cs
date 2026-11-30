using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed class Shader : IDisposable
{
    private readonly int _handle;
    private readonly Dictionary<string, int> _uniforms = new();

    public Shader(string vertexSource, string fragmentSource)
    {
        int vs = Compile(ShaderType.VertexShader, vertexSource);
        int fs = Compile(ShaderType.FragmentShader, fragmentSource);
        _handle = GL.CreateProgram();
        GL.AttachShader(_handle, vs);
        GL.AttachShader(_handle, fs);
        GL.LinkProgram(_handle);
        GL.GetProgram(_handle, GetProgramParameterName.LinkStatus, out int ok);
        string log = GL.GetProgramInfoLog(_handle);
        GL.DeleteShader(vs);
        GL.DeleteShader(fs);
        if (ok == 0)
            throw new InvalidOperationException("shader link failed: " + log);
        if (!string.IsNullOrWhiteSpace(log))
            Console.WriteLine("shader link log: " + log);
    }

    private static int Compile(ShaderType type, string source)
    {
        int id = GL.CreateShader(type);
        GL.ShaderSource(id, source);
        GL.CompileShader(id);
        GL.GetShader(id, ShaderParameter.CompileStatus, out int ok);
        if (ok == 0)
        {
            string log = GL.GetShaderInfoLog(id);
            GL.DeleteShader(id);
            throw new InvalidOperationException($"{type} compile failed: {log}");
        }
        return id;
    }

    public void Use() => GL.UseProgram(_handle);

    private int Loc(string name)
    {
        if (!_uniforms.TryGetValue(name, out int loc))
        {
            loc = GL.GetUniformLocation(_handle, name);
            _uniforms[name] = loc;
        }
        return loc;
    }

    public void SetMatrix(string name, Matrix4 value)
        => GL.UniformMatrix4(Loc(name), false, ref value);

    public void SetVector3(string name, Vector3 value)
        => GL.Uniform3(Loc(name), value);

    public void SetVector4(string name, Vector4 value)
        => GL.Uniform4(Loc(name), value);

    public void SetFloat(string name, float value)
        => GL.Uniform1(Loc(name), value);

    public void SetInt(string name, int value)
        => GL.Uniform1(Loc(name), value);

    public void Dispose() => GL.DeleteProgram(_handle);
}
