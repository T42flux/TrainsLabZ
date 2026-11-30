using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Save-only finite binary32 components. OpenTK computed vector and
/// matrix properties are not state and must never be traversed by JSON. Writes
/// use fixed-length numeric arrays; exact flat component objects remain readable.</summary>
public static class CheckpointMathJson83
{
    public static JsonSerializerOptions Create(JsonSerializerOptions options)
    {
        var result=new JsonSerializerOptions(options);
        result.Converters.Insert(0,new Vector2Components());result.Converters.Insert(0,new Vector3Components());
        result.Converters.Insert(0,new Vector4Components());result.Converters.Insert(0,new QuaternionComponents());
        result.Converters.Insert(0,new Matrix4Components());return result;
    }
    private abstract class Components<T>(string[] names):JsonConverter<T> where T:struct
    {
        protected abstract float[] Values(T value);
        protected abstract T Value(float[] components);
        private static float Number(ref Utf8JsonReader reader)
        {
            if(reader.TokenType!=JsonTokenType.Number||!reader.TryGetSingle(out float value)||!float.IsFinite(value))
                throw new JsonException("Checkpoint math components must be finite binary32 numbers.");
            return value;
        }
        public override T Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            var values=new float[names.Length];
            if(reader.TokenType==JsonTokenType.StartArray)
            {
                for(int i=0;i<values.Length;i++)
                {
                    if(!reader.Read())throw new JsonException("Truncated checkpoint math array.");
                    values[i]=Number(ref reader);
                }
                if(!reader.Read()||reader.TokenType!=JsonTokenType.EndArray)throw new JsonException("Checkpoint math component count differs.");
            }
            else if(reader.TokenType==JsonTokenType.StartObject)
            {
                int seen=0;
                while(reader.Read()&&reader.TokenType!=JsonTokenType.EndObject)
                {
                    if(reader.TokenType!=JsonTokenType.PropertyName)throw new JsonException("Invalid checkpoint component object.");
                    string key=reader.GetString()!;int index=Array.FindIndex(names,n=>n.Equals(key,StringComparison.OrdinalIgnoreCase));
                    if(index<0||(seen&(1<<index))!=0)throw new JsonException("Unknown or repeated checkpoint math component: "+key);
                    if(!reader.Read())throw new JsonException("Truncated checkpoint component.");
                    values[index]=Number(ref reader);seen|=1<<index;
                }
                if(reader.TokenType!=JsonTokenType.EndObject||seen!=(1<<values.Length)-1)throw new JsonException("Incomplete checkpoint math component object.");
            }
            else throw new JsonException("Checkpoint math value is not a component array/object.");
            return Value(values);
        }
        public override void Write(Utf8JsonWriter writer,T value,JsonSerializerOptions options)
        {
            var values=Values(value);
            if(values.Length!=names.Length||values.Any(v=>!float.IsFinite(v)))throw new JsonException("Checkpoint math contains a non-finite binary32 component.");
            writer.WriteStartArray();foreach(float component in values)writer.WriteNumberValue(component);writer.WriteEndArray();
        }
    }
    private sealed class Vector2Components():Components<Vector2>(["x","y"])
    {protected override float[] Values(Vector2 v)=>[v.X,v.Y];protected override Vector2 Value(float[] c)=>new(c[0],c[1]);}
    private sealed class Vector3Components():Components<Vector3>(["x","y","z"])
    {protected override float[] Values(Vector3 v)=>[v.X,v.Y,v.Z];protected override Vector3 Value(float[] c)=>new(c[0],c[1],c[2]);}
    private sealed class Vector4Components():Components<Vector4>(["x","y","z","w"])
    {protected override float[] Values(Vector4 v)=>[v.X,v.Y,v.Z,v.W];protected override Vector4 Value(float[] c)=>new(c[0],c[1],c[2],c[3]);}
    private sealed class QuaternionComponents():Components<Quaternion>(["x","y","z","w"])
    {protected override float[] Values(Quaternion v)=>[v.X,v.Y,v.Z,v.W];protected override Quaternion Value(float[] c)=>new(c[0],c[1],c[2],c[3]);}
    private sealed class Matrix4Components():Components<Matrix4>(["m11","m12","m13","m14","m21","m22","m23","m24","m31","m32","m33","m34","m41","m42","m43","m44"])
    {
        protected override float[] Values(Matrix4 v)=>[v.Row0.X,v.Row0.Y,v.Row0.Z,v.Row0.W,v.Row1.X,v.Row1.Y,v.Row1.Z,v.Row1.W,
            v.Row2.X,v.Row2.Y,v.Row2.Z,v.Row2.W,v.Row3.X,v.Row3.Y,v.Row3.Z,v.Row3.W];
        protected override Matrix4 Value(float[] c)=>new(c[0],c[1],c[2],c[3],c[4],c[5],c[6],c[7],c[8],c[9],c[10],c[11],c[12],c[13],c[14],c[15]);
    }
}
