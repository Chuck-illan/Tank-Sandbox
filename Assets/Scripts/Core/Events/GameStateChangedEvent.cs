/// <summary>
/// Fired by GameManager whenever the game state transitions.
/// Subscribers can react to specific state pairs (e.g. Playing → Paused).
/// </summary>
using System;
using TankSandbox.Core;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct GameStateChangedEvent
    {
        public GameState Previous;
        public GameState Current;
    }
}
