/// <summary>
/// Implemented by mission objective objects (retrieve item, destroy target, reach zone).
/// The mission system polls IsComplete; ObjectiveUpdatedEvent is fired when state changes.
/// </summary>
namespace TankSandbox.Interfaces
{
    public interface IObjective
    {
        /// <summary>True once the objective's win condition is met.</summary>
        bool IsComplete { get; }

        /// <summary>Called by the mission system when IsComplete first becomes true.</summary>
        void OnObjectiveComplete();
    }
}
