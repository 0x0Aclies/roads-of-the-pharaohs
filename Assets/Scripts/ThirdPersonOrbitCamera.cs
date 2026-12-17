using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Collision-aware third-person orbit camera with smooth transitions across walking, ox-cart, and Nile boat modes.
    /// </summary>
    public sealed class ThirdPersonOrbitCamera : MonoBehaviour
    {
        [SerializeField] private LayerMask _collisionMask = ~0;

        private Camera _cam;
        private Transform _target;
        private TransportMode _mode = TransportMode.OnFoot;
        private float _yaw = 45f;
        private float _pitch = 22f;
        private float _currentDist = 6.2f;
        private Vector3 _smoothedPivot;
        private bool _initializedPivot;

        public float Sensitivity { get; set; } = 1.0f;
        public bool InvertY { get; set; }
        public bool ShowcaseOrbitMode { get; set; }
        public float YawDegrees => _yaw;

        public void Configure(Camera cam, Transform initialTarget, float initialYaw = 45f)
        {
            _cam = cam;
            _target = initialTarget;
            _yaw = initialYaw;
            _pitch = 22f;
            if (_target != null)
            {
                _smoothedPivot = _target.position + Vector3.up * 1.6f;
                _initializedPivot = true;
            }
        }

        public void SetTarget(Transform target, TransportMode mode)
        {
            _target = target;
            _mode = mode;
        }

        public void AddLookInput(Vector2 delta)
        {
            if (ShowcaseOrbitMode || delta.sqrMagnitude < 0.0001f) return;
            float sens = Mathf.Clamp(Sensitivity, 0.35f, 2.5f);
            float ySign = InvertY ? -1f : 1f;
            _yaw = Mathf.Repeat(_yaw + delta.x * sens, 360f);
            float minPitch = _mode == TransportMode.OnFoot ? 8f : 12f;
            float maxPitch = _mode == TransportMode.SailingBoat ? 58f : 52f;
            _pitch = Mathf.Clamp(_pitch - (delta.y * ySign * sens), minPitch, maxPitch);
        }

        private void LateUpdate()
        {
            if (_cam == null || _target == null) return;

            float dt = UnityEngine.Time.deltaTime;
            if (ShowcaseOrbitMode)
            {
                _yaw = Mathf.Repeat(_yaw + 9.5f * dt, 360f);
                _pitch = Mathf.Lerp(_pitch, 20f, 1f - Mathf.Exp(-3f * dt));
            }

            float desiredDist = _mode switch
            {
                TransportMode.DrivingCart => 9.8f,
                TransportMode.SailingBoat => 16.0f,
                _ => 6.4f
            };
            float pivotHeight = _mode switch
            {
                TransportMode.DrivingCart => 2.3f,
                TransportMode.SailingBoat => 3.3f,
                _ => 1.65f
            };
            float desiredFov = _mode switch
            {
                TransportMode.DrivingCart => 62f,
                TransportMode.SailingBoat => 65f,
                _ => 58f
            };
            float followSpeed = _mode == TransportMode.SailingBoat ? 6f : (_mode == TransportMode.DrivingCart ? 8.5f : 12f);

            Vector3 targetPivot = _target.position + Vector3.up * pivotHeight;
            if (!_initializedPivot)
            {
                _smoothedPivot = targetPivot;
                _initializedPivot = true;
            }
            else
            {
                _smoothedPivot = Vector3.Lerp(_smoothedPivot, targetPivot, 1f - Mathf.Exp(-followSpeed * dt));
            }

            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, desiredFov, 1f - Mathf.Exp(-6f * dt));

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredDir = rot * Vector3.back;

            float resolvedDist = desiredDist;
            if (Physics.SphereCast(_smoothedPivot, 0.32f, desiredDir, out RaycastHit hit, desiredDist, _collisionMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(_target))
                {
                    resolvedDist = Mathf.Clamp(hit.distance - 0.25f, 1.8f, desiredDist);
                }
            }

            _currentDist = Mathf.Lerp(_currentDist, resolvedDist, 1f - Mathf.Exp(-14f * dt));
            Vector3 camPos = _smoothedPivot + desiredDir * _currentDist;

            float floorY = NileWorldBuilder.SampleGroundHeight(camPos.x, camPos.z);
            float minCamY = Mathf.Max(floorY, NileWorldBuilder.WaterSurfaceY) + 0.65f;
            if (camPos.y < minCamY) camPos.y = minCamY;

            _cam.transform.position = camPos;
            _cam.transform.LookAt(_smoothedPivot);
        }
    }
}
