/// <summary>
/// Applies a chosen VehicleDefinition to the player tank instance: pushes stats into the hull / turret /
/// PlayerTank (which re-inits health), swaps the weapon via WeaponController.SetWeapon, sets the
/// capability payload on the hull and the terrain modifier table on the TerrainEffector, and applies the
/// hull/turret sprites. Lives on the player prefab so a single base prefab can become any vehicle at
/// spawn — no per-vehicle prefab. Idempotent: calling Apply again (e.g. re-selecting during Briefing)
/// simply re-applies the new definition. Holds no cross-system references; it is driven by PlayerSpawner.
/// </summary>
using UnityEngine;
using TankSandbox.Combat;
using TankSandbox.Entities;
using TankSandbox.Movement;

namespace TankSandbox.GameFlow
{
    public class PlayerVehicleConfigurator : MonoBehaviour
    {
        [Tooltip("Hull sprite renderer (the 'Hull' child). Auto-found by name if unset.")]
        [SerializeField] private SpriteRenderer _hullRenderer;
        [Tooltip("Turret sprite renderer (the 'Turret' child). Auto-found by name if unset.")]
        [SerializeField] private SpriteRenderer _turretRenderer;

        private TankHullController _hull;
        private TurretController _turret;
        private TerrainEffector _terrain;
        private WeaponController _weapon;
        private PlayerTank _player;
        private DrowningHazard _drowning;

        private void Awake()
        {
            _hull     = GetComponent<TankHullController>();
            _turret   = GetComponent<TurretController>();
            _terrain  = GetComponent<TerrainEffector>();
            _weapon   = GetComponent<WeaponController>();
            _player   = GetComponent<PlayerTank>();
            _drowning = GetComponent<DrowningHazard>();

            // Resolve sprite renderers by child name if they were not wired in the prefab.
            if (_hullRenderer == null)   _hullRenderer   = FindRenderer("Hull");
            if (_turretRenderer == null) _turretRenderer = FindRenderer("Turret");
        }

        /// <summary>Retunes this player instance to the given vehicle. Null is ignored.</summary>
        public void Apply(VehicleDefinition def)
        {
            if (def == null) return;

            if (_hull != null)    _hull.Configure(def.stats, def.capabilities);
            if (_turret != null)  _turret.SetStats(def.stats);
            if (_terrain != null) _terrain.SetModifierTable(def.capabilities != null ? def.capabilities.terrainModifiers : null);
            if (_weapon != null && def.weapon != null) _weapon.SetWeapon(def.weapon);
            if (_player != null)  _player.Configure(def.stats);
            if (_drowning != null) _drowning.Configure(def.capabilities); // amphibious APC never drowns

            ApplyVisuals(def.visuals);
        }

        private void ApplyVisuals(VehicleVisualProfile visuals)
        {
            if (visuals == null) return;
            if (_hullRenderer != null && visuals.hullSprite != null)   _hullRenderer.sprite = visuals.hullSprite;
            if (_turretRenderer != null && visuals.turretSprite != null) _turretRenderer.sprite = visuals.turretSprite;
        }

        private SpriteRenderer FindRenderer(string childName)
        {
            var child = transform.Find(childName);
            return child != null ? child.GetComponent<SpriteRenderer>() : null;
        }
    }
}
