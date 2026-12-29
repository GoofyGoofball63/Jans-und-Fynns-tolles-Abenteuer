using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Slimes.Tests
{
    /// <summary>Everything a player does with slimes: aim, poke, drag, carry, knead, pull apart, throw.</summary>
    public sealed class SlimeHandTests : SlimeSceneTest
    {
        private static readonly Pose Eyes = new Pose(new Vector3(0f, 1.6f, -2f), Quaternion.identity);

        private readonly SlimeHand _hand = new SlimeHand();

        /// <summary>The ray finds the closest slime and says where it was hit.</summary>
        [UnityTest]
        public IEnumerator PickFindsTheClosestSlime()
        {
            SlimeBody near = Spawn(Vector3.zero);
            Spawn(Vector3.forward * 3f);
            yield return Run(0.1f);

            Assert.That(SlimePicker.TryPick(World, RayTo(near.Center), 20f, out SlimeHit hit), Is.True);

            Assert.That(hit.Slime, Is.SameAs(near));
            Assert.That(hit.Tip, Is.EqualTo(-1));
            Assert.That(Vector3.Distance(hit.Point, near.Center), Is.LessThan(SlimeBody.SoftRadius * near.Scale));
            Assert.That(SlimePicker.TryPick(World, RayTo(near.Center), 0.5f, out _), Is.False, "out of range");
            Assert.That(SlimePicker.TryPick(World, new Ray(Eyes.position, Vector3.up), 20f, 0.05f, out _), Is.False, "looks away");
        }

        /// <summary>Walls hide slimes.</summary>
        [UnityTest]
        public IEnumerator PickIsBlockedByWalls()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            Box(new Vector3(0f, 1f, -1f), new Vector3(3f, 3f, 0.1f));
            yield return Run(0.1f);

            Assert.That(SlimePicker.TryPick(World, RayTo(slime.Center), 20f, 0.05f, out _), Is.False);
        }

        /// <summary>With tolerance a narrow miss still counts, and a wide one does not.</summary>
        [UnityTest]
        public IEnumerator ToleranceForgivesNarrowMisses()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.1f);
            Ray narrow = RayTo(slime.Center + Vector3.right * (0.56f * slime.Scale + 0.08f));
            Ray wide = RayTo(slime.Center + Vector3.right * 2f);

            Assert.That(SlimePicker.TryPick(World, narrow, 20f, 0f, out _), Is.False);
            Assert.That(SlimePicker.TryPick(World, narrow, 20f, 0.07f, out SlimeHit hit), Is.True);
            Assert.That(hit.Slime, Is.SameAs(slime));
            Assert.That(SlimePicker.TryPick(World, wide, 20f, 0.07f, out _), Is.False);
        }

        /// <summary>Tips are hit on their own, and poking them only flicks the tip.</summary>
        [UnityTest]
        public IEnumerator TipsCanBeHitAndFlicked()
        {
            LivingSlime living = SpawnLiving(Vector3.zero);
            yield return Run(0.5f);
            var tips = living.GetComponent<SlimeTips>();
            tips.GetTip(0, out Vector3 tip, out float radius);
            Assert.That(radius, Is.GreaterThan(0f));
            Assert.That(SlimePicker.TryPick(World, RayTo(tip), 20f, out SlimeHit hit), Is.True);
            Assert.That(hit.Tip, Is.Zero);
            Assert.That(hit.Tips, Is.SameAs(tips));

            hit.Poke(Vector3.right);

            Assert.That(CountOf(SlimeImpactKind.TipFlicked, living.Body), Is.EqualTo(1));
            Assert.That(CountOf(SlimeImpactKind.Poked, living.Body), Is.Zero);
        }

        /// <summary>A short tap pokes, and nobody is held afterwards.</summary>
        [UnityTest]
        public IEnumerator TapPokes()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.3f);

            Assert.That(_hand.Press(World, RayTo(slime.Center), 9f), Is.True);
            _hand.Drag(RayTo(slime.Center), 0f, 0.05f);
            _hand.Lift(Vector3.forward);

            Assert.That(CountOf(SlimeImpactKind.Poked, slime), Is.EqualTo(1));
            Assert.That(_hand.Held, Is.Null);
        }

        /// <summary>Holding the button drags the slime, letting go drops it without a poke.</summary>
        [UnityTest]
        public IEnumerator HoldingDrags()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.3f);
            _hand.CarryDistance = 1.5f;
            _hand.Press(World, RayTo(slime.Center), 9f);

            yield return Run(1.5f, () => _hand.Drag(new Ray(Eyes.position, Vector3.forward), 0f, Time.deltaTime));
            Assert.That(_hand.Held, Is.SameAs(slime));
            Assert.That(slime.Center.y, Is.GreaterThan(0.8f));

            _hand.Lift(Vector3.forward);
            Assert.That(slime.IsHeld, Is.False);
            Assert.That(CountOf(SlimeImpactKind.Poked, slime), Is.Zero);
        }

        /// <summary>Dragging at a mass ends with a piece of it in the hand.</summary>
        [UnityTest]
        public IEnumerator DraggingAMassTearsOffAPiece()
        {
            SlimeBody mass = Spawn(Vector3.forward, 4f);
            yield return Run(0.5f);
            _hand.CarryDistance = 1f;
            _hand.Press(World, RayTo(mass.Center), 9f);

            yield return Until(() => _hand.Held != null && _hand.Held != mass, 4f, "tearing off",
                () => _hand.Drag(new Ray(Eyes.position, Vector3.forward), 0f, Time.deltaTime));

            Assert.That(TotalVolume(), Is.EqualTo(4f).Within(0.01f));
            _hand.Drop();
        }

        /// <summary>Clicking into the air does nothing, with every command.</summary>
        [UnityTest]
        public IEnumerator EmptyHandIsHarmless()
        {
            var up = new Ray(Eyes.position, Vector3.up);

            Assert.That(_hand.Press(World, up, 9f), Is.False);
            _hand.Drag(up, 0f, 1f);
            _hand.Lift(Vector3.forward);
            Assert.That(_hand.TakeUp(World, up, 3f), Is.False);
            _hand.Carry(Eyes, Vector3.zero, Frame);
            _hand.Knead(Vector2.right);
            _hand.PullApart(Vector2.right);
            _hand.StopWork();
            _hand.Throw(Vector3.forward);
            _hand.Drop();

            Assert.That(_hand.IsCarrying || _hand.IsWorking, Is.False);
            Assert.That(Impacts, Is.Empty);
            yield return null;
        }

        /// <summary>A carried slime floats in front of the eyes, and a throw sends it forward with the speed of the thrower.</summary>
        [UnityTest]
        public IEnumerator CarryAndThrow()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return TakeUp(slime);
            Assert.That(_hand.IsCarrying, Is.True);
            Assert.That(Vector3.Distance(slime.Center, Eyes.position), Is.LessThan(1.6f));
            Assert.That(_hand.TakeUp(World, new Ray(Eyes.position, Vector3.up), 3f), Is.False);
            Assert.That(slime.IsHeld, Is.False, "taking up something else drops the first");

            yield return Until(() => slime.IsGrounded, 3f, "falling down");
            yield return TakeUp(slime);
            _hand.Carry(Eyes, Vector3.forward * 2f, Frame);
            _hand.Throw(Vector3.forward * 5f);

            Assert.That(_hand.IsCarrying, Is.False);
            Assert.That(slime.Rigidbody.linearVelocity.z, Is.EqualTo(7f).Within(0.01f));
            Assert.That(CountOf(SlimeImpactKind.Launched, slime), Is.EqualTo(1));
        }

        /// <summary>Only a handful of a mass can be taken up, and nobody takes a slime out of another hand.</summary>
        [UnityTest]
        public IEnumerator TakeUpRespectsMassAndOtherHands()
        {
            SlimeBody mass = Spawn(Vector3.zero, 4f);
            yield return Run(0.5f);

            Assert.That(_hand.TakeUp(World, RayTo(mass.Center), 5f), Is.True);
            Assert.That(_hand.Held, Is.Not.SameAs(mass));
            _hand.Drop();

            SlimeBody taken = Spawn(Vector3.right * 3f);
            taken.Grab(taken.Center);
            Assert.That(new SlimeHand().TakeUp(World, RayTo(taken.Center), 5f), Is.False);
        }

        /// <summary>Kneading squeezes again and again and presses the gel flat.</summary>
        [UnityTest]
        public IEnumerator KneadingSqueezes()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return TakeUp(slime);

            var time = 0f;
            yield return Run(1f, () =>
            {
                time += Frame;
                _hand.Knead(new Vector2(Mathf.Sin(time * 15f), Mathf.Cos(time * 9f)) * 0.03f);
                _hand.Knead(Vector2.zero);
                _hand.Carry(Eyes, Vector3.zero, Frame);
            });

            Assert.That(_hand.IsWorking, Is.True);
            Assert.That(CountOf(SlimeImpactKind.Kneaded, slime), Is.GreaterThan(2));
            _hand.StopWork();
            Assert.That(_hand.IsWorking, Is.False);
            Assert.That(_hand.IsCarrying, Is.True);
            Assert.That(slime.Properties.Volume, Is.EqualTo(1f), "kneading changes no properties");
        }

        /// <summary>Pulled far enough, the slime tears. Hands that come together make it whole again.</summary>
        [UnityTest]
        public IEnumerator PullApartAndJoinAgain()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return TakeUp(slime);

            yield return Until(() => World.Count == 2, 5f, "tearing", () => Pull(0.03f));
            Assert.That(TotalVolume(), Is.EqualTo(1f).Within(0.001f));
            yield return Run(0.3f, () => Pull(0f));

            yield return Until(() => World.Count == 1, 5f, "joining", () => Pull(-0.02f));
            Assert.That(slime.Properties.Volume, Is.EqualTo(1f).Within(0.001f));
            Assert.That(_hand.Held, Is.SameAs(slime));
        }

        /// <summary>When the hands stop after tearing, one half falls and the other stays.</summary>
        [UnityTest]
        public IEnumerator StopWorkDropsTheSecondHalf()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return TakeUp(slime);
            yield return Until(() => World.Count == 2, 5f, "tearing", () => Pull(0.03f));
            _hand.Knead(Vector2.right);

            _hand.StopWork();

            SlimeBody other = World.Bodies[0] == slime ? World.Bodies[1] : World.Bodies[0];
            Assert.That(slime.IsHeld, Is.True);
            Assert.That(other.IsHeld, Is.False);
        }

        /// <summary>Living slimes stretch, but never tear.</summary>
        [UnityTest]
        public IEnumerator LivingSlimesNeverTear()
        {
            LivingSlime living = SpawnLiving(Vector3.zero);
            yield return TakeUp(living.Body);

            yield return Run(2f, () => Pull(0.05f));

            Assert.That(World.Count, Is.EqualTo(1));
            Assert.That(living.Body.IsHeld, Is.True);
        }

        /// <summary>A slime that is gone or stuck far away leaves the hand empty.</summary>
        [UnityTest]
        public IEnumerator LosesSlimesThatAreGoneOrFarAway([Values] bool destroyed)
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return TakeUp(slime);

            if (destroyed)
            {
                Object.DestroyImmediate(slime.gameObject);
            }
            else
            {
                slime.Teleport(new Vector3(0f, 0f, 15f));
            }

            _hand.Carry(Eyes, Vector3.zero, Frame);

            Assert.That(_hand.IsCarrying, Is.False);
            Assert.That(_hand.Held == null, Is.True);
        }

        /// <summary>Takes a slime into the hand and waits until it has arrived there.</summary>
        private IEnumerator TakeUp(SlimeBody slime)
        {
            yield return Run(0.4f);
            Assert.That(_hand.TakeUp(World, RayTo(slime.Center), 5f), Is.True);
            yield return Run(1f, () => _hand.Carry(Eyes, Vector3.zero, Frame));
            Assert.That(_hand.Held, Is.SameAs(slime));
        }

        /// <summary>Moves both hands apart or, with a negative way, together.</summary>
        private void Pull(float way)
        {
            _hand.PullApart(Vector2.right * way);
            _hand.Carry(Eyes, Vector3.zero, Frame);
        }

        /// <summary>Ray from the eyes to a point.</summary>
        private static Ray RayTo(Vector3 point)
        {
            return new Ray(Eyes.position, point - Eyes.position);
        }
    }
}
