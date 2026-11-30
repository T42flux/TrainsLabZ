using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeSurfaceGpuResult(float Distance,float Angle,
    float Incidence,bool Highbeam,uint Existing,uint Expected,uint Actual,bool Passed);

public sealed partial class Renderer
{
    private readonly record struct SurfaceGolden(float Distance,float Angle,float Incidence,
        bool Highbeam,uint Existing,uint Expected);

    // Captured by untouched original ARM9f5c0c; these are not computed by the shader.
    private static readonly SurfaceGolden[] SurfaceGoldens =
    {
// Original ARM9f5c0c surface-light-r4.json SHA256 697146da0ef59d26ed84caff92b14ca954ee22e2d564d3d779d0b98b98a47be1
        new(1.0f,0.0f,1.0f,false,0x11000000u,0x11dfdfdfu),
        new(20.0f,0.0f,1.0f,false,0x11000000u,0x116f6f6fu),
        new(40.0f,0.0f,1.0f,false,0x11000000u,0x11373737u),
        new(80.0f,0.0f,1.0f,false,0x11000000u,0x111b1b1bu),
        new(100.0f,0.0f,1.0f,false,0x11000000u,0x11000000u),
        new(200.0f,0.0f,1.0f,false,0x11000000u,0x11000000u),
        new(399.0f,0.0f,1.0f,false,0x11000000u,0x11000000u),
        new(400.0f,0.0f,1.0f,false,0x11000000u,0x11000000u),
        new(500.0f,0.0f,1.0f,false,0x11000000u,0x11000000u),
        new(50.0f,10.0f,1.0f,false,0x11000000u,0x11232323u),
        new(50.0f,22.0f,1.0f,false,0x11000000u,0x110e0e0eu),
        new(50.0f,23.0f,1.0f,false,0x11000000u,0x11000000u),
        new(50.0f,40.0f,1.0f,false,0x11000000u,0x11000000u),
        new(50.0f,46.0f,1.0f,false,0x11000000u,0x11000000u),
        new(50.0f,90.0f,1.0f,false,0x11000000u,0x11000000u),
        new(50.0f,180.0f,1.0f,false,0x11000000u,0x11000000u),
        new(30.0f,0.0f,-1.0f,false,0x11000000u,0x11000000u),
        new(30.0f,0.0f,0.0f,false,0x11000000u,0x11000000u),
        new(30.0f,0.0f,0.2f,false,0x11000000u,0x11282828u),
        new(30.0f,0.0f,0.8f,false,0x11000000u,0x11414141u),
        new(20.0f,0.0f,1.0f,false,0x11000000u,0x116f6f6fu),
        new(50.0f,0.0f,1.0f,false,0x11000000u,0x112c2c2cu),
        new(90.0f,0.0f,1.0f,false,0x11000000u,0x11181818u),
        new(20.0f,0.0f,1.0f,false,0x11010101u,0x11707070u),
        new(50.0f,0.0f,1.0f,false,0x11010101u,0x112d2d2du),
        new(90.0f,0.0f,1.0f,false,0x11010101u,0x11191919u),
        new(20.0f,0.0f,1.0f,false,0x117f80ffu,0x11eeefffu),
        new(50.0f,0.0f,1.0f,false,0x117f80ffu,0x11abacffu),
        new(90.0f,0.0f,1.0f,false,0x117f80ffu,0x119798ffu),
        new(20.0f,0.0f,1.0f,false,0x11fffffeu,0x11ffffffu),
        new(50.0f,0.0f,1.0f,false,0x11fffffeu,0x11ffffffu),
        new(90.0f,0.0f,1.0f,false,0x11fffffeu,0x11ffffffu),
        new(1.0f,0.0f,1.0f,true,0x11000000u,0x11dfdfdfu),
        new(20.0f,0.0f,1.0f,true,0x11000000u,0x11dfdfdfu),
        new(40.0f,0.0f,1.0f,true,0x11000000u,0x11dfdfdfu),
        new(80.0f,0.0f,1.0f,true,0x11000000u,0x116f6f6fu),
        new(100.0f,0.0f,1.0f,true,0x11000000u,0x11595959u),
        new(200.0f,0.0f,1.0f,true,0x11000000u,0x112c2c2cu),
        new(399.0f,0.0f,1.0f,true,0x11000000u,0x11161616u),
        new(400.0f,0.0f,1.0f,true,0x11000000u,0x11000000u),
        new(500.0f,0.0f,1.0f,true,0x11000000u,0x11000000u),
        new(50.0f,10.0f,1.0f,true,0x11000000u,0x118d8d8du),
        new(50.0f,22.0f,1.0f,true,0x11000000u,0x11393939u),
        new(50.0f,23.0f,1.0f,true,0x11000000u,0x11333333u),
        new(50.0f,40.0f,1.0f,true,0x11000000u,0x11030303u),
        new(50.0f,46.0f,1.0f,true,0x11000000u,0x11000000u),
        new(50.0f,90.0f,1.0f,true,0x11000000u,0x11000000u),
        new(50.0f,180.0f,1.0f,true,0x11000000u,0x11000000u),
        new(30.0f,0.0f,-1.0f,true,0x11000000u,0x11000000u),
        new(30.0f,0.0f,0.0f,true,0x11000000u,0x11000000u),
        new(30.0f,0.0f,0.2f,true,0x11000000u,0x11797979u),
        new(30.0f,0.0f,0.8f,true,0x11000000u,0x11c5c5c5u),
        new(20.0f,0.0f,1.0f,true,0x11000000u,0x11dfdfdfu),
        new(50.0f,0.0f,1.0f,true,0x11000000u,0x11b2b2b2u),
        new(90.0f,0.0f,1.0f,true,0x11000000u,0x11636363u),
        new(20.0f,0.0f,1.0f,true,0x11010101u,0x11e0e0e0u),
        new(50.0f,0.0f,1.0f,true,0x11010101u,0x11b3b3b3u),
        new(90.0f,0.0f,1.0f,true,0x11010101u,0x11646464u),
        new(20.0f,0.0f,1.0f,true,0x117f80ffu,0x11ffffffu),
        new(50.0f,0.0f,1.0f,true,0x117f80ffu,0x11ffffffu),
        new(90.0f,0.0f,1.0f,true,0x117f80ffu,0x11e2e3ffu),
        new(20.0f,0.0f,1.0f,true,0x11fffffeu,0x11ffffffu),
        new(50.0f,0.0f,1.0f,true,0x11fffffeu,0x11ffffffu),
        new(90.0f,0.0f,1.0f,true,0x11fffffeu,0x11ffffffu),
    };

