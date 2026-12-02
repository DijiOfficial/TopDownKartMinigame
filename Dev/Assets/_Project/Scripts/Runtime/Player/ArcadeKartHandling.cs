using UnityEngine;

namespace Battlekart
{
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeKartHandling : MonoBehaviour
    {
        private const float KmhToMs = 1.0f / 3.6f;

        [Header("Acceleration")]
        [SerializeField] private float _acceleration = 14.0f;
        [SerializeField] private float _reverseAcceleration = 8.0f;
        [SerializeField] private float _brakeDeceleration = 25.0f;

        [Header("Grip")]
        [SerializeField] private float _grip = 10.0f;
        [SerializeField] private float _handbrakeGrip = 2.5f;

        [Header("Steering")]
        [SerializeField] private float _turnRate = 150.0f;
        [SerializeField] private float _handbrakeTurnMultiplier = 1.4f;
        [SerializeField] private float _speedForFullTurn = 6.0f;
        [SerializeField] private float _turnResponse = 12.0f;
        [SerializeField, Range(0.0f, 0.5f)] private float _steerDeadzone = 0.1f;

        [Header("Stability")]
        [SerializeField] private float _downforce = 10.0f;
        [SerializeField] private float _tiltDamping = 6.0f;

        private Rigidbody _body;
        private IKartDrive _drive;
        private KartItems _items;
        private WheelCollider[] _wheels;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _wheels = GetComponentsInChildren<WheelCollider>();
            TryGetComponent(out _items);

            if (TryGetComponent(out _drive) == false)
            {
                Debug.LogWarning($"{name} has no IKartDrive (e.g. PrometeoCarController). Arcade handling is off.", this);
                enabled = false;
            }
        }

        private void FixedUpdate()
        {
            if (_body.isKinematic || IsGrounded() == false)
            {
                return;
            }

            float deltaTime = Time.fixedDeltaTime;
            ICarInputSource input = _drive.ActiveInputSource;
            bool isStunned = _items != null && _items.IsStunned;
            bool hasControl = input is not null && isStunned == false;
            bool isHandbrake = hasControl && input.Handbrake;

            _body.AddForce(-transform.up * _downforce, ForceMode.Acceleration);
            ApplyGrip(isHandbrake, deltaTime);

            Vector3 forward = FlatForward();
            float forwardSpeed = Vector3.Dot(_body.linearVelocity, forward);

            if (hasControl)
            {
                ApplyThrottle(input, forward, forwardSpeed, deltaTime);
            }

            float steer = hasControl ? input.Steer : 0.0f;
            ApplySteering(steer, isHandbrake, forwardSpeed, deltaTime);
        }

        private void ApplyGrip(bool isHandbrake, float deltaTime)
        {
            Vector3 right = transform.right;
            right.y = 0.0f;
            right.Normalize();

            float lateralSpeed = Vector3.Dot(_body.linearVelocity, right);
            float grip = isHandbrake ? _handbrakeGrip : _grip;
            float removed = lateralSpeed * (1.0f - Mathf.Exp(-grip * deltaTime));
            _body.AddForce(-right * removed, ForceMode.VelocityChange);
        }

        private void ApplyThrottle(ICarInputSource input, Vector3 forward, float forwardSpeed, float deltaTime)
        {
            if (input.Accelerate && forwardSpeed > -0.5f)
            {
                float topSpeed = _drive.TopSpeedKmh * KmhToMs;
                if (topSpeed <= 0.0f)
                {
                    return;
                }

                float push = _acceleration * Mathf.Clamp01(1.0f - forwardSpeed / topSpeed);
                _body.AddForce(forward * push, ForceMode.Acceleration);
                return;
            }

            if (input.Brake == false)
            {
                return;
            }

            if (forwardSpeed > 0.5f)
            {
                float braking = Mathf.Min(_brakeDeceleration, forwardSpeed / deltaTime);
                _body.AddForce(-forward * braking, ForceMode.Acceleration);
                return;
            }

            float reverseTopSpeed = _drive.ReverseTopSpeedKmh * KmhToMs;
            float reversePush = _reverseAcceleration * Mathf.Clamp01(1.0f + forwardSpeed / reverseTopSpeed);
            _body.AddForce(-forward * reversePush, ForceMode.Acceleration);
        }

        private void ApplySteering(float steer, bool isHandbrake, float forwardSpeed, float deltaTime)
        {
            if (Mathf.Abs(steer) < _steerDeadzone)
            {
                steer = 0.0f;
            }

            float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / _speedForFullTurn);
            float direction = forwardSpeed < -0.5f ? -1.0f : 1.0f;
            float turnMultiplier = isHandbrake ? _handbrakeTurnMultiplier : 1.0f;
            float targetYaw = steer * _turnRate * Mathf.Deg2Rad * speedFactor * direction * turnMultiplier;

            Vector3 localAngular = transform.InverseTransformDirection(_body.angularVelocity);
            float tiltBlend = Mathf.Exp(-_tiltDamping * deltaTime);
            localAngular.x *= tiltBlend;
            localAngular.z *= tiltBlend;
            localAngular.y = Mathf.Lerp(localAngular.y, targetYaw, 1.0f - Mathf.Exp(-_turnResponse * deltaTime));
            _body.angularVelocity = transform.TransformDirection(localAngular);
        }

        private bool IsGrounded()
        {
            foreach (WheelCollider wheel in _wheels)
            {
                if (wheel.isGrounded)
                {
                    return true;
                }
            }

            return false;
        }

        private Vector3 FlatForward()
        {
            Vector3 forward = transform.forward;
            forward.y = 0.0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        }
    }
}
