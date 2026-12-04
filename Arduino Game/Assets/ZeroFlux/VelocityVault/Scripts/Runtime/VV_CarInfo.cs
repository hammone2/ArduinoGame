// Velocity Vault - ZeroFlux Games
using UnityEngine;

namespace ZeroFlux.VelocityVault
{
    /// <summary>Metadata for a Velocity Vault car prefab (filled in by the setup tool).</summary>
    [AddComponentMenu("ZeroFlux/Velocity Vault/Car Info")]
    public class VV_CarInfo : MonoBehaviour
    {
        public string carId;
        public string displayName;
        public string carClass;
        public float lengthMeters;
        public float widthMeters;
        public float heightMeters;
        public int triangles;
    }
}
