using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Pokes and pulls slimes for anyone who owns a pointer ray, for example the player. A quick press is
    /// a poke, holding on takes hold of the gel. A slime can also be taken up for good, to carry, knead, pull
    /// apart, throw or put it down. Plain class without input, so every controller can use it.
    /// </summary>
    public sealed class SlimeHand
    {
        private const float HoldDelay = 0.16f;
        private const float ShortestDistance = 0.3f;
        // Whole slimes come quickly, the strand pulled out of a large mass stretches more slowly.
        private const float ReelSpeed = 9f;
        private const float StrandReelSpeed = 1.6f;

        // Where a carried slime floats, seen from the eyes. Large ones are held further away.
        private const float CarrySide = 0.3f;
        private const float CarryDrop = 0.32f;
        private const float WorkDrop = 0.12f;
        private const float CarryGap = 0.75f;
        // Stuck behind a wall, it slips out of the hand.
        private const float LoseDistance = 3f;
        private const float WorkBlendTime = 0.12f;

        // Way of the hands for a slime of scale 1, in metres.
        private const float PullWay = 0.8f;
        // Fully stretched, it holds. Beyond this many times the way the middle flows out to a strand ...
        private const float FlowWay = 1.1f;
        // ... and from here on the strand thins until it tears.
        private const float TearWay = 1.6f;
        private const float HeldFlow = 0.7f;
        // Shares per second. A sudden pull still draws a strand before it tears.
        private const float FlowSpeed = 1.6f;
        private const float FlowBackSpeed = 3f;
        // Torn halves this close to each other stretch out for each other, and here they become one again.
        private const float ReachWay = 1.36f;
        private const float JoinWay = 0.96f;
        // Whatever cannot tear only gives way this far, so a face stays readable.
        private const float WholeStretch = 0.6f;
        // A torn half floats this share of the way from the middle. With PullWay and TearWay it fits the length of the strand.
        private const float HalfShare = 0.78f;
        private const float KneadWay = 0.22f;
        // Every such way counts as one squeeze, with sound and dent.
        private const float KneadStroke = 0.3f;
        private const float RestingSqueeze = 0.35f;

        private SlimeHit _hit;
        private SlimeBody _otherHalf;
        private Pose _view;
        private Vector3 _walk;
        private Vector2 _work;
        private Vector3 _workAxis;
        private float _workBlend;
        private float _stroke;
        private float _flow;
        private float _flowTarget;
        private float _wholeScale;
        private bool _working;
        private float _pressTime;
        private float _distance;
        private float _wantedDistance;
        private bool _pressed;
        private bool _arrived;

        /// <summary>The slime in the hand, or null.</summary>
        public SlimeBody Held { get; private set; }

        /// <summary>True after <see cref="TakeUp"/>, until the slime is thrown, put down or lost.</summary>
        public bool IsCarrying { get; private set; }

        /// <summary>True while the carried slime is kneaded or pulled apart. The view should rest then.</summary>
        public bool IsWorking => IsCarrying && _working;

        /// <summary>How far the ray may miss per metre of distance and still take the nearest slime.</summary>
        public float Tolerance { get; set; }

        /// <summary>Slimes grabbed further away are pulled up to this distance.</summary>
        public float CarryDistance { get; set; } = float.PositiveInfinity;

        /// <summary>Button pressed: aims at a slime and remembers it. Whether it is a tap or a grab is decided later.</summary>
        /// <returns>True if there is a slime under the ray.</returns>
        public bool Press(SlimeWorld world, Ray ray, float range)
        {
            Drop();
            _pressed = SlimePicker.TryPick(world, ray, range, Tolerance, out _hit);
            _pressTime = 0f;
            _distance = _hit.Distance;
            _wantedDistance = Mathf.Min(_distance, CarryDistance);
            return _pressed;
        }

        /// <summary>Call every frame while the button is down.</summary>
        /// <param name="reach">Moves the hand along the ray, in metres.</param>
        public void Drag(Ray ray, float reach, float deltaTime)
        {
            _pressTime += deltaTime;
            if (_pressed && _pressTime >= HoldDelay)
            {
                _pressed = false;
                if (_hit.Slime != null && _hit.Slime.isActiveAndEnabled)
                {
                    Held = _hit.Slime;
                    Held.Grab(_hit.Point);
                }
            }

            if (Held == null)
            {
                return;
            }

            _wantedDistance = Mathf.Max(_wantedDistance + reach, ShortestDistance);
            float speed = Held.IsMass ? StrandReelSpeed : ReelSpeed;
            // The wheel acts at once, only the way from far off takes time.
            _distance = Mathf.MoveTowards(_distance + reach, _wantedDistance, speed * deltaTime);
            Held.DragTo(ray.GetPoint(Mathf.Max(_distance, ShortestDistance)));
            if (Held.TryTearOff(out SlimeBody piece))
            {
                Held = piece;
            }
        }

        /// <summary>Button released: pokes the slime after a short tap, otherwise lets go of it.</summary>
        /// <param name="pokePush">Used if the button was only tapped.</param>
        public void Lift(Vector3 pokePush)
        {
            if (_pressed && _hit.Slime != null && _hit.Slime.isActiveAndEnabled)
            {
                _hit.Poke(pokePush);
            }

            Drop();
        }

        /// <summary>Takes up a slime to carry it. A mass is too heavy, so only a handful comes along.</summary>
        /// <returns>True if there was a slime under the ray.</returns>
        public bool TakeUp(SlimeWorld world, Ray ray, float range)
        {
            Drop();
            if (!SlimePicker.TryPick(world, ray, range, Tolerance, out SlimeHit hit) || hit.Slime.IsHeld)
            {
                return false;
            }

            Held = hit.Slime.TakeHandful(hit.Point);
            Held.Grab(Held.Center);
            IsCarrying = true;
            return true;
        }

        /// <summary>Keeps the carried slime in front of the eyes. Call it every frame, also while kneading.</summary>
        /// <param name="view">Position and rotation of the eyes.</param>
        /// <param name="walk">Speed of the one who carries it.</param>
        public void Carry(Pose view, Vector3 walk, float deltaTime)
        {
            _view = view;
            _walk = walk;
            if (!IsCarrying)
            {
                return;
            }

            // Somebody may have switched it off or destroyed it.
            if (Held == null || !Held.IsHeld)
            {
                Drop();
                return;
            }

            _workBlend = Mathf.MoveTowards(_workBlend, _working ? 1f : 0f, deltaTime / WorkBlendTime);
            _flow = Mathf.MoveTowards(_flow, _flowTarget, (_flowTarget > _flow ? FlowSpeed : FlowBackSpeed) * deltaTime);
            Vector3 center = CarryPoint();
            if ((Held.Center - center).sqrMagnitude > LoseDistance * LoseDistance && _arrived)
            {
                Drop();
                return;
            }

            _arrived |= (Held.Center - center).sqrMagnitude < 0.25f;
            if (_otherHalf != null && _otherHalf.IsHeld)
            {
                Vector3 apart = _workAxis * (_work.magnitude * HalfShare);
                Held.CarryTo(center - apart, walk);
                _otherHalf.CarryTo(center + apart, walk);
                return;
            }

            Held.CarryTo(center, walk);
        }

        /// <summary>Presses the carried slime between both hands. Call it every frame while the button is down.</summary>
        /// <param name="move">Movement of the hands since the last frame, in metres to the right and up.</param>
        public void Knead(Vector2 move)
        {
            if (!IsCarrying || Held == null || _otherHalf != null)
            {
                return;
            }

            if (!_working)
            {
                StartWork();
                Squeeze();
            }

            float way = KneadWay * Held.Scale;
            _work = Vector2.ClampMagnitude(_work + move, way);
            _stroke += move.magnitude;
            TurnWorkAxis(move);
            Held.Work(_workAxis, -Mathf.Lerp(RestingSqueeze, 1f, _work.magnitude / way));
            if (_stroke >= KneadStroke * Held.Scale)
            {
                Squeeze();
            }
        }

        /// <summary>
        /// Stretches the carried slime. Call it every frame while the button is down. Pulled past its full length the
        /// middle flows out to a strand that finally tears. Then each hand holds one half until <see cref="StopWork"/>.
        /// Hands that come back together join the halves again.
        /// </summary>
        /// <param name="move">Movement of the hands since the last frame, in metres to the right and up.</param>
        public void PullApart(Vector2 move)
        {
            if (!IsCarrying || Held == null)
            {
                return;
            }

            if (!_working)
            {
                StartWork();
            }

            float way = PullWay * _wholeScale;
            if (_otherHalf != null)
            {
                MoveHalves(move, way);
                return;
            }

            _work = Vector2.ClampMagnitude(_work + move, way * TearWay);
            if (_work.sqrMagnitude > 1e-6f)
            {
                _workAxis = _view.rotation * _work.normalized;
            }

            float pulled = _work.magnitude / way;
            if (!Held.CanSplit)
            {
                Held.Work(_workAxis, Mathf.Min(pulled, WholeStretch));
                return;
            }

            _flowTarget = pulled >= TearWay * 0.999f ? 1f : HeldFlow * Mathf.InverseLerp(FlowWay, TearWay, pulled);
            Held.Work(_workAxis, Mathf.Min(pulled, 1f) + _flow);
            if (_flow >= 1f && Held.TrySplit(_workAxis, out SlimeBody other))
            {
                other.Grab(other.Center);
                other.CarryTo(other.Center, _walk);
                _otherHalf = other;
                _flow = 0f;
                _flowTarget = 0f;
            }
        }

        /// <summary>Moves the hands with one half each. Close together the halves reach for each other and become one again.</summary>
        /// <param name="way">Way of the hands that stretches the whole slime fully.</param>
        private void MoveHalves(Vector2 move, float way)
        {
            Vector2 wanted = _work + move;
            float nearest = way * JoinWay;
            // The hands cannot pass through each other.
            bool blocked = wanted.magnitude < nearest || Vector2.Dot(wanted, _work) <= 0f;
            _work = blocked ? _work.normalized * nearest : Vector2.ClampMagnitude(wanted, way * 2f);
            _workAxis = _view.rotation * _work.normalized;
            float closeness = blocked ? 1f : Mathf.InverseLerp(way * ReachWay, nearest, _work.magnitude);
            if (Held.ReachFor(_otherHalf, closeness))
            {
                Held.Join(_otherHalf, _workAxis);
                _otherHalf = null;
            }
        }

        /// <summary>The hands stop kneading or pulling. A torn off half falls down, the first one stays in the hand.</summary>
        public void StopWork()
        {
            _working = false;
            _work = Vector2.zero;
            _stroke = 0f;
            _flow = 0f;
            _flowTarget = 0f;
            if (Held != null)
            {
                Held.StopWork();
            }

            if (_otherHalf != null)
            {
                _otherHalf.Release();
            }

            _otherHalf = null;
        }

        /// <summary>Throws the carried slime. The speed of the thrower is added.</summary>
        public void Throw(Vector3 velocity)
        {
            SlimeBody thrown = IsCarrying ? Held : null;
            Drop();
            if (thrown != null)
            {
                thrown.Launch(velocity + _walk);
            }
        }

        /// <summary>Lets go of the held slime without poking or throwing. Safe to call with an empty hand.</summary>
        public void Drop()
        {
            StopWork();
            IsCarrying = false;
            _arrived = false;
            _workBlend = 0f;
            if (Held != null)
            {
                Held.Release();
            }

            Held = null;
            _pressed = false;
        }

        /// <summary>Where the middle of the carried slime belongs: beside the view, or in the middle of it while working.</summary>
        private Vector3 CarryPoint()
        {
            float blend = Mathf.SmoothStep(0f, 1f, _workBlend);
            var offset = new Vector3(
                Mathf.Lerp(CarrySide, 0f, blend),
                -Mathf.Lerp(CarryDrop, WorkDrop, blend),
                CarryGap + SlimeBody.SoftRadius * Held.Scale);
            return _view.position + _view.rotation * offset;
        }

        /// <summary>Begins to knead or pull with hands to the left and right of the slime.</summary>
        private void StartWork()
        {
            _working = true;
            _work = Vector2.zero;
            _stroke = 0f;
            _wholeScale = Held.Scale;
            _workAxis = _view.rotation * Vector3.right;
        }

        /// <summary>Turns the axis of the hands towards their movement. Back and forth is the same axis.</summary>
        private void TurnWorkAxis(Vector2 move)
        {
            if (move.sqrMagnitude < 1e-8f)
            {
                return;
            }

            Vector3 direction = _view.rotation * move.normalized;
            direction *= Vector3.Dot(direction, _workAxis) < 0f ? -1f : 1f;
            // At a right angle both signs fit equally well; a small way turns it only a little.
            float turn = Mathf.Clamp01(move.magnitude / (KneadWay * 0.4f));
            _workAxis = Vector3.Slerp(_workAxis, direction, turn).normalized;
        }

        /// <summary>One squeeze: dents the gel, makes it swing and reports it for sounds and game rules.</summary>
        private void Squeeze()
        {
            _stroke = 0f;
            float side = Vector2.Dot(_work, Vector2.one) >= 0f ? 1f : -1f;
            Held.Squeeze(Held.Center - _workAxis * (side * SlimeBody.SoftRadius * 0.8f * Held.Scale), _workAxis * (side * 0.35f));
        }
    }
}
