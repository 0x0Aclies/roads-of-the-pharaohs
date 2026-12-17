using System.Collections.Generic;
using UnityEngine;

namespace RoadsOfThePharaohs
{
    public interface IRoadInteractable
    {
        string GetPrompt(PlayerCharacterController player, TransportMode activeMode);
        bool CanInteract(PlayerCharacterController player, TransportMode activeMode);
        void Interact();
        Vector3 WorldPosition { get; }
        float InteractRadius { get; }
    }

    /// <summary>
    /// Third-person character controller with camera-relative movement, water blocking,
    /// seated vehicle attachment using HumanArmature|Man_Sitting, and safe multi-point dismounting.
    /// </summary>
    public sealed class PlayerCharacterController : MonoBehaviour
    {
        private CharacterController _cc;
        private Animator _animator;
        private ThirdPersonOrbitCamera _cam;
        private Transform _worldParent;
        private Transform _activeSeat;
        private float _verticalVelocity;
        private bool _isMounted;
        private bool _hasIsSeatedParam;

        private readonly List<IRoadInteractable> _interactables = new List<IRoadInteractable>();

        public float WalkSpeed = 5.6f;
        public float RunSpeed = 9.2f;
        public bool IsMounted => _isMounted;
        public IRoadInteractable NearestInteractable { get; private set; }

        public void Initialize(GameObject visualRoot, CharacterController cc, ThirdPersonOrbitCamera cam, Transform worldParent = null)
        {
            _cc = cc;
            _cam = cam;
            _worldParent = worldParent != null ? worldParent : transform.parent;
            _animator = visualRoot != null ? visualRoot.GetComponentInChildren<Animator>() : null;

            _hasIsSeatedParam = false;
            if (_animator != null)
            {
                foreach (var p in _animator.parameters)
                {
                    if (p.name == "IsSeated")
                    {
                        _hasIsSeatedParam = true;
                        break;
                    }
                }
            }

            if (_cc != null)
            {
                _cc.stepOffset = 0.45f;
                _cc.slopeLimit = 48f;
            }
        }

        public void RegisterInteractable(IRoadInteractable item)
        {
            if (item != null && !_interactables.Contains(item))
            {
                _interactables.Add(item);
            }
        }

