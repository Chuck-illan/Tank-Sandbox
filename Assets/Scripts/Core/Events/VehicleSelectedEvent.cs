/// <summary>
/// Published by the vehicle selection UI when the player picks a vehicle (during the frozen Briefing
/// phase). PlayerSpawner listens and re-applies the chosen VehicleDefinition to the live player. Plain
/// EventBus payload — the UI never references the spawner directly.
/// </summary>
using System;
using TankSandbox.Entities;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct VehicleSelectedEvent
    {
        public VehicleDefinition Vehicle;
    }
}
