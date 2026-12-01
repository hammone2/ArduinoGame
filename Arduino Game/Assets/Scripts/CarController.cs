using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public class CarController : MonoBehaviour
{
    public enum Axel
    {
        Front,
        Rear
    }

    [Serializable]
    public struct Wheel
    {
        public GameObject wheelModel;
        public WheelCollider wheelCollider;
        public GameObject wheelEffectObj;
        public ParticleSystem smokeParticle;
        public Axel axel;
    }

    private InputSystem_Actions inputActions;

    public float maxAcceleration = 30.0f;
    public float brakeAcceleration = 50.0f;

    public float turnSensitivity = 1.0f;
    public float maxSteerAngle = 30.0f;

    [Header("Five-Directional Angles")]
    [Tooltip("Only the physical right sensor is active.")]
    [SerializeField]
    private float rightSensorSteerAngle = -30.0f;

    [Tooltip("The physical right and center sensors are active.")]
    [SerializeField]
    private float rightAndCenterSteerAngle = -15.0f;

    [Tooltip("Only the center sensor is active.")]
    [SerializeField]
    private float centerSensorSteerAngle = 0.0f;

    [Tooltip("The center and physical left sensors are active.")]
    [SerializeField]
    private float centerAndLeftSteerAngle = 15.0f;

    [Tooltip("Only the physical left sensor is active.")]
    [SerializeField]
    private float leftSensorSteerAngle = 30.0f;

    public Vector3 _centerOfMass;

    public List<Wheel> wheels;

    float moveInput;
    float steerInput;

    private Rigidbody carRb;

    public bool arduinoInputEnabled = false;
    private ArduinoInput arduinoInput;
    private float previousSteerAngle;

    private readonly List<Quaternion>
        wheelRotationOffsets =
        new List<Quaternion>();

    private void Awake()
    {
        inputActions =
            new InputSystem_Actions();

        inputActions.Enable();

        arduinoInput =
            GetComponent<ArduinoInput>();

        arduinoInputEnabled =
            arduinoInput != null;
    }

    void Start()
    {
        carRb =
            GetComponent<Rigidbody>();

        carRb.centerOfMass =
            _centerOfMass;

        wheelRotationOffsets.Clear();

        foreach (var wheel in wheels)
        {
            Vector3 position;
            Quaternion colliderRotation;

            wheel.wheelCollider.GetWorldPose(
                out position,
                out colliderRotation);

            Quaternion rotationOffset =
                Quaternion.Inverse(
                    colliderRotation) *
                wheel.wheelModel.transform.rotation;

            wheelRotationOffsets.Add(
                rotationOffset);
        }
    }

    void Update()
    {
        GetInputs();
        AnimateWheels();
    }

    void LateUpdate()
    {
        Move();
        Steer();
        Brake();
    }

    void GetInputs()
    {
        if (arduinoInput != null &&
            Input.GetKeyDown(KeyCode.T))
        {
            arduinoInputEnabled =
                !arduinoInputEnabled;

            Debug.Log(
                $"Arduino input " +
                $"{(arduinoInputEnabled ? "enabled" : "disabled")}");
        }

        if (!arduinoInputEnabled)
        {
            Vector2 input =
                inputActions.Player.Move.ReadValue<Vector2>();

            moveInput =
                input.y;

            steerInput =
                input.x;

            return;
        }

        moveInput =
            arduinoInput.Speed;

        Debug.Log(
            $"Arduino Input - Speed: " +
            $"{arduinoInput.Speed}, " +
            $"Steering: " +
            $"{arduinoInput.Steering}");
    }

    void Move()
    {
        foreach (var wheel in wheels)
        {
            wheel.wheelCollider.motorTorque =
                moveInput *
                600 *
                maxAcceleration *
                Time.deltaTime;
        }
    }

    void Steer()
    {
        float targetSteerAngle;

        if (arduinoInputEnabled &&
            arduinoInput != null)
        {
            targetSteerAngle =
                GetFiveDirectionalSteerAngle();
        }
        else
        {
            targetSteerAngle =
                steerInput *
                turnSensitivity *
                maxSteerAngle;
        }

        foreach (var wheel in wheels)
        {
            if (wheel.axel == Axel.Front)
            {
                wheel.wheelCollider.steerAngle =
                    Mathf.Lerp(
                        wheel.wheelCollider.steerAngle,
                        targetSteerAngle,
                        10f *
                        Time.deltaTime);
            }
        }
    }

    private float GetFiveDirectionalSteerAngle()
    {
        bool rightActive =
            arduinoInput.RightSensorTriggered;

        bool centerActive =
            arduinoInput.CenterSensorTriggered;

        bool leftActive =
            arduinoInput.LeftSensorTriggered;

        if (rightActive &&
            centerActive &&
            !leftActive)
        {
            previousSteerAngle =
                rightAndCenterSteerAngle *
                turnSensitivity;

            return previousSteerAngle;
        }

        if (centerActive &&
            leftActive &&
            !rightActive)
        {
            previousSteerAngle =
                centerAndLeftSteerAngle *
                turnSensitivity;

            return previousSteerAngle;
        }

        if (rightActive &&
            !centerActive &&
            !leftActive)
        {
            previousSteerAngle =
                rightSensorSteerAngle *
                turnSensitivity;

            return previousSteerAngle;
        }

        if (leftActive &&
            !rightActive &&
            !centerActive)
        {
            previousSteerAngle =
                leftSensorSteerAngle *
                turnSensitivity;

            return previousSteerAngle;
        }

        if (centerActive &&
            !rightActive &&
            !leftActive)
        {
            previousSteerAngle =
                centerSensorSteerAngle *
                turnSensitivity;

            return previousSteerAngle;
        }

        // Keep the previous angle when there is no valid sensor combination.
        return previousSteerAngle;
    }

    void Brake()
    {
        if (inputActions.Player.Jump.IsPressed() ||
            moveInput == 0)
        {
            foreach (var wheel in wheels)
            {
                wheel.wheelCollider.brakeTorque =
                    60000 *
                    brakeAcceleration *
                    Time.deltaTime;
            }
        }
        else
        {
            foreach (var wheel in wheels)
            {
                wheel.wheelCollider.brakeTorque = 0;
            }
        }
    }

    void AnimateWheels()
    {
        for (int i = 0;
             i < wheels.Count;
             i++)
        {
            var wheel =
                wheels[i];

            Vector3 position;
            Quaternion rotation;

            wheel.wheelCollider.GetWorldPose(
                out position,
                out rotation);

            wheel.wheelModel.transform.position =
                position;

            wheel.wheelModel.transform.rotation =
                rotation *
                wheelRotationOffsets[i];
        }
    }

    void WheelEffects()
    {
        foreach (var wheel in wheels)
        {
            var dirtParticleMainSettings =
                wheel.smokeParticle.main;

            if (inputActions.Player.Jump
                    .WasPressedThisFrame() &&
                wheel.axel == Axel.Rear &&
                wheel.wheelCollider.isGrounded &&
                carRb.linearVelocity.magnitude >= 10.0f)
            {
                wheel.wheelEffectObj
                    .GetComponentInChildren<TrailRenderer>()
                    .emitting = true;

                wheel.smokeParticle.Emit(1);
            }
            else
            {
                wheel.wheelEffectObj
                    .GetComponentInChildren<TrailRenderer>()
                    .emitting = false;
            }
        }
    }

    private void OnDestroy()
    {
        inputActions.Disable();
    }
}