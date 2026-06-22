/// <summary>
/// Tiny visual-only helper on an entity's drop-shadow child (Stage 8). At Start it shows/hides the shadow
/// sprite to match <see cref="DepthRenderer.DepthEnabled"/>, so the Stage 8 "revert to flat" path also
/// removes shadows and the scene returns to the exact pre-Stage-8 look. No simulation involvement.
/// </summary>
using UnityEngine;

namespace TankSandbox.World
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class EntityShadow : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;

        private void Awake()
        {
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
        }

        // Start (not Awake) so DepthRenderer.Awake has set the flag first.
        private void Start()
        {
            if (_renderer != null) _renderer.enabled = DepthRenderer.DepthEnabled;
        }
    }
}
