// Velocity Vault - ZeroFlux Games
using UnityEngine;

namespace ZeroFlux.VelocityVault
{
    /// <summary>Rotates the object (and any car parented to it) around its up axis.</summary>
    [AddComponentMenu("ZeroFlux/Velocity Vault/Turntable")]
    public class VV_Turntable : MonoBehaviour
    {
        [Tooltip("Degrees per second. Negative values spin the other way.")]
        public float degreesPerSecond = 12f;
        public bool spin = true;

        void Update()
        {
            if (spin) transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
        }
    }
}
