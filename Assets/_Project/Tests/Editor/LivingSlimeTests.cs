using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Slimes.Tests
{
    /// <summary>Movement, face, tips and behaviour of living slimes.</summary>
    public sealed class LivingSlimeTests : SlimeSceneTest
    {
        /// <summary>Walks in the given direction, turns there and is faster when running.</summary>
        [UnityTest]
        public IEnumerator WalksAndRuns()
        {
            LivingSlime walker = SpawnLiving(Vector3.zero);
            LivingSlime runner = SpawnLiving(Vector3.forward * 4f);
            yield return Run(0.3f);

            walker.SetMove(new Vector3(1f, 5f, 0f));
            runner.SetMove(Vector3.right, true);
            yield return Run(1.5f);

            Assert.That(walker.transform.position.x, Is.GreaterThan(1f));
            Assert.That(walker.Pace, Is.GreaterThan(0.3f));
            Assert.That(Vector3.Angle(walker.transform.forward, Vector3.right), Is.LessThan(10f));
            Assert.That(runner.transform.position.x, Is.GreaterThan(walker.transform.position.x * 1.4f));

            walker.SetMove(Vector3.zero);
            yield return Run(1f);
            Assert.That(walker.Pace, Is.LessThan(0.15f));
        }

        /// <summary>Crouches, takes off, cannot jump again in the air and lands.</summary>
        [UnityTest]
        public IEnumerator Jumps()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            yield return Until(() => slime.Body.IsGrounded, 2f, "standing");

            Assert.That(slime.Jump(), Is.True);
            Assert.That(slime.IsWindingUp, Is.True);
            Assert.That(slime.Jump(), Is.False, "already jumping");
            yield return Until(() => CountOf(SlimeImpactKind.Launched, slime.Body) > 0, 1f, "take-off");
            yield return Run(0.1f);
            Assert.That(slime.Jump(), Is.False, "in the air");

            var top = 0f;
            yield return Until(() => slime.Body.IsGrounded, 3f, "landing", () => top = Mathf.Max(top, slime.transform.position.y));
            Assert.That(top, Is.InRange(0.6f, 1.4f), "jump height is set to 1 m");
        }

        /// <summary>Living slimes stay themselves: they bounce off each other instead of merging.</summary>
        [UnityTest]
        public IEnumerator NeverMerges()
        {
            LivingSlime living = SpawnLiving(Vector3.zero);
            Spawn(Vector3.right * 0.5f, 0.5f, 0.5f, 1f);

            yield return Run(5f);

            Assert.That(World.Count, Is.EqualTo(2));
            Assert.That(living.Body.Merges, Is.False);
            Assert.That(living.Body.CanSplit, Is.False);
        }

        /// <summary>Held slimes neither walk nor jump.</summary>
        [UnityTest]
        public IEnumerator HeldSlimesDoNotWalkOrJump()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            yield return Run(0.3f);
            slime.Body.Grab(slime.Body.Center);

            slime.SetMove(Vector3.right);
            Assert.That(slime.Jump(), Is.False);
            yield return Run(0.2f);

            Assert.That(slime.Body.Drive, Is.EqualTo(Vector3.zero));
        }

        /// <summary>Switched off, the slime stands still and has no face.</summary>
        [UnityTest]
        public IEnumerator DisablingStopsMovementAndHidesTheFace()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            slime.SetMove(Vector3.right);
            yield return Run(0.3f);
            Assert.That(slime.Body.Face.Visible, Is.EqualTo(1f));

            slime.enabled = false;

            Assert.That(slime.Body.Face.Visible, Is.Zero);
            Assert.That(slime.Body.Drive, Is.EqualTo(Vector3.zero));
        }

        /// <summary>A short expression covers the mood and then gives way to it again.</summary>
        [UnityTest]
        public IEnumerator ExpressionsReturnToTheMood([Values] SlimeExpression expression)
        {
            SlimeFace face = SpawnLiving(Vector3.zero).GetComponent<SlimeFace>();
            face.Mood = SlimeExpression.Angry;
            yield return Run(0.3f);

            face.Show(expression, 0.5f);
            yield return Run(0.2f);
            Assert.That(face.Current, Is.EqualTo(expression));

            yield return Run(0.5f);
            Assert.That(face.Current, Is.EqualTo(SlimeExpression.Angry));
            Assert.That(face.Mood, Is.EqualTo(SlimeExpression.Angry));
        }

        /// <summary>Blinks from time to time, winks and yawns on demand.</summary>
        [UnityTest]
        public IEnumerator BlinksWinksAndYawns()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            var face = slime.GetComponent<SlimeFace>();
            face.Mood = SlimeExpression.Sad;
            var blinked = false;
            yield return Run(6f, () => blinked |= slime.Body.Face.Blink > 0.7f);
            Assert.That(blinked, Is.True);

            face.Wink();
            yield return Run(0.1f);
            Assert.That(slime.Body.Face.Wink, Is.True);

            float mouth = slime.Body.Face.MouthOpen;
            face.Yawn();
            yield return Run(0.8f);
            Assert.That(slime.Body.Face.MouthOpen, Is.GreaterThan(mouth + 0.5f));
        }

        /// <summary>Each mood shows its own rare extras. Runs long enough to see some.</summary>
        [UnityTest]
        public IEnumerator ShowsExtras([Values(SlimeExpression.Sleepy, SlimeExpression.Neutral)] SlimeExpression mood)
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            var face = slime.GetComponent<SlimeFace>();
            face.Mood = mood;
            var seen = false;

            yield return Until(() => seen, 90f, "yawn, wink or smile", () => seen |= mood == SlimeExpression.Sleepy
                ? slime.Body.Face.MouthOpen > 0.6f && slime.Body.IsGrounded
                : slime.Body.Face.Wink || face.Current == SlimeExpression.Happy);
        }

        /// <summary>The eyes follow a target in front and squint after a poke.</summary>
        [UnityTest]
        public IEnumerator LooksAtTheTargetAndSquintsWhenPoked()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            var face = slime.GetComponent<SlimeFace>();
            face.LookTarget = new GameObject("Target").transform;
            face.LookTarget.position = new Vector3(3f, 0.4f, 2f);
            yield return Run(1f);
            Assert.That(slime.Body.Face.Look.x, Is.LessThan(-0.5f), "to the right of the slime is left for whoever faces it");

            slime.Body.ApplyImpact(slime.Body.Center, Vector3.forward * 0.1f);
            var squint = 0f;
            yield return Run(0.2f, () => squint = Mathf.Max(squint, slime.Body.Face.Blink));
            Assert.That(squint, Is.GreaterThan(0.7f));
        }

        /// <summary>A flicked tip swings out and comes back to rest.</summary>
        [UnityTest]
        public IEnumerator FlickedTipsSwingBack([Values("Curl", "Ears", "Bobble")] string shape)
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            slime.Body.SetShape(Shape(shape));
            var tips = slime.GetComponent<SlimeTips>();
            yield return Run(1f);
            Assert.That(tips.Count, Is.EqualTo(shape == "Ears" ? 2 : 1));

            tips.Flick(tips.Count - 1, Vector3.right);
            var furthest = 0f;
            yield return Run(0.3f, () => furthest = Mathf.Max(furthest, Mathf.Abs(slime.Body.Face.Tip1.x)));
            Assert.That(furthest, Is.GreaterThan(0.05f));

            yield return Run(5f);
            Assert.That(Mathf.Abs(slime.Body.Face.Tip1.x), Is.LessThan(0.02f));

            tips.enabled = false;
            Assert.That(slime.Body.Face.Tip1, Is.EqualTo(Vector4.zero));
        }

        /// <summary>A tip bends out of the way of a wall.</summary>
        [UnityTest]
        public IEnumerator TipsAvoidWalls()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            slime.Body.SetShape(Shape("Ears"));
            yield return Run(0.5f);

            Box(new Vector3(0.75f, 1f, 0f), new Vector3(1f, 3f, 3f));
            var bend = 0f;
            yield return Run(0.4f, () => bend = Mathf.Min(bend, slime.Body.Face.Tip0.x));

            Assert.That(bend, Is.LessThan(-0.01f));
        }

        /// <summary>Every personality reacts to a poke in its own way.</summary>
        [UnityTest]
        public IEnumerator PersonalityDecidesTheReaction([Values("Cheerful", "Shy", "Grumpy", "Sleepy")] string personality)
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, personality);
            var brain = slime.GetComponent<SlimeBrain>();
            var face = slime.GetComponent<SlimeFace>();
            // Poked from the left, without somebody to look at.
            yield return Until(() => slime.Body.IsGrounded, 2f, "standing");
            slime.SetMove(Vector3.zero);
            Impacts.Clear();
            float start = slime.transform.position.x;

            slime.Body.ApplyImpact(slime.transform.position + new Vector3(-0.3f, 0.3f, 0f), Vector3.right * 0.05f);
            yield return NextFrame();
            Assert.That(face.Current, Is.EqualTo(brain.Personality.TouchExpression));
            yield return Run(0.7f);

            float moved = slime.transform.position.x - start;
            switch (brain.Personality.TouchResponse)
            {
                case SlimeTouchResponse.HopOnTheSpot:
                    Assert.That(CountOf(SlimeImpactKind.Launched, slime.Body), Is.EqualTo(1));
                    break;
                case SlimeTouchResponse.RunAway:
                    Assert.That(moved, Is.GreaterThan(0.4f));
                    break;
                case SlimeTouchResponse.ShoveBack:
                    Assert.That(moved, Is.LessThan(-0.2f));
                    break;
                default:
                    Assert.That(Mathf.Abs(moved), Is.LessThan(0.25f));
                    break;
            }
        }

        /// <summary>Sociable slimes come closer to the player, shy ones keep away, and both look at them.</summary>
        [UnityTest]
        public IEnumerator SociabilityDecidesTheDistance([Values("Cheerful", "Shy")] string personality)
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, personality);
            var brain = slime.GetComponent<SlimeBrain>();
            Transform player = new GameObject("Player").transform;
            player.position = Vector3.right * (personality == "Shy" ? 1.2f : 3.2f);
            brain.Attention = player;

            yield return Until(() =>
            {
                float distance = Vector3.Distance(slime.transform.position, player.position);
                return personality == "Shy" ? distance > 1.8f : distance < 1.8f;
            }, 8f, "walking to the comfortable distance");
            Assert.That(slime.GetComponent<SlimeFace>().LookTarget, Is.SameAs(player));

            player.position = Vector3.right * 30f;
            yield return Run(0.2f);
            Assert.That(slime.GetComponent<SlimeFace>().LookTarget, Is.Null);
        }

        /// <summary>Follows a target and stops shortly before it.</summary>
        [UnityTest]
        public IEnumerator FollowsItsTarget()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, "Sleepy");
            Transform target = new GameObject("Target").transform;
            target.position = Vector3.forward * 4f;
            slime.GetComponent<SlimeBrain>().Target = target;

            yield return Run(5f);

            Assert.That(Vector3.Distance(slime.transform.position, target.position), Is.InRange(0.2f, 1f));
        }

        /// <summary>Left alone, a slime strolls, but stays near its home.</summary>
        [UnityTest]
        public IEnumerator StrollsAroundItsHome()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, "Cheerful");
            float furthest = 0f;

            yield return Run(25f, () => furthest = Mathf.Max(furthest, new Vector2(slime.transform.position.x, slime.transform.position.z).magnitude));

            Assert.That(furthest, Is.InRange(0.5f, 5f));
        }

        /// <summary>Shows its feelings while held and kneaded, and settles where it is put down.</summary>
        [UnityTest]
        public IEnumerator ReactsToHands()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, "Shy");
            var brain = slime.GetComponent<SlimeBrain>();
            var face = slime.GetComponent<SlimeFace>();
            yield return Run(0.3f);

            slime.Body.Grab(slime.Body.Center);
            Assert.That(face.Current, Is.EqualTo(brain.Personality.GrabExpression));
            yield return Run(0.3f);
            slime.Body.Release();
            Assert.That(face.Current, Is.EqualTo(brain.Personality.TouchExpression));

            brain.enabled = false;
            yield return Run(3f);
            Assert.That(slime.Body.Drive, Is.EqualTo(Vector3.zero));
        }

        /// <summary>Without a personality the brain does nothing, but also breaks nothing.</summary>
        [UnityTest]
        public IEnumerator BrainWithoutPersonalityWaits()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, "Shy");
            slime.GetComponent<SlimeBrain>().Personality = null;
            slime.SetMove(Vector3.zero);

            slime.Body.ApplyImpact(slime.Body.Center, Vector3.up * 0.1f);
            yield return Run(2f);

            Assert.That(slime.transform.position.magnitude, Is.LessThan(0.3f));
        }

        /// <summary>Running into something shows a reaction and ends the way there.</summary>
        [UnityTest]
        public IEnumerator BumpingIntoOthersInterruptsTheStroll()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, "Sleepy");
            SlimeBody other = Spawn(Vector3.right * 2.5f, 1f, 0.5f, 0f);
            yield return Run(0.3f);

            other.Launch(new Vector3(-6f, 0.5f, 0f));
            yield return Until(() => CountOf(SlimeImpactKind.Bumped, slime.Body) > 0, 2f, "bump");

            Assert.That(slime.GetComponent<SlimeFace>().Current, Is.EqualTo(slime.GetComponent<SlimeBrain>().Personality.TouchExpression));
        }
    }
}
