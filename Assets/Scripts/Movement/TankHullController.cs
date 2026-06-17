/// <summary>
/// Physics-based hull movement for a top-down tank. In FixedUpdate it rotates the hull from steer
/// input and drives forward/reverse thrust along the hull's facing (+Y / transform.up), all scaled
/// by the current terrain multipliers from TerrainEffector. Traction blends velocity toward the
/// facing direction so low-traction terrain produces slide.
///
/// Collision split: solid/breakable OBSTACLES are handled by the Obstacle Tilemap's CompositeCollider2D
/// (real physics). Water has NO collider and is no longer constrained here — as of Stage 7.1 a
/// non-amphibious vehicle can physically drive into deep water and the DrowningHazard takes over
/// (drown-instead-of-wall); shallow water is just passable terrain, slowed via its TerrainEffectData.
/// Uses Rigidbody2D only — no Transform moves.
/// </summary>
using UnityEngine;
using TankSandbox.Entities;
using TankSandbox.World;

namespace TankSandbox.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class TankHullController : MonoBehaviour
    {
        [SerializeField] private TankStats _stats;
        [SerializeField] private TankInputReader _input;
        [SerializeField] private TerrainEffector _terrain;
        [SerializeField] private Rigidbody2D _rb;

        public bool ControlEnabled { get; set; } = true;

        /// <summary>
        /// Runtime entry point used by the spawner to retune this hull for a chosen vehicle: swaps the
        /// stats asset. The serialized <c>_stats</c> remains the fallback if Configure is never called.
        /// (Capabilities are no longer consulted here — water behaviour moved to DrowningHazard in
        /// Stage 7.1 — but the parameter is kept so the Stage 6 call site stays unchanged.)
        /// </summary>
        public void Configure(TankStats stats, VehicleCapabilities capabilities)
        {
            if (stats != null) _stats = stats;
        }

        private void Awake()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            if (_input == null) _input = GetComponent<TankInputReader>();
            if (_terrain == null) _terrain = GetComponent<TerrainEffector>();

            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;       // rotation is driven explicitly, not by physics torque
            _rb.linearDamping = 0f;          // deceleration handled in code
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void FixedUpdate()
        {
            if (!ControlEnabled || _stats == null || _input == null)
                return;

            float dt = Time.fixedDeltaTime;
            float speedMult    = _terrain != null ? _terrain.SpeedMult : 1f;
            float accelMult    = _terrain != null ? _terrain.AccelMult : 1f;
            float turnMult     = _terrain != null ? _terrain.TurnMult : 1f;
            float tractionMult = _terrain != null ? _terrain.TractionMult : 1f;

            Vector2 move = _input.MoveInput;

            // ── Rotation: A/D (move.x) rotate the hull. Positive x (D) turns clockwise. ──
            float turn = -move.x * _stats.hullTurnRate * turnMult * dt;
            _rb.MoveRotation(_rb.rotation + turn);

            // ── Thrust: W/S (move.y) along the hull facing. ──
            Vector2 facing = _rb.transform.up;
            float throttle = move.y;
            float targetSpeed = throttle >= 0f
                ? throttle * _stats.maxMoveSpeed
                : throttle * _stats.maxMoveSpeed * _stats.reverseSpeedMultiplier;
            targetSpeed *= speedMult;

            // Accelerate the forward component toward target; perpendicular component is the slide.
            float forwardSpeed = Vector2.Dot(_rb.linearVelocity, facing);
            float newForwardSpeed = Mathf.MoveTowards(
                forwardSpeed, targetSpeed, _stats.acceleration * accelMult * dt);

            Vector2 alignedVel = facing * newForwardSpeed;

            // Traction: blend toward fully-aligned velocity. Low traction keeps more of the old
            // (sideways) velocity, producing drift.
            float tractionRate = Mathf.Clamp01(_stats.baseTraction * tractionMult * dt);
            Vector2 newVel = Vector2.Lerp(_rb.linearVelocity, alignedVel, tractionRate);

            // Water is no longer blocked here (drown-instead-of-wall). Obstacles collide via the
            // composite collider; deep water entry is handled by DrowningHazard.
            _rb.linearVelocity = newVel;
        }
    }
}
