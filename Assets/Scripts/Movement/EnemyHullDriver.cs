/// <summary>
/// Drives an enemy hull toward a destination using the same physics approach as the player's
/// TankHullController (Rigidbody2D, terrain-scaled thrust, traction, IsPassable blocking) but steered
/// by an AI target instead of input. Steering is direct (rotate toward target + thrust) with a simple
/// IsPassable side-probe for basic obstacle avoidance.
/// TODO (Stage N): replace direct steering with A* / flow-field pathfinding for real navigation.
/// </summary>
using UnityEngine;
using TankSandbox.Entities;
using TankSandbox.World;
using TankSandbox.Utilities;

namespace TankSandbox.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyHullDriver : MonoBehaviour
    {
        [SerializeField] private TankStats _stats;
        [SerializeField] private TerrainEffector _terrain;
        [SerializeField] private Rigidbody2D _rb;

        [SerializeField] private float _probeDistance = 0.7f;
        [Tooltip("Stop thrusting once within this distance of the destination.")]
        [SerializeField] private float _arriveRadius = 0.6f;

        private Vector2 _destination;
        private bool _hasDestination;

        public bool HasArrived { get; private set; }

        private void Awake()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            if (_terrain == null) _terrain = GetComponent<TerrainEffector>();

            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.linearDamping = 0f;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        /// <summary>Command the hull to steer toward a world position.</summary>
        public void NavigateTo(Vector2 destination)
        {
            _destination = destination;
            _hasDestination = true;
        }

        /// <summary>Stop and coast to a halt.</summary>
        public void Stop() => _hasDestination = false;

        private void FixedUpdate()
        {
            if (_stats == null) return;

            float dt = Time.fixedDeltaTime;
            float speedMult    = _terrain != null ? _terrain.SpeedMult : 1f;
            float accelMult    = _terrain != null ? _terrain.AccelMult : 1f;
            float turnMult     = _terrain != null ? _terrain.TurnMult : 1f;
            float tractionMult = _terrain != null ? _terrain.TractionMult : 1f;

            float throttle = 0f;

            if (_hasDestination)
            {
                Vector2 pos = _rb.position;
                Vector2 toTarget = _destination - pos;
                float dist = toTarget.magnitude;
                HasArrived = dist <= _arriveRadius;

                if (!HasArrived)
                {
                    Vector2 steerDir = AvoidObstacles(pos, toTarget.normalized);

                    // Rotate the hull toward the desired heading.
                    float desiredAngle = Mathf.Atan2(steerDir.y, steerDir.x) * Mathf.Rad2Deg - 90f;
                    float nextAngle = Mathf.MoveTowardsAngle(
                        _rb.rotation, desiredAngle, _stats.hullTurnRate * turnMult * dt);
                    _rb.MoveRotation(nextAngle);

                    // Thrust only when roughly facing the target (avoids wide circling).
                    Vector2 facing = _rb.transform.up;
                    float alignment = Vector2.Dot(facing, steerDir);
                    throttle = Mathf.Clamp01(alignment);
                }
            }
            else
            {
                HasArrived = false;
            }

            // Shared thrust + traction + impassability model (mirrors TankHullController).
            Vector2 hullFacing = _rb.transform.up;
            float targetSpeed = throttle * _stats.maxMoveSpeed * speedMult;

            float forwardSpeed = Vector2.Dot(_rb.linearVelocity, hullFacing);
            float newForwardSpeed = Mathf.MoveTowards(forwardSpeed, targetSpeed, _stats.acceleration * accelMult * dt);
            Vector2 alignedVel = hullFacing * newForwardSpeed;

            float tractionRate = Mathf.Clamp01(_stats.baseTraction * tractionMult * dt);
            Vector2 newVel = Vector2.Lerp(_rb.linearVelocity, alignedVel, tractionRate);
            newVel = BlockImpassable(newVel);

            _rb.linearVelocity = newVel;
        }

        /// <summary>If the direct path forward is blocked, nudge the heading to an open side.</summary>
        private Vector2 AvoidObstacles(Vector2 pos, Vector2 desired)
        {
            var world = WorldManager.Instance;
            if (world == null) return desired;

            Vector2 ahead = pos + desired * _probeDistance * 1.5f;
            if (world.IsPassable(ahead)) return desired;

            Vector2 left = desired.Rotate(45f);
            Vector2 right = desired.Rotate(-45f);
            bool leftOpen = world.IsPassable(pos + left * _probeDistance * 1.5f);
            bool rightOpen = world.IsPassable(pos + right * _probeDistance * 1.5f);

            if (leftOpen) return left;
            if (rightOpen) return right;
            return desired.Rotate(90f); // fully boxed in — turn hard
        }

        private Vector2 BlockImpassable(Vector2 vel)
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
