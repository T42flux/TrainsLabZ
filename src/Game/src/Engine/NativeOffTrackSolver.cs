using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original 0x1f28f0 rigid integration and its 14-point terrain
/// contacts. World sampling, original random owner and quaternion library
/// remain explicit services; no rail fitting or substitute physical law.</summary>
public static class NativeOffTrackSolver
{
    public interface IServices
    {
        float Height(uint sector,Vector3 local);
        Vector3 Normal(uint sector,Vector3 local);
        float RandomRange(float minimum,float maximum);
        float Asin(float value);
        Quaternion AxisAngle(Vector3 axis,float quarterTurns);
        Quaternion Slerp(Quaternion previous,Quaternion current,float amount);
    }

    public static void Step(NativeOffTrackState s,float dt,IServices services)
    {
        if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
        if(s.B(0xd9)!=0)return;
        if(s.B(0xda)!=0){s.B(0xda,0);RefreshInertia(s);}
        if(s.B(0xb8)!=0)s.V(0x1c,Add(s.V(0x1c),new(0*s.F(0x64),0*s.F(0x64),-9.8f*s.F(0x64))));
        s.V(0x1c,Add(s.V(0x1c),Scale(s.V(4),s.F(0x64)*-.05f)));
        s.V(0x28,Add(s.V(0x28),Scale(s.V(0x58),s.F(0x64)*-.95f)));
        if(s.B(0xf0)!=0)Friction(s);
        if(s.B(0xd8)==0)
        {
            s.B(0xd8,1);RefreshInertia(s);
            Vector3 a=Add(NativeActorFrameRotation.Rotate(s.Q,Add(s.V(0xac),new(-2,-8.5f,0))),s.V(0xcc));
            Vector3 b=Add(NativeActorFrameRotation.Rotate(s.Q,s.V(0x6c)),s.V(0xcc));
            Impulse(s,Sub(a,b),new(0,0,-.5f*s.F(0x64)));
        }
        Vector3 oldPosition=s.V(0xcc);
        float[] rotation=FromQuaternion(s.Q);
        float[] originalRotation=(float[])rotation.Clone();
        Vector3 velocity=s.V(4);float square=Square(velocity);
        if(square>10000)
        {
            float reciprocal=square==0?0:1f/MathF.Sqrt(square);
            velocity=new(velocity.X*reciprocal*100f,reciprocal*velocity.Y*100f,reciprocal*velocity.Z*100f);
            s.V(4,velocity);
        }
        Vector3 momentum=s.V(0x10);square=Square(momentum);float maximum=s.F(0x64)*25.12f;
        if(maximum*maximum<square)
        {
            float reciprocal=square==0?0:1f/MathF.Sqrt(square),limit=s.F(0x64)*25.12f;
            momentum=new(limit*(momentum.X*reciprocal),limit*(reciprocal*momentum.Y),limit*(reciprocal*momentum.Z));
            s.V(0x10,momentum);
        }
        if(Square(velocity)<1)
        {s.V(4,Vector3.Zero);s.V(0x10,Vector3.Zero);s.B(0xb8,0);}
        velocity=s.V(4);momentum=s.V(0x10);
        Vector3 angularVelocity=s.V(0x58),force=s.V(0x1c),torque=s.V(0x28);
        float[] inverse=s.Matrix(0x34);
        Vector3 predicted=Linear(s,oldPosition,dt);
        Angular(s,rotation,dt,services);
        Quaternion predictedQ=NativeBodyOrientation.FromMatrix(rotation);
        s.V(0x1c,Vector3.Zero);s.V(0x28,Vector3.Zero);
        if(Square(s.V(4))>=1e-5f||Square(s.V(0x10))>=1e-5f)s.F(0xe0,MathF.Max(0,s.F(0xe0)-dt));
        else {s.F(0xe0,dt+s.F(0xe0));if(s.F(0xe0)>2)s.B(0xd9,1);}
        s.SetQ(predictedQ);s.V(0xcc,predicted);
        s.B(0xf0,(byte)(Contacts(s,services)?1:0));Respond(s,services);
        float fullLength=Length(Sub(predicted,oldPosition));
        float correctedLength=Length(Sub(s.V(0xcc),oldPosition));
        float scale=fullLength>0?MathF.Min(correctedLength/fullLength,1):0;
        s.V(4,velocity);s.V(0x10,momentum);s.V(0x58,angularVelocity);s.Matrix(0x34,inverse);
        s.V(0x1c,force);s.V(0x28,torque);
        _=Linear(s,oldPosition,scale*dt);
        // Original entry/exit probes show the second helper receives the
        // original matrix again; its first quaternion/position are retained.
        Array.Copy(originalRotation,rotation,9);
        Angular(s,rotation,scale*dt,services);
        s.SetQ(predictedQ);s.V(0xcc,predicted);s.V(0x1c,Vector3.Zero);s.V(0x28,Vector3.Zero);
        s.B(0xf0,(byte)(Contacts(s,services)?1:0));Respond(s,services);
        s.ActorOrientation=services.Slerp(s.ActorOrientation,s.Q,MathF.Min(dt*4,1));
        float amount=MathF.Min(dt*100,1);
        s.ActorPosition=Add(s.ActorPosition,Scale(Sub(s.V(0xcc),s.ActorPosition),amount));
        s.Steps++;
    }

