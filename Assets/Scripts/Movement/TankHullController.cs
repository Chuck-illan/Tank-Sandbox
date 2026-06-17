/// <summary>
/// Physics-based hull movement for a top-down tank. In FixedUpdate it rotates the hull from steer
/// input and drives forward/reverse thrust along the hull's facing (+Y / transform.up), all scaled
/// by the current terrain multipliers from TerrainEffector. Traction blends velocity toward the
/// facing direction so low-traction terrain produces slide.
///
/// Collision split (post-stabilization): solid/breakable OBSTACLES are handled by the Obstacle
/// Tilemap's CompositeCollider2D (real physics), so this controller no longer code-blocks them.
/// Only impassable TERRAIN (water — which has no collider) is constrained here, and as a SLIDE:
/// the velocity component pointing into the water is removed (projected onto the boundary tangent)
/// so the tank glides along the edge instead of jamming, and reversing out always works.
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

        [Tooltip("How far ahead of centre to probe for impassable cells, in units (≈ hull half-size).")]
        [SerializeField] private float _probeDistance = 0.6f;

        public bool ControlEnabled { get; set; } = true;

        // Optional per-vehicle capabilities, set by PlayerVehicleConfigurator at spawn. Null = the
        // conservative ground default (today's behaviour) — never trap, never cross water.
        private VehicleCapabilities _capabilities;

        /// <summary>
        /// Runtime entry point used by the spawner to retune this hull for a chosen vehicle: swaps the
        /// stats asset and sets the capability payload. Passing null capabilities reverts to the ground
        /// default. The serialized <c>_stats</c> remains the fallback if Configure is never called.
        /// </summary>
        public void Configure(TankStats stats, VehicleCapabilities capabilities)
        {
            if (stats != null) _stats = stats;
            _capabilities = capabilities;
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

            // ── Impassable terrain (water): slide along the edge, never jam. ──
            newVel = SlideAlongImpassableTerrain(newVel);

            _rb.linearVelocity = newVel;
        }

        /// <summary>
        /// Removes only the velocity component heading INTO impassable terrain (water), projecting it
        /// onto the boundary tangent so the tank slides along the edge. Movement AWAY from the water is
        /// never constrained, so the tank can always reverse out. As a safety valve, if the tank is
        /// somehow already standing on impassable terrain, the constraint is disabled entirely so it can
        /// always drive free. Obstacles are intentionally NOT handled here — the composite collider does.
        /// </summary>
        private Vector2 SlideAlongImpassableTerrain(Vector2 vel)
        {
            var world = WorldManager.Instance;
            if (world == null) return vel;

            Vector2 pos = _rb.position;

            // Safety: if the vehicle is somehow standing on terrain impassable to IT (e.g. nudged onto
            // deep water), lift the constraint so it can always drive out. Amphibious vehicles, for which
            // water is passable, fall through and find nothing to slide on — they move freely.
            if (!world.IsPassable(pos, _capabilities)) return vel;

            // Build an outward normal from whichever sides we're driving into are impassable to THIS
            // vehicle. Routed through IsPassable(pos, caps) so the check is tier-aware (deep water blocks
            // ground vehicles, shallow does not, the APC crosses both) and reusable by Stage 11 boats.
            // Obstacles are handled by the composite collider, which keeps the hull beyond probe range.
            Vector2 normal = Vector2.zero;
            if (vel.x > 0.001f && !world.IsPassable(pos + new Vector2(_probeDistance, 0f), _capabilities)) normal.x -= 1f;
            else if (vel.x < -0.001f && !world.IsPassable(pos + new Vector2(-_probeDistance, 0f), _capabilities)) normal.x += 1f;

            if (vel.y > 0.001f && !world.IsPassable(pos + new Vector2(0f, _probeDistance), _capabilities)) normal.y -= 1f;
            else if (vel.y < -0.001f && !world.IsPassable(pos + new Vector2(0f, -_probeDistance), _capabilities)) normal.y += 1f;

            if (normal != Vector2.zero)
            {
                normal.Normalize();
                float into = Vector2.Dot(vel, normal);
                if (into < 0f) vel -= into * normal; // strip only the inward (into-water) component
            }
            return vel;
        }
    }
}
