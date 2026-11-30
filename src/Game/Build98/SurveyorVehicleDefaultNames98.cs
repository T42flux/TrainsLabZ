#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private List<string> CurrentVehicleNames98() =>
        NativeTrains93.SelectMany(train => train.Vehicles).Select(vehicle => vehicle.Name).ToList();

    private string DefaultVehicleName98(NativeEditorVehicle93 vehicle, List<string> names)
    {
        string key = $"{vehicle.Resource.User}:{vehicle.Resource.Content}";
        string basis = _trainModels93![key].Name;
        int next = 1;
        // ANG1 TrainCarSpec creation 0x5c6ba0–0x5c6e20 scans the authored
        // name prefix, parses a decimal suffix with sscanf(" %d"), and
        // formats the next vehicle name using the greatest existing suffix.
        foreach (string current in names)
        {
            if (!current.StartsWith(basis, StringComparison.Ordinal)) continue;
            ReadOnlySpan<char> suffix = current.AsSpan(basis.Length).TrimStart();
            int length = suffix.Length > 0 && suffix[0] is '+' or '-' ? 1 : 0;
            while (length < suffix.Length && char.IsAsciiDigit(suffix[length])) length++;
            if (length > 0 && int.TryParse(suffix[..length], NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out int number) && number >= next)
                next = checked(number + 1);
        }
        string name = FormattableString.Invariant($"{basis} {next}");
        names.Add(name);
        return name;
    }
}
#endif
