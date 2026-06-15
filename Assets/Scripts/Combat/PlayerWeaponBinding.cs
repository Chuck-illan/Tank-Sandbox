/// <summary>
/// Glue that connects player input to the reusable WeaponController. Reads FireHeld from the player's
/// TankInputReader and fires along the turret's aim direction. Keeps all player-specific input out of
/// WeaponController so the same weapon code serves enemies and turrets unchanged.
/// </summary>
using UnityEngine;
using TankSandbox.Movement;

namespace TankSandbox.Combat
{
    public class PlayerWeaponBinding : MonoBehaviour
    {
        [SerializeField] private TankInputReader _input;
        [SerializeField] private TurretController _turret;
        [SerializeField] private WeaponController _weapon;
        [SerializeField] private FactionMember _faction;

        private void Awake()
        {
            if (_input == null)   TryGetComponent(out _input);
            if (_turret == null)  TryGetComponent(out _turret);
            if (_weapon == null)  TryGetComponent(out _weapon);
            if (_faction == null) TryGetComponent(out _faction);
        }

        private void Update()
        {
            if (_input == null || _turret == null || _weapon == null) return;

            // Held fire; the weapon's own fireRate cooldown gates the cadence.
            if (_input.FireHeld)
            {
                Faction faction = _faction != null ? _faction.Faction : Faction.Player;
                _weapon.TryFire(_turret.AimDirection, gameObject, faction);
            }
        }
    }
}