    // 0x5628e4: distinct multiplies/adds preserve the original float ordering.
    private static Vector3 Linear(NativeOffTrackState s,Vector3 old,float dt)
    {
        Vector3 a=Scale(s.V(0x1c),s.F(0x68)),v=s.V(4);
        float half=dt*.5f*dt;
        Vector3 p=Add(Add(Scale(v,dt),old),Scale(a,half));
        s.V(4,Add(v,Scale(a,dt)));return p;
    }

    // 0x562ca8 and 0x1f10c0: column-major matrices, left delta rotation.
    private static void Angular(NativeOffTrackState s,float[] rotation,float dt,IServices service)
    {
        Vector3 omega=Transform(s.Matrix(0x34),s.V(0x10));s.V(0x58,omega);
        Vector3 acceleration=Transform(s.Matrix(0x34),s.V(0x28));
        Vector3 delta=Add(Scale(omega,dt),Scale(acceleration,dt*.5f*dt));
        float square=Square(delta),reciprocal=square==0?0:1f/MathF.Sqrt(square);
        Vector3 axis=Scale(delta,reciprocal);float length=square*reciprocal;
        float angle=length<=-1?-MathF.PI/2:length>=1?MathF.PI/2:service.Asin(length);
        var matrix=Multiply(FromQuaternion(service.AxisAngle(axis,angle*.6366196870803833f)),rotation);
        Array.Copy(matrix,rotation,9);
        s.V(0x10,Add(s.V(0x10),Scale(s.V(0x28),dt)));
        s.Matrix(0x34,Multiply(rotation,Multiply(s.Matrix(0x78),Transpose(rotation))));
    }
    public static void RefreshInertia(NativeOffTrackState s)
    {var r=FromQuaternion(s.Q);s.Matrix(0x34,Multiply(Multiply(r,s.Matrix(0x78)),Transpose(r)));}

    // 0x1f20a8 contact friction; it adds to force and never directly edits v.
    private static void Friction(NativeOffTrackState s)
    {
        Vector3 n=s.V(0xe4),v=s.V(4),force=s.V(0x1c);
        float normalVelocity=Dot(n,v),normalForce=Dot(n,force);
        Vector3 tangent=Sub(v,Scale(n,normalVelocity));float square=Square(tangent);
        float reciprocal=square==0?0:1f/MathF.Sqrt(square);
        float amount=square>.1f?normalForce*.3f:normalForce*.6f*(square/.1f);
        s.V(0x1c,Add(force,Scale(Scale(tangent,reciprocal),amount)));
    }

