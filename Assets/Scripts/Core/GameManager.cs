/// <summary>
/// Central game state machine. Owns the authoritative GameState and drives transitions
/// between MainMenu, Playing, Paused, MissionSuccess, MissionFailed, and GameOver.
/// All state changes are broadcast via EventBus — nothing polls this directly.
/// Lives on the persistent "GameSystems" GameObject in the Bootstrap scene.
/// </summary>
using UnityEngine;
using TankSandbox.Utilities;
using TankSandbox.Core.Events;

namespace TankSandbox.Core
{
    public enum GameState
    {
        MainMenu,
        Playing,
        Paused,
        MissionSuccess,
        MissionFailed,
        GameOver
    }

    public class GameManager : Singleton<GameManager>
    {
        public GameState CurrentState { get; private set; } = GameState.MainMenu;

        protected override void Awake()
        {
            base.Awake();
        }

        /// <summary>Transitions to Playing state and begins the active mission.</summary>
        public void StartMission()
        {
            SetState(GameState.Playing);
            Time.timeScale = 1f;
        }

        /// <summary>Pauses the game. Only valid from Playing state.</summary>
        public void PauseGame()
        {
            if (CurrentState != GameState.Playing) return;
            SetState(GameState.Paused);
            Time.timeScale = 0f;
        }

        /// <summary>Resumes from Paused state.</summary>
        public void ResumeGame()
        {
            if (CurrentState != GameState.Paused) return;
            SetState(GameState.Playing);
            Time.timeScale = 1f;
        }

        /// <summary>Ends the current mission with no score (back-compat overload).</summary>
        public void EndMission(bool success) => EndMission(success, 0);

        /// <summary>
        /// Ends the current mission. Transitions to MissionSuccess or MissionFailed and fires
        /// MissionCompleteEvent with the final score. Re-entry guarded so whoever resolves first
        /// wins — MissionManager (with the real score) resolves before PlayerTank's score-less call.
        /// </summary>
        public void EndMission(bool success, int score)
        {
            if (CurrentState == GameState.MissionSuccess ||
                CurrentState == GameState.MissionFailed ||
                CurrentState == GameState.GameOver)
                return; // already resolved

            Time.timeScale = 1f;
            SetState(success ? GameState.MissionSuccess : GameState.MissionFailed);
            EventBus.Publish(new MissionCompleteEvent { Success = success, Score = score });
        }

        /// <summary>Transitions to GameOver (e.g. no lives remaining).</summary>
        public void TriggerGameOver()
        {
            SetState(GameState.GameOver);
        }

        /// <summary>Returns to MainMenu state and clears transient event subscriptions.</summary>
        public void ReturnToMainMenu()
        {
            SetState(GameState.MainMenu);
        }

        private void SetState(GameState newState)
        {
            if (CurrentState == newState) return;

            var evt = new GameStateChangedEvent
            {
                Previous = CurrentState,
                Current = newState
            };

            CurrentState = newState;
            EventBus.Publish(evt);
        }
    }
}
