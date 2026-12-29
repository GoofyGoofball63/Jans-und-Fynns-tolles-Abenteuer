using System;
using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Curl, ears and bobble move on their own: they can be flicked one by one and bend out of the way
    /// of whatever presses against the slime, then swing back. Purely visual.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SlimeBody))]
    public sealed class SlimeTips : MonoBehaviour
    {
        private const float MaxBend = 0.65f;
        private const float MaxStep = 1f / 90f;
        private const float RestThreshold = 0.0005f;
        // Same factor as in DeformSlime: a bent tip keeps its length, so it gets lower.
        private const float DropPerBend = 1.2f;
        private const float BodyTug = 0.35f;

        [Tooltip("Swings per second after being released.")]
        [SerializeField, Range(1f, 8f)] private float _frequency = 3.4f;
        [Tooltip("Lower swings longer.")]
        [SerializeField, Range(0.02f, 1f)] private float _damping = 0.12f;
        [Tooltip("Swing speed per unit of push strength.")]
        [SerializeField, Min(0f)] private float _flick = 7f;

        private readonly Vector3[] _offsets = new Vector3[SlimeShape.MaxTips];
        private readonly Vector3[] _velocities = new Vector3[SlimeShape.MaxTips];
        private SlimeBody _body;

        public int Count => _body.Shape != null ? _body.Shape.TipCount : 0;

        /// <summary>Finds the slime the tips belong to.</summary>
        private void Awake()
        {
            _body = GetComponent<SlimeBody>();
        }

        /// <summary>Puts the tips back to rest.</summary>
        private void OnDisable()
        {
            Array.Clear(_offsets, 0, _offsets.Length);
            Array.Clear(_velocities, 0, _velocities.Length);
            SlimeFacePose pose = _body.Face;
            pose.Tip0 = pose.Tip1 = Vector4.zero;
            _body.Face = pose;
        }

        /// <summary>Animates the tips by one frame and writes their bend into the pose.</summary>
        internal void Advance(ref SlimeFacePose pose, float deltaTime)
        {
            deltaTime = Mathf.Min(deltaTime, 0.1f);
            int count = Count;
            if (count == 0 || _body.Index < 0)
            {
                return;
            }

            SlimeInstance instance = _body.World.GetInstance(_body.Index);
            for (var i = 0; i < count; i++)
            {
                Vector3 target = AvoidContacts(i, in instance);
                bool pressed = target != Vector3.zero;
                bool resting = _offsets[i].sqrMagnitude + _velocities[i].sqrMagnitude * 0.01f < RestThreshold * RestThreshold;
                if (pressed || !resting)
                {
                    // Pressed tips follow firmly, released ones swing.
                    Swing(i, target, pressed ? _frequency * 2f : _frequency, pressed ? 0.6f : _damping, deltaTime);
                }
            }

            pose.Tip0 = ShaderOffset(0);
            pose.Tip1 = ShaderOffset(1);
        }

        /// <summary>Flicks a tip and pulls the body along a little.</summary>
        /// <param name="worldPush">World direction; a length of about 1 is a firm flick.</param>
        public void Flick(int index, Vector3 worldPush)
        {
            _velocities[index] += Quaternion.Inverse(transform.rotation) * worldPush * _flick;
            GetTip(index, out Vector3 position, out _);
            _body.Rigidbody.AddForce(worldPush * BodyTug, ForceMode.VelocityChange);
            _body.World.Raise(new SlimeImpact(SlimeImpactKind.TipFlicked, _body, position, worldPush.magnitude));
        }

        /// <summary>World position and radius of the end of a tip, including its current bend.</summary>
        public void GetTip(int index, out Vector3 position, out float radius)
        {
            float scale = _body.Scale;
            Vector3 offset = _offsets[index];
            Vector3 local = Locate(index, _body.Index >= 0 ? _body.World.GetInstance(_body.Index) : default) + offset;
            local.y -= (offset.x * offset.x + offset.z * offset.z) * DropPerBend;
            position = transform.position + transform.rotation * (local * scale);
            radius = _body.Shape.TipRadius * scale;
        }

        /// <summary>Offset for the +X side (0) or the -X side (1). A single tip answers for both sides. w is the height where the tips begin.</summary>
        private Vector4 ShaderOffset(int side)
        {
            Vector4 offset = _offsets[Mathf.Min(side, Count - 1)];
            offset.w = _body.Shape.TipBase;
            return offset;
        }

        /// <summary>Moves a tip towards its target like a spring. Long frames are split into short steps to stay stable.</summary>
        private void Swing(int index, Vector3 target, float frequency, float damping, float deltaTime)
        {
            float omega = frequency * 2f * Mathf.PI;
            int steps = Mathf.CeilToInt(deltaTime / MaxStep);
            float step = deltaTime / steps;
            Vector3 offset = _offsets[index];
            Vector3 velocity = _velocities[index];
            for (var i = 0; i < steps; i++)
            {
                velocity += ((target - offset) * (omega * omega) - velocity * (2f * damping * omega)) * step;
                offset += velocity * step;
            }

            _offsets[index] = Vector3.ClampMagnitude(offset, MaxBend);
            _velocities[index] = velocity;
        }

        /// <summary>Finds out how a tip has to bend to make room.</summary>
        /// <returns>Offset that takes the tip out of everything the slime is pressed against.</returns>
        private Vector3 AvoidContacts(int index, in SlimeInstance instance)
        {
            Vector3 rest = _body.Shape.GetTip(index);
            Vector3 fromCenter = Locate(index, in instance) - Vector3.up * SlimeBody.RestCenterHeight;
            float radius = _body.Shape.TipRadius;
            Vector3 target = Vector3.zero;
            for (var i = 0; i < 4; i++)
            {
                Vector4 plane = instance.GetContact(i);
                Vector3 normal = plane;
                float overlap = Vector3.Dot(fromCenter, normal) + radius - plane.w;
                if (overlap <= 0f || normal == Vector3.zero)
                {
                    continue;
                }

                // Pushed from above, a tip cannot sink into the head: it folds outwards and hangs down the side.
                float fromAbove = Mathf.Clamp01(normal.y);
                var outwards = new Vector3(rest.x, 0f, rest.z);
                target += outwards.normalized * (overlap * fromAbove * 0.95f) - normal * (overlap * (1f + fromAbove));
            }

            return Vector3.ClampMagnitude(target, MaxBend);
        }

        /// <summary>Tip position in object space with the sway of the body but without the own bend. Mirrors DeformSlime.</summary>
        private Vector3 Locate(int index, in SlimeInstance instance)
        {
            Vector3 p = _body.Shape.GetTip(index);
            Vector4 middle = instance.Middle;
            Vector4 top = instance.Top;
            // Only x and z are offsets, y carries other values. See SlimeInstance.
            var middleSway = new Vector3(middle.x, 0f, middle.z);
            var topSway = new Vector3(top.x, 0f, top.z);
            float h = Mathf.Clamp01(p.y / SlimeBody.RestHeight);
            float amount = Mathf.Lerp(middle.w, top.w, h);
            float width = (1f - amount * 1.1f * h * (1f - h)) / Mathf.Sqrt(Mathf.Max(1f + amount, 0.3f));
            Vector3 bend = middleSway * (4f * h * (1f - h)) + topSway * (h * (2f * h - 1f));
            return new Vector3(
                p.x * width + bend.x,
                p.y * Mathf.Max(1f + (middle.w + amount) * 0.5f, 0.3f) - bend.sqrMagnitude * 0.45f * h,
                p.z * width + bend.z);
        }
    }
}
