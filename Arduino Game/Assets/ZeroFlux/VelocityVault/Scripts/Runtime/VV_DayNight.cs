// Velocity Vault - ZeroFlux Games
// Switches the demo scene between day and night by enabling light groups.
// Works in Built-in, URP and HDRP (it only toggles Light components; ambient changes apply to Built-in/URP).
using UnityEngine;

namespace ZeroFlux.VelocityVault
{
    [AddComponentMenu("ZeroFlux/Velocity Vault/Day Night")]
    public class VV_DayNight : MonoBehaviour
    {
        public bool night = false;
        public Light sun;
        public Light moon;
        [Tooltip("Lights that are only on at night (street lamps, canopy).")]
        public Light[] nightOnly = new Light[0];

        public Color daySky = new Color(0.62f, 0.70f, 0.80f);
        public Color dayEquator = new Color(0.50f, 0.50f, 0.48f);
        public Color dayGround = new Color(0.25f, 0.24f, 0.22f);
        public Color nightSky = new Color(0.05f, 0.07f, 0.12f);
        public Color nightEquator = new Color(0.04f, 0.045f, 0.06f);
        public Color nightGround = new Color(0.02f, 0.02f, 0.025f);
        public bool controlAmbient = true;

        void OnEnable() { Apply(); }

        public void Toggle() { night = !night; Apply(); }

        public void Apply()
        {
            if (sun != null) sun.enabled = !night;
            if (moon != null) moon.enabled = night;
            if (nightOnly != null)
                foreach (var l in nightOnly) if (l != null) l.enabled = night;
            if (controlAmbient)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = night ? nightSky : daySky;
                RenderSettings.ambientEquatorColor = night ? nightEquator : dayEquator;
                RenderSettings.ambientGroundColor = night ? nightGround : dayGround;
                RenderSettings.sun = night ? moon : sun;
            }
        }
    }
}
