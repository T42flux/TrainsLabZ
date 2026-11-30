using TrainzLab.Runtime.Jobs;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private const int MinVehiclePoseBatch98 = 96;
    private static readonly int VehiclePoseWorkers98 =
        int.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_VEHICLE_POSE_WORKERS98"), out int requested)
            ? Math.Clamp(requested, 1, 4) : 1;

    private sealed class VehiclePoseBatch98 : ITrainWorkBatch
    {
        private const int ChunkSize = 24;
        internal readonly List<NativeVehicleAnimationModel> Models = new();
        internal int Workers;

        public void Execute(int index)
        {
            for (int start = index * ChunkSize; start < Models.Count; start += Workers * ChunkSize)
            {
                int end = Math.Min(start + ChunkSize, Models.Count);
                for (int i = start; i < end; i++)
                    Models[i].ComputeSkeletonPoses98();
            }
        }
    }

    private readonly VehiclePoseBatch98 _vehiclePoseBatch98 = new();
    internal long VehiclePoseParallelBatches98 { get; private set; }

    private void AdvanceNativeVehicleAnimations(double seconds, float dt)
        => AdvanceVehicleAnimations98(seconds, dt, VehiclePoseWorkers98);

    private void AdvanceVehicleAnimations98(double seconds, float dt, int workers)
    {
        bool dispatch = workers > 1 && _vehicleAnimations.Count >= MinVehiclePoseBatch98;
        _vehiclePoseBatch98.Workers = workers;
        var models = _vehiclePoseBatch98.Models;
        try
        {
            foreach (var (car, model) in _vehicleAnimations)
            {
                // An animation event can run game code synchronously. Earlier
                // poses must already be visible when that event sees the world.
                bool callback = model.EventPublished is not null;
                if (callback && models.Count != 0)
                    PublishPreparedVehiclePoses98();
                model.BindProducts(car.Dynamics?.Products);
                bool poseDue = NativeNormalReadback.AnimationPoseDue97f8(car);
                if (!dispatch || callback || !poseDue)
                    model.Advance(seconds, dt, poseDue);
                else if (model.AdvanceTimeline98(seconds, dt))
                    models.Add(model);
            }
            PublishPreparedVehiclePoses98();
        }
        finally { models.Clear(); }
    }

    private void PublishPreparedVehiclePoses98()
    {
        var models = _vehiclePoseBatch98.Models;
        if (models.Count >= MinVehiclePoseBatch98)
        {
            TrainWorkScheduler.Run(_vehiclePoseBatch98, _vehiclePoseBatch98.Workers);
            VehiclePoseParallelBatches98++;
            foreach (var model in models)
                model.FinishPreparedAdvance98();
        }
        else
        {
            foreach (var model in models)
            {
                model.ComputeSkeletonPoses98();
                model.FinishPreparedAdvance98();
            }
        }
        models.Clear();
    }
}