    /// <summary>Read back the actual production vertex shader's contribution.
    /// Transform feedback avoids material, camera, fog and framebuffer adapters.
    /// Existing packed color is added with the native saturating byte operation.</summary>
    public static IReadOnlyList<NativeSurfaceGpuResult> VerifyNativeSurfaceShader()
    {
        int oldProgram=GL.GetInteger(GetPName.CurrentProgram);
        int oldVao=GL.GetInteger(GetPName.VertexArrayBinding);
        int oldArray=GL.GetInteger(GetPName.ArrayBufferBinding);
        int oldFeedback=GL.GetInteger((GetPName)0x8c8f);
        GL.GetInteger((GetIndexedPName)0x8c8f,0,out int oldFeedbackIndex);
        bool discarded=GL.IsEnabled(EnableCap.RasterizerDiscard);
        int program=0,vertex=0,fragment=0,vao=0,input=0,output=0;
        try
        {
            vertex=Compile(ShaderType.VertexShader,VertexSource);
            fragment=Compile(ShaderType.FragmentShader,
                "#version 430 core\nout vec4 FragColor;void main(){FragColor=vec4(1);}");
            program=GL.CreateProgram();GL.AttachShader(program,vertex);GL.AttachShader(program,fragment);
            GL.TransformFeedbackVaryings(program,1,new[]{"vHeadlight"},TransformFeedbackMode.InterleavedAttribs);
            GL.LinkProgram(program);GL.GetProgram(program,GetProgramParameterName.LinkStatus,out int linked);
            if(linked==0)throw new InvalidDataException("Production surface-light link: "+GL.GetProgramInfoLog(program));
            GL.UseProgram(program);
            var identity=Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(program,"uModel"),false,ref identity);
            GL.UniformMatrix4(GL.GetUniformLocation(program,"uViewProj"),false,ref identity);
            Set1("uInstanced",0);Set1("uHeadlightCount",1);
            GL.Uniform1(GL.GetUniformLocation(program,"uGroundTile"),1f);
            GL.Uniform3(GL.GetUniformLocation(program,"uHeadlightPosition[0]"),0f,0f,0f);
            GL.Uniform3(GL.GetUniformLocation(program,"uHeadlightDirection[0]"),0f,0f,1f);
            vao=GL.GenVertexArray();GL.BindVertexArray(vao);
            input=GL.GenBuffer();GL.BindBuffer(BufferTarget.ArrayBuffer,input);
            GL.EnableVertexAttribArray(0);GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,24,0);
            GL.EnableVertexAttribArray(1);GL.VertexAttribPointer(1,3,VertexAttribPointerType.Float,false,24,12);
            output=GL.GenBuffer();GL.BindBuffer(BufferTarget.TransformFeedbackBuffer,output);
            GL.BufferData(BufferTarget.TransformFeedbackBuffer,12,IntPtr.Zero,BufferUsageHint.StreamRead);
            GL.BindBufferBase(BufferRangeTarget.TransformFeedbackBuffer,0,output);
            GL.Enable(EnableCap.RasterizerDiscard);
            var results=new List<NativeSurfaceGpuResult>();
            foreach(var g in SurfaceGoldens)
            {
                // The original fixture supplies this normal magnitude verbatim;
                // it intentionally covers positive, zero and negative incidence.
                double theta=g.Angle*Math.PI/180;
                float[] point={(float)(Math.Sin(theta)*g.Distance),0,
                    (float)(Math.Cos(theta)*g.Distance),
                    (float)(-Math.Sin(theta)*g.Incidence),0,(float)(-Math.Cos(theta)*g.Incidence)};
                GL.BindBuffer(BufferTarget.ArrayBuffer,input);
                GL.BufferData(BufferTarget.ArrayBuffer,point.Length*sizeof(float),point,BufferUsageHint.StreamDraw);
                float power=g.Highbeam?1f:.25f;
                GL.Uniform1(GL.GetUniformLocation(program,"uHeadlightPower[0]"),power);
                GL.Uniform1(GL.GetUniformLocation(program,"uHeadlightRangeScale[0]"),power);
                GL.Uniform1(GL.GetUniformLocation(program,"uHeadlightConeScale[0]"),g.Highbeam?1f:.5f);
                GL.BeginTransformFeedback(TransformFeedbackPrimitiveType.Points);
                GL.DrawArrays(PrimitiveType.Points,0,1);GL.EndTransformFeedback();
                float[] rgb=new float[3];GL.BindBuffer(BufferTarget.TransformFeedbackBuffer,output);
                GL.GetBufferSubData(BufferTarget.TransformFeedbackBuffer,IntPtr.Zero,12,rgb);
                uint actual=g.Existing&0xff000000u;
                for(int channel=0;channel<3;channel++)
                {
                    uint contribution=(uint)Math.Clamp((int)MathF.Round(rgb[channel]*255f),0,255);
                    uint old=(g.Existing>>(8*channel))&255u;
                    actual|=Math.Min(255u,old+contribution)<<(8*channel);
                }
                results.Add(new(g.Distance,g.Angle,g.Incidence,g.Highbeam,g.Existing,g.Expected,
                    actual,actual==g.Expected));
            }
            return results;