    private static IEnumerable<Vector3> Samples(Vector3 d)
    {
        yield return new(-d.X,-d.Y,-d.Z);yield return new(d.X,-d.Y,-d.Z);
        yield return new(-d.X,d.Y,-d.Z);yield return new(d.X,d.Y,-d.Z);
        yield return new(-d.X,-d.Y,d.Z);yield return new(d.X,-d.Y,d.Z);
        yield return new(-d.X,d.Y,d.Z);yield return new(d.X,d.Y,d.Z);
        yield return new(d.X,0,0);yield return new(-d.X,0,0);
        yield return new(0,d.Y,0);yield return new(0,-d.Y,0);
        yield return new(0,0,d.Z);yield return new(0,0,-d.Z);
    }
    // 0x1f2430 -> 1f1650 -> 1f14c0 -> 5631fc -> 562b68.
    private static bool Contacts(NativeOffTrackState s,IServices service)
    {
        if(s.B(0xd9)!=0)return false;
        Vector3 centre=Add(NativeActorFrameRotation.Rotate(s.Q,s.V(0x6c)),s.V(0xcc));
        Vector3 points=Vector3.Zero,normals=Vector3.Zero;int count=0;
        var matrix=FromQuaternion(s.Q);
        foreach(var sample in Samples(s.V(0xa0)))
        {
            Vector3 point=Add(Transform(matrix,Add(sample,s.V(0xac))),s.V(0xcc));
            if(service.Height(s.Sector,new(point.X,point.Y,0))<=point.Z)continue;
            points=Add(points,point);normals=Add(normals,service.Normal(s.Sector,point));count++;
            float square=s.F(0x14)*s.F(0x14)+s.F(0x10)*s.F(0x10)+0;
            if(square!=0&&square*(1f/MathF.Sqrt(square))>1&&service.RandomRange(0,100)>70)
            {service.RandomRange(-1,1);service.RandomRange(-1,1);}
        }
        if(count==0)return false;
        Vector3 pointAverage=new(points.X/count,points.Y/count,points.Z/count);
        float normSquare=Square(normals),reciprocal=normSquare==0?0:1f/MathF.Sqrt(normSquare);
        Vector3 normal=Scale(normals,reciprocal);
        if(normSquare==0||normSquare*reciprocal<=.0001f)normal=new(0,0,1);
        s.V(0xe4,normal);
        Vector3 lever=Sub(pointAverage,centre);
        Vector3 pointVelocity=Add(s.V(4),Cross(s.V(0x58),lever));
        Vector3 crossed=Cross(lever,normal),inertiaCross=Transform(s.Matrix(0x34),crossed);
        Vector3 response=Cross(inertiaCross,lever);
        float factor=-(s.F(0x9c)+1f);
        float numerator=normal.Y*pointVelocity.Y*factor;
        numerator+=normal.X*pointVelocity.X*factor;numerator+=normal.Z*pointVelocity.Z*factor;
        float denominator=normal.Y*response.Y;denominator+=normal.X*response.X;denominator+=normal.Z*response.Z;
        denominator+=(s.F(0x68)+0)*Square(normal);
        Impulse(s,lever,Scale(normal,numerator/denominator));return true;
    }
    private static void Respond(NativeOffTrackState s,IServices service)
    {
        foreach(var sample in Samples(s.V(0xa0)))
        {
            Vector3 point=Add(NativeActorFrameRotation.Rotate(s.Q,Add(sample,s.V(0xac))),s.V(0xcc));
            float height=service.Height(s.Sector,new(point.X,point.Y,0));
            if(point.Z<height){var p=s.V(0xcc);p.Z+=height-point.Z;s.V(0xcc,p);}
        }
    }
    private static void Impulse(NativeOffTrackState s,Vector3 lever,Vector3 impulse)
    {
        s.V(4,Add(s.V(4),Scale(impulse,s.F(0x68))));
        s.V(0x10,Add(Cross(lever,impulse),s.V(0x10)));
        s.V(0x58,Transform(s.Matrix(0x34),s.V(0x10)));
    }
    public static float[] FromQuaternion(Quaternion q)
    {
        float xx=q.X*(q.X+q.X),y2=q.Y+q.Y,z2=q.Z+q.Z,wX=q.W*(q.X+q.X);
        return [1-(q.Y*y2+q.Z*z2),q.X*y2+z2*q.W,q.X*z2-y2*q.W,
            q.X*y2-z2*q.W,1-(xx+q.Z*z2),q.Y*z2+wX,
            q.X*z2+y2*q.W,q.Y*z2-wX,1-(xx+q.Y*y2)];
    }
    public static float[] Multiply(float[] a,float[] b)
    {
        var result=new float[9];
        for(int row=0;row<3;row++)for(int col=0;col<3;col++)
        {float v=a[3+col]*b[row*3+1];v+=a[col]*b[row*3];v+=a[6+col]*b[row*3+2];result[row*3+col]=v;}
        return result;
    }
    private static float[] Transpose(float[] m)=>[m[0],m[3],m[6],m[1],m[4],m[7],m[2],m[5],m[8]];
    private static Vector3 Transform(float[] m,Vector3 v)
    {float x=v.Y*m[3];x+=v.X*m[0];x+=v.Z*m[6];float y=v.Y*m[4];y+=v.X*m[1];y+=v.Z*m[7];float z=v.Y*m[5];z+=v.X*m[2];z+=v.Z*m[8];return new(x,y,z);}
    private static Vector3 Add(Vector3 a,Vector3 b)=>new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    private static Vector3 Sub(Vector3 a,Vector3 b)=>new(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
    private static Vector3 Scale(Vector3 a,float b)=>new(a.X*b,a.Y*b,a.Z*b);
    private static Vector3 Cross(Vector3 a,Vector3 b)=>new(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X);
    private static float Dot(Vector3 a,Vector3 b){float v=a.Y*b.Y;v+=a.X*b.X;v+=a.Z*b.Z;return v;}
    private static float Square(Vector3 v)=>Dot(v,v);
    private static float Length(Vector3 v){float square=Square(v);return square==0?0:square*(1f/MathF.Sqrt(square));}
}
