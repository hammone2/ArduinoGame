// Velocity Vault - ZeroFlux Games
// Demo camera: preset shots (1-6 / C), free fly (hold right mouse + WASD/QE, Shift = fast, wheel = speed).
using UnityEngine;

namespace ZeroFlux.VelocityVault
{
    [System.Serializable]
    public struct VV_CameraPreset
    {
        public string name;
        public Vector3 position;
        public Quaternion rotation;
        public float fieldOfView;
    }

    [AddComponentMenu("ZeroFlux/Velocity Vault/Demo Camera")]
    [RequireComponent(typeof(Camera))]
    public class VV_DemoCamera : MonoBehaviour
    {
        public VV_CameraPreset[] presets = new VV_CameraPreset[0];
        public float transitionTime = 1.2f;
        public float moveSpeed = 8f;
        public float lookSensitivity = 2.5f;
        public bool showHelp = true;
        [Tooltip("Optional day/night switcher toggled with N.")]
        public VV_DayNight dayNight;

        Camera cam;
        int current = -1;
        float t = 1f;
        Vector3 fromPos; Quaternion fromRot; float fromFov;
        float yaw, pitch;

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (presets.Length > 0) Jump(0, true);
            SyncAngles();
        }

        void SyncAngles()
        {
            var e = transform.rotation.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        public void Jump(int index, bool instant = false)
        {
            if (presets.Length == 0) return;
            current = ((index % presets.Length) + presets.Length) % presets.Length;
            fromPos = transform.position; fromRot = transform.rotation; fromFov = cam.fieldOfView;
            t = instant ? 1f : 0f;
            if (instant) Apply(1f);
        }

        void Apply(float k)
        {
            var p = presets[current];
            float s = Mathf.SmoothStep(0f, 1f, k);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPos, p.position, s), Quaternion.Slerp(fromRot, p.rotation, s));
            if (p.fieldOfView > 1f) cam.fieldOfView = Mathf.Lerp(fromFov, p.fieldOfView, s);
        }

        void Update()
        {
            for (int i = 0; i < 6; i++)
                if (VV_Input.Down(VVKey.Alpha1 + i) && i < presets.Length) Jump(i);
            if (VV_Input.Down(VVKey.C)) Jump(current + 1);
            if (VV_Input.Down(VVKey.H)) showHelp = !showHelp;
            if (VV_Input.Down(VVKey.N) && dayNight != null) dayNight.Toggle();

            if (t < 1f && current >= 0)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.01f, transitionTime));
                Apply(t);
                if (t >= 1f) SyncAngles();
                return;
            }

            if (VV_Input.MouseHeld(1))
            {
                Vector2 d = VV_Input.MouseDelta();
                yaw += d.x * lookSensitivity;
                pitch = Mathf.Clamp(pitch - d.y * lookSensitivity, -85f, 85f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

                moveSpeed = Mathf.Clamp(moveSpeed * (1f + VV_Input.Scroll() * 0.1f), 1f, 60f);
                Vector3 move = new Vector3(VV_Input.Axis(VVKey.A, VVKey.D, VVKey.Left, VVKey.Right),
                                           VV_Input.Axis(VVKey.Q, VVKey.E, VVKey.Q, VVKey.E),
                                           VV_Input.Axis(VVKey.S, VVKey.W, VVKey.Down, VVKey.Up));
                float speed = moveSpeed * (VV_Input.Held(VVKey.LeftShift) ? 3f : 1f);
                transform.position += transform.TransformDirection(move) * speed * Time.deltaTime;
            }
        }

        void OnGUI()
        {
            if (!showHelp) return;
            string shot = current >= 0 && current < presets.Length ? presets[current].name : "Free";
            GUI.Box(new Rect(10, 10, 330, 112),
                "VELOCITY VAULT  -  " + shot + "\n" +
                "1-6 / C : camera shots\n" +
                "Hold Right Mouse + WASD / QE : fly (Shift = fast)\n" +
                "Mouse wheel (while flying) : fly speed\n" +
                "N : day / night      H : hide this help");
        }
    }
}
