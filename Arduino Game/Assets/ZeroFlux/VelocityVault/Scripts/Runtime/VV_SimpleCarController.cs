// Velocity Vault - ZeroFlux Games
// Drop-in arcade controller for any Velocity Vault car prefab.
// It finds the *_Wheel_FL/FR/RL/RR and *_Caliper_* children and builds WheelColliders at runtime,
// so the car prefabs stay clean static props until you add this component.
using UnityEngine;

namespace ZeroFlux.VelocityVault
{
    [AddComponentMenu("ZeroFlux/Velocity Vault/Simple Car Controller")]
    [DisallowMultipleComponent]
    public class VV_SimpleCarController : MonoBehaviour
    {
        public float mass = 1500f;
        public float motorTorque = 2200f;
        public float brakeTorque = 4000f;
        public float maxSteerAngle = 30f;
        public float suspensionDistance = 0.12f;
        public bool rearWheelDrive = true;
        public bool frontWheelDrive = false;
        [Tooltip("Read keyboard input (WASD / arrows, Space = handbrake). Turn off to drive it from your own code via SetInput.")]
        public bool useKeyboard = true;

        static readonly string[] Ids = { "FL", "FR", "RL", "RR" };

        Rigidbody body;
        WheelCollider[] colliders = new WheelCollider[4];
        Transform[] wheels = new Transform[4];
        Transform[] calipers = new Transform[4];
        Quaternion[] wheelOffset = new Quaternion[4];
        Quaternion[] caliperOffset = new Quaternion[4];
        float throttle, steer;
        bool handbrake;

        public float SpeedKmh
        {
            get
            {
                if (body == null) return 0f;
#if UNITY_6000_0_OR_NEWER
                return body.linearVelocity.magnitude * 3.6f;
#else
                return body.velocity.magnitude * 3.6f;
#endif
            }
        }

        public void SetInput(float throttleInput, float steerInput, bool handbrakeInput)
        {
            throttle = Mathf.Clamp(throttleInput, -1f, 1f);
            steer = Mathf.Clamp(steerInput, -1f, 1f);
            handbrake = handbrakeInput;
        }

        static Transform FindSuffix(Transform root, string suffix)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(suffix)) return t;
            return null;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.isKinematic = false;

            var holder = new GameObject("VV_WheelColliders").transform;
            holder.SetParent(transform, false);

            float lowest = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                wheels[i] = FindSuffix(transform, "_Wheel_" + Ids[i]);
                calipers[i] = FindSuffix(transform, "_Caliper_" + Ids[i]);
                if (wheels[i] == null)
                {
                    Debug.LogWarning("[Velocity Vault] Wheel " + Ids[i] + " not found under " + name + ". Controller disabled.", this);
                    enabled = false;
                    return;
                }
                float radius = 0.34f;
                var r = wheels[i].GetComponent<Renderer>();
                if (r != null) radius = r.bounds.extents.y;
                lowest = Mathf.Min(lowest, transform.InverseTransformPoint(wheels[i].position).y);

                var go = new GameObject("WC_" + Ids[i]);
                go.transform.SetParent(holder, false);
                go.transform.position = wheels[i].position + transform.up * (suspensionDistance * 0.5f);
                go.transform.rotation = transform.rotation;
                var wc = go.AddComponent<WheelCollider>();
                wc.radius = radius;
                wc.mass = 20f;
                wc.suspensionDistance = suspensionDistance;
                var spring = wc.suspensionSpring;
                spring.spring = 35000f;
                spring.damper = 4500f;
                spring.targetPosition = 0.5f;
                wc.suspensionSpring = spring;
                colliders[i] = wc;

                wheelOffset[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;
                if (calipers[i] != null) caliperOffset[i] = Quaternion.Inverse(transform.rotation) * calipers[i].rotation;
            }
            body.centerOfMass = new Vector3(0f, lowest + 0.15f, 0f);
        }

        void Update()
        {
            if (useKeyboard)
            {
                throttle = VV_Input.Axis(VVKey.S, VVKey.W, VVKey.Down, VVKey.Up);
                steer = VV_Input.Axis(VVKey.A, VVKey.D, VVKey.Left, VVKey.Right);
                handbrake = VV_Input.Held(VVKey.Space);
            }

            for (int i = 0; i < 4; i++)
            {
                if (colliders[i] == null) continue;
                Vector3 p; Quaternion q;
                colliders[i].GetWorldPose(out p, out q);
                wheels[i].SetPositionAndRotation(p, q * wheelOffset[i]);
                if (calipers[i] != null)
                {
                    var steerRot = Quaternion.AngleAxis(colliders[i].steerAngle, transform.up);
                    calipers[i].SetPositionAndRotation(p, steerRot * transform.rotation * caliperOffset[i]);
                }
            }
        }

        void FixedUpdate()
        {
            if (colliders[0] == null) return;
            float forwardSpeed = Vector3.Dot(
#if UNITY_6000_0_OR_NEWER
                body.linearVelocity,
#else
                body.velocity,
#endif
                transform.forward);

            bool braking = (throttle < -0.01f && forwardSpeed > 1f) || (throttle > 0.01f && forwardSpeed < -1f);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                var wc = colliders[i];
                if (front) wc.steerAngle = steer * maxSteerAngle;
                bool driven = front ? frontWheelDrive : rearWheelDrive;
                wc.motorTorque = (driven && !braking) ? throttle * motorTorque : 0f;
                float b = braking ? brakeTorque : 0f;
                if (handbrake && !front) b = brakeTorque * 2f;
                wc.brakeTorque = b;
            }
        }
    }
}
