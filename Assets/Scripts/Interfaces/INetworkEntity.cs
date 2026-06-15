/// <summary>
/// Multiplayer stub. Any entity that will need network synchronisation must implement
/// this interface so it can be located and wired up when the networking layer is added.
/// TODO: Replace stub bodies with Netcode for GameObjects (NGO) or Mirror calls
///       when multiplayer is implemented (Stage N).
/// </summary>
namespace TankSandbox.Interfaces
{
    public interface INetworkEntity
    {
        /// <summary>Unique network identifier assigned at spawn.</summary>
        int NetworkId { get; }

        /// <summary>Push local state to the network.</summary>
        void SyncState();

        /// <summary>Called by the network layer when this entity is fully spawned.</summary>
        void OnNetworkSpawn();
    }
}
