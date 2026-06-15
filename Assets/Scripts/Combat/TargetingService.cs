/// <summary>
/// Single source of "where is the player" for all hostile AI. Tracks the player transform via
/// PlayerSpawnedEvent / PlayerDiedEvent so enemy tanks and turrets never hard-reference PlayerTank.
/// Lives on a scene systems object so it is subscribed before the player spawns.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Utilities;

namespace TankSandbox.Combat
{
    public class TargetingService : Singleton<TargetingService>
    {
        public Transform CurrentTarget { get; private set; }
        public bool HasTarget => CurrentTarget != null;

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerSpawnedEvent>(OnPlayerSpawned);
            EventBus.Subscribe<PlayerDiedEvent>(OnPlayerDied);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerSpawnedEvent>(OnPlayerSpawned);
            EventBus.Unsubscribe<PlayerDiedEvent>(OnPlayerDied);
        }

        private void OnPlayerSpawned(PlayerSpawnedEvent e)
        {
            if (e.PlayerTank != null) CurrentTarget = e.PlayerTank.transform;
        }

        private void OnPlayerDied(PlayerDiedEvent e) => CurrentTarget = null;
    }
}
