#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal static class SurveyorLocalConsistPalette98
{
    internal static IEnumerable<(QuickDriveSavedConsist Source, NativeTrainStockKey93[] Members)> Bind(
        IEnumerable<LocalPreparedConsist98> sources, IReadOnlyList<NativeTrainStock93> palette,
        IReadOnlyDictionary<string, QuickDriveVehicleTemplate> models)
    {
        var stock = palette.Where(row =>
        {
            var key = row.Vehicle.Resource;
            string model = FormattableString.Invariant($"{key.User}:{key.Content}");
            return models.TryGetValue(model, out var template) &&
                (template.PreparedResource98 is null || template.PreparedResource98 == key);
        }).GroupBy(row => row.Vehicle.Resource).ToDictionary(group => group.Key, group => group.First().Key);
        var byFamily = stock.Keys.ToLookup(key => (key.User, key.Content));
        foreach (var source in sources.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(row => row.Key.ToString(), StringComparer.Ordinal))
        {
            IReadOnlyList<LocalPreparedConsistCar98> declared = source.Cars;
            if (declared.Count == 0) continue;
            var members = new NativeTrainStockKey93[declared.Count];
            var cars = new QuickDriveSavedVehicle[declared.Count];
            int index = 0;
            foreach (var car in declared)
            {
                var key = car.Key;
                if (!stock.TryGetValue(key, out var member))
                {
                    if (key.Version != 0) break;
                    var candidates = byFamily[(key.User, key.Content)].Take(2).ToArray();
                    if (candidates.Length != 1) break;
                    key = candidates[0];
                    member = stock[key];
                }
                members[index] = member;
                cars[index++] = new(key.ToString(), car.Facing);
            }
            if (index == cars.Length)
                yield return (new(source.Key.ToString(), source.Name, Array.AsReadOnly(cars), source.SourceSha256), members);
        }
    }
}
#endif