            void Set1(string name,int value)=>GL.Uniform1(GL.GetUniformLocation(program,name),value);
        }
        finally
        {
            if(discarded)GL.Enable(EnableCap.RasterizerDiscard);else GL.Disable(EnableCap.RasterizerDiscard);
            GL.BindBufferBase(BufferRangeTarget.TransformFeedbackBuffer,0,oldFeedbackIndex);
            GL.BindBuffer(BufferTarget.TransformFeedbackBuffer,oldFeedback);
            GL.BindVertexArray(oldVao);GL.BindBuffer(BufferTarget.ArrayBuffer,oldArray);GL.UseProgram(oldProgram);
            if(output!=0)GL.DeleteBuffer(output);if(input!=0)GL.DeleteBuffer(input);
            if(vao!=0)GL.DeleteVertexArray(vao);if(program!=0)GL.DeleteProgram(program);
            if(vertex!=0)GL.DeleteShader(vertex);if(fragment!=0)GL.DeleteShader(fragment);
        }

        static int Compile(ShaderType type,string source)
        {
            int shader=GL.CreateShader(type);GL.ShaderSource(shader,source);GL.CompileShader(shader);
            GL.GetShader(shader,ShaderParameter.CompileStatus,out int ok);
            if(ok!=0)return shader;
            string error=GL.GetShaderInfoLog(shader);GL.DeleteShader(shader);
            throw new InvalidDataException("Production surface-light shader: "+error);
        }
    }
}
