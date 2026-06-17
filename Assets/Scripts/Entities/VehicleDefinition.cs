/// <summary>
/// The single "selection unit" for a playable vehicle: it bundles existing data assets (TankStats,
/// WeaponDefinition) with this stage's new capability + visual payloads. The selection UI lists these,
/// and PlayerVehicleConfigurator applies one to the spawned player at runtime. Authoring a new vehicle
/// is purely a matter of creating one of these assets and adding it to the VehicleCatalog — no code.
/// </summary>
using UnityEngine;
using TankSandbox.Combat;

namespace TankSandbox.Entities
{
    [CreateAssetMenu(fileName = "Vehicle", menuName = "Tank Sandbox/Entities/Vehicle Definition", order = 1)]
    public class VehicleDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable unique key for save data / selection.")]
        public string vehicleId;
        public string displayName;

        [Header("Loadout (existing assets)")]
        public TankStats stats;
        public WeaponDefinition weapon;

        [Header("Capabilities + visuals (Stage 6 schema)")]
        public VehicleCapabilities capabilities = new VehicleCapabilities();
        public VehicleVisualProfile visuals = new VehicleVisualProfile();
    }
}
