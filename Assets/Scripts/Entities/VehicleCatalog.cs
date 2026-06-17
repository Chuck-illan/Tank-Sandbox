/// <summary>
/// An ordered list of the vehicles the player may pick. The selection UI reads it and the
/// PlayerSpawner uses entry 0 as the default. Adding a vehicle = author a VehicleDefinition and append
/// it here; no code changes anywhere.
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.Entities
{
    [CreateAssetMenu(fileName = "VehicleCatalog", menuName = "Tank Sandbox/Entities/Vehicle Catalog", order = 2)]
    public class VehicleCatalog : ScriptableObject
    {
        public List<VehicleDefinition> vehicles = new List<VehicleDefinition>();

        /// <summary>The default selection (first entry), or null if the catalog is empty.</summary>
        public VehicleDefinition Default => (vehicles != null && vehicles.Count > 0) ? vehicles[0] : null;
    }
}
