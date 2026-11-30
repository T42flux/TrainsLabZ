namespace TrainzLab.Engine
{
    using System;
    using System.Globalization;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    // Invalid NEW fields normalize individually, never defaulting an otherwise
    // valid older/future settings file and discarding its unrelated preferences.
    public abstract class RenderFloatConverter136 : JsonConverter<float>
    {
        protected abstract float Default136 {get;}
        protected abstract float Normalise136(float value);
        public override bool HandleNull=>true;
        public override float Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            float value=Default136;
            if(reader.TokenType==JsonTokenType.Number&&reader.TryGetSingle(out value)||
                reader.TokenType==JsonTokenType.String&&float.TryParse(reader.GetString(),NumberStyles.Float,CultureInfo.InvariantCulture,out value))
                return float.IsFinite(value)?Normalise136(value):Default136;
            using var ignored=JsonDocument.ParseValue(ref reader);return Default136;
        }
        public override void Write(Utf8JsonWriter writer,float value,JsonSerializerOptions options)
            =>writer.WriteNumberValue(float.IsFinite(value)?Normalise136(value):Default136);
    }
    public sealed class FogDensityConverter136 : RenderFloatConverter136
    {
        protected override float Default136=>1;
        protected override float Normalise136(float value)=>Math.Clamp(value,0,2);
    }
    public sealed class ChunkDistanceConverter136 : RenderFloatConverter136
    {
        protected override float Default136=>0;
        protected override float Normalise136(float value)=>Math.Max(0,value);
    }
    public sealed class ChunkCullingConverter136 : JsonConverter<bool>
    {
        public override bool HandleNull=>true;
        public override bool Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            if(reader.TokenType is JsonTokenType.True or JsonTokenType.False)return reader.GetBoolean();
            if(reader.TokenType==JsonTokenType.String&&bool.TryParse(reader.GetString(),out bool value))return value;
            using var ignored=JsonDocument.ParseValue(ref reader);return false;
        }
        public override void Write(Utf8JsonWriter writer,bool value,JsonSerializerOptions options)=>writer.WriteBooleanValue(value);
    }
}
