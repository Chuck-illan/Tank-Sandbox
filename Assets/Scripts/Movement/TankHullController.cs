/// <summary>
/// Physics-based hull movement for a top-down tank. In FixedUpdate it rotates the hull from steer
/// input and drives forward/reverse thrust along the hull's facing (+Y / transform.up), all scaled
/// by the current terrain multipliers from TerrainEffector. Traction blends velocity toward the
/// facing direction so low-traction terrain (water/ice) produces slide. Impassable cells are
/// blocked in code via WorldManager.IsPassable (terrain has no physics colliders) using a
/// per-axis probe so the tank can still slide along walls. Uses Rigidbody2D only — no Transform moves.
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

        [Tooltip("How far ahead of centre to probe for impassable cells, in units (≈ hull half-size).")]
        [SerializeField] private float _probeDistance = 0.6f;

        public bool ControlEnabled { get; set; } = true;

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

            // ── Impassability: block movement into impassable cells (per axis for wall sliding). ──
            newVel = BlockImpassable(newVel, dt);

            _rb.linearVelocity = newVel;
        }

        /// <summary>
        /// Zeroes a velocity axis if moving along it would enter an impassable cell. Probing each
        /// axis independently lets the tank slide along a wall instead of sticking to it.
        /// </summary>
        private Vector2 BlockImpassable(Vector2 vel, float dt)
        {
            var world = WorldManager.Instance;
            if (world == null) return vel;

            Vector2 pos = _rb.position;

            if (Mathf.Abs(vel.x) > 0.001f)
            {
                Vector2 probe = pos + new Vector2(Mathf.Sign(vel.x) * _probeDistance, 0f);
                if (!world.IsPassable(probe)) vel.x = 0f;
            }
            if (Mathf.Abs(vel.y) > 0.001f)
            {
                Vector2 probe = pos + new Vector2(0f, Mathf.Sign(vel.y) * _probeDistance);
                if (!world.IsPassable(probe)) vel.y = 0f;
            }
            return vel;
        }
    }
}
