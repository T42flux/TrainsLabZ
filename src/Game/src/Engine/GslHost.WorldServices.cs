using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Invoked only by the existing bounded callback dispatcher on the owning
    // engine thread. The sink must not issue another blocking VM request.
    public Func<string, JsonElement, object>? NativeWorldService { get; set; }
}