        public void MountToSeat(Transform seatAnchor, Transform detachParent = null)
        {
            if (detachParent != null) _worldParent = detachParent;
            if (_worldParent == null && transform.parent != null) _worldParent = transform.parent;

            _isMounted = true;
            _activeSeat = seatAnchor;
            _verticalVelocity = 0f;
            NearestInteractable = null;

            if (_cc != null) _cc.enabled = false;

            if (seatAnchor != null)
            {
                transform.SetParent(seatAnchor, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;

                Vector3 parentLossy = seatAnchor.lossyScale;
                transform.localScale = new Vector3(
                    Mathf.Abs(parentLossy.x) > 0.001f ? 1f / parentLossy.x : 1f,
                    Mathf.Abs(parentLossy.y) > 0.001f ? 1f / parentLossy.y : 1f,
                    Mathf.Abs(parentLossy.z) > 0.001f ? 1f / parentLossy.z : 1f);
            }

            ApplySeatedState(true);
        }

        public void DismountSafely(Vector3[] candidateWorldPositions, float yawDegrees)
        {
            _isMounted = false;
            _activeSeat = null;

            if (_cc != null) _cc.enabled = false;
            if (_worldParent != null)
            {
                transform.SetParent(_worldParent, true);
            }
            transform.localScale = Vector3.one;

            Vector3 safe = PickSafeDismountPoint(candidateWorldPositions);
            transform.position = safe;
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            _verticalVelocity = -2f;

            ApplySeatedState(false);
            if (_cc != null) _cc.enabled = true;
        }

        private void LateUpdate()
        {
            // Keep player firmly locked to vehicle seat even during slope pitch or water wave bob
            if (!_isMounted || _activeSeat == null) return;
            if (transform.parent != _activeSeat) transform.SetParent(_activeSeat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        public void StepOnFoot(Vector2 moveAxis, bool runHeld)
        {
            if (_isMounted || _cc == null || !_cc.enabled) return;

            Transform camTf = _cam != null ? Camera.main?.transform : null;
            Vector3 fwd = camTf != null ? camTf.forward : Vector3.forward;
            Vector3 right = camTf != null ? camTf.right : Vector3.right;
            fwd.y = 0f;
            right.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            fwd.Normalize();
            right.Normalize();

            Vector3 desiredDir = fwd * moveAxis.y + right * moveAxis.x;
            float inputMag = Mathf.Clamp01(moveAxis.magnitude);
            bool moving = inputMag > 0.06f;

            float speed = moving ? (runHeld ? RunSpeed : WalkSpeed) * inputMag : 0f;
            Vector3 horizontal = moving ? desiredDir.normalized * speed : Vector3.zero;

            // Keep player out of deep Nile river unless standing on a wooden dock/pier collider
            float dt = UnityEngine.Time.deltaTime;
            Vector3 probe = transform.position + horizontal * dt;
            float groundH = NileWorldBuilder.SampleGroundHeight(probe.x, probe.z);
            bool overPier = Physics.Raycast(probe + Vector3.up * 2.5f, Vector3.down, out RaycastHit floorHit, 4.5f, ~0, QueryTriggerInteraction.Ignore)
                            && floorHit.point.y >= NileWorldBuilder.WaterSurfaceY + 0.25f;
            if (groundH < NileWorldBuilder.WaterSurfaceY - 0.15f && !overPier)
            {
                horizontal = Vector3.zero;
                speed = 0f;
                moving = false;
            }

            if (moving && desiredDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-14f * dt));
            }

            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += -22f * dt;

            _cc.Move((horizontal + Vector3.up * _verticalVelocity) * dt);

            Vector3 clamped = NileWorldBuilder.ClampFootPosition(transform.position);
            if ((clamped - transform.position).sqrMagnitude > 0.0001f)
            {
                _cc.enabled = false;
                transform.position = clamped;
                _cc.enabled = true;
            }

            if (_animator != null)
            {
                _animator.SetBool("IsMoving", moving);
                _animator.SetBool("IsRunning", moving && runHeld);
                _animator.SetFloat("SpeedMult", moving ? (runHeld ? 1.5f : 1.0f) : 0f);
            }
        }

        public void RefreshNearestInteractable(TransportMode activeMode)
        {
            NearestInteractable = null;
            float bestDistSq = float.MaxValue;
            Vector3 pos = transform.position;

            for (int i = 0; i < _interactables.Count; i++)
            {
                var item = _interactables[i];
                if (item == null || !item.CanInteract(this, activeMode)) continue;
                float r = item.InteractRadius;
                Vector3 delta = item.WorldPosition - pos;
                delta.y *= 0.4f;
                float d2 = delta.sqrMagnitude;
                if (d2 <= r * r && d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    NearestInteractable = item;
                }
            }
        }

        private void ApplySeatedState(bool seated)
        {
            if (_animator == null) return;
            _animator.SetBool("IsMoving", false);
            _animator.SetBool("IsRunning", false);
            _animator.SetFloat("SpeedMult", 0f);
            if (_hasIsSeatedParam) _animator.SetBool("IsSeated", seated);
        }

        private Vector3 PickSafeDismountPoint(Vector3[] candidates)
        {
            if (candidates != null && candidates.Length > 0)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    Vector3 evaluated = SnapToSurface(candidates[i], out bool waterBlocked);
                    if (waterBlocked) continue;

                    Vector3 capLow = evaluated + Vector3.up * 0.50f;
                    Vector3 capHigh = evaluated + Vector3.up * 1.40f;
                    if (!Physics.CheckCapsule(capLow, capHigh, 0.34f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        return evaluated;
                    }
                }
                return SnapToSurface(candidates[0], out _);
            }
            return SnapToSurface(transform.position, out _);
        }

        private static Vector3 SnapToSurface(Vector3 desired, out bool waterBlocked)
        {
            desired = NileWorldBuilder.ClampFootPosition(desired);
            float terrainY = NileWorldBuilder.SampleGroundHeight(desired.x, desired.z);
            bool hitSurface = Physics.Raycast(desired + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f, ~0, QueryTriggerInteraction.Ignore);
            float y = hitSurface ? Mathf.Max(hit.point.y, terrainY) : terrainY;

            waterBlocked = NileWorldBuilder.IsDeepWater(desired.x, desired.z) &&
                           (!hitSurface || hit.point.y < NileWorldBuilder.WaterSurfaceY + 0.25f);
            return new Vector3(desired.x, y + 0.08f, desired.z);
        }
    }
}
