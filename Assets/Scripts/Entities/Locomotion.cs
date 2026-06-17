/// <summary>
/// How a vehicle moves over ground. This is a movement *style* axis only — water capability is a
/// separate flag on <see cref="VehicleCapabilities"/> (the APC is Tracked AND amphibious), so do not
/// add water-traversal values here. Consumed by per-vehicle terrain modifiers (this stage) and the
/// Stage 9 locomotion-visual animator.
/// </summary>
namespace TankSandbox.Entities
{
    public enum Locomotion
    {
        Tracked,
        Wheeled,
    }
}
