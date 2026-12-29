using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Slimes.Tests
{
    /// <summary>Rare situations: interrupted merges, crowds, slimes inside of objects, players inside of slimes.</summary>
    public sealed class SlimeEdgeCaseTests : SlimeSceneTest
    {
        /// <summary>Whoever lifts a slime that is already flowing into another one gets the other one.</summary>
        [UnityTest]
        public IEnumerator LiftingAMergingSlimeGivesTheLargerOne()
        {
            SlimeBody large = Spawn(Vector3.zero, 1f, 0.5f, 1f);
            SlimeBody small = Spawn(Vector3.right * 0.5f, 0.6f, 0.5f, 1f);
            yield return Until(() => small.Properties.Volume < 0.55f, 12f, "start of the merge");

            Assert.That(small.TakeHandful(small.Center), Is.SameAs(large));
        }

        /// <summary>Lifting the smaller of two connected slimes gives the larger one, into which it then flows.</summary>
        [UnityTest]
        public IEnumerator LiftingTheSmallerOfTwoConnectedSlimesGivesTheLargerOne()
        {
            World.Merging = false;
            SlimeBody large = Spawn(Vector3.zero, 0.8f, 0.5f, 1f);
            SlimeBody small = Spawn(Vector3.right * 0.5f, 0.5f, 0.5f, 1f);
            yield return Run(3f);
            World.Merging = true;
            Assert.That(World.Merging, Is.True);

            Assert.That(small.TakeHandful(small.Center), Is.SameAs(large));
        }

        /// <summary>A merge breaks off when one of both is suddenly far away, and no slime gets lost.</summary>
        [UnityTest]
        public IEnumerator TeleportBreaksOffAMerge()
        {
            Spawn(Vector3.zero, 1f, 0.5f, 1f);
            SlimeBody small = Spawn(Vector3.right * 0.5f, 0.8f, 0.5f, 1f);
            yield return Until(() => small.Properties.Volume < 0.7f, 12f, "start of the merge");

            small.Teleport(Vector3.right * 8f);
            yield return Run(1f);

            Assert.That(World.Count, Is.EqualTo(2));
            Assert.That(TotalVolume(), Is.EqualTo(1.8f).Within(0.01f));
        }

        /// <summary>A world that is switched off during a merge continues later without losing slime.</summary>
        [UnityTest]
        public IEnumerator WorldCanBeSwitchedOffDuringAMerge()
        {
            SlimeBody large = Spawn(Vector3.zero, 1f, 0.5f, 1f);
            SlimeBody small = Spawn(Vector3.right * 0.5f, 0.8f, 0.5f, 1f);
            yield return Until(() => small.Properties.Volume < 0.7f, 12f, "start of the merge");

            World.enabled = false;
            yield return Run(0.1f);
            World.enabled = true;
            Assert.That(TotalVolume(), Is.EqualTo(1.8f).Within(0.01f));

            yield return Until(() => World.Count == 1, 15f, "merging again");
            Assert.That(large.Properties.Volume, Is.EqualTo(1.8f).Within(0.01f));
        }

        /// <summary>More neighbours than a slime can remember must not break it.</summary>
        [UnityTest]
        public IEnumerator CrowdFromAllSidesStaysStable()
        {
            World.Merging = false;
            SlimeBody middle = Spawn(Vector3.zero, 1f, 0.5f, 1f);
            for (var i = 0; i < 8; i++)
            {
                Spawn(Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 0.55f, 0.5f, 0.5f, 1f);
            }

            Spawn(Vector3.up * 0.9f, 0.5f, 0.5f, 1f);
            yield return Run(3f);

            Assert.That(World.Count, Is.EqualTo(10));
            foreach (SlimeBody slime in World.Bodies)
            {
                Assert.That(slime.transform.position.y, Is.InRange(-0.2f, 3f));
            }

            Assert.That(middle.transform.position.magnitude, Is.LessThan(1f));
        }

        /// <summary>A slime that appears inside of a box is pushed out instead of being flung away.</summary>
        [UnityTest]
        public IEnumerator SlimeInsideOfABoxGetsOut()
        {
            Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.8f, 1f, 0.8f));
            SlimeBody slime = Spawn(new Vector3(0.2f, 0.1f, 0f), 0.3f);

            yield return Run(2f);

            Assert.That(slime.transform.position.magnitude, Is.InRange(0.3f, 6f));
        }

        /// <summary>Concave walls do not flatten slimes, but the hard core still stops them.</summary>
        [UnityTest]
        public IEnumerator ConcaveWallsStopTheCore()
        {
            GameObject wall = Box(new Vector3(1.5f, 1f, 0f), new Vector3(0.4f, 2f, 6f));
            Mesh mesh = wall.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(wall.GetComponent<Collider>());
            wall.AddComponent<MeshCollider>().sharedMesh = mesh;
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.2f);

            slime.Launch(new Vector3(4f, 0.5f, 0f));
            yield return Run(1.5f);

            Assert.That(slime.Center.x, Is.LessThan(1.4f));
        }

        /// <summary>Slime that lands on a player stays passable until the player has left it.</summary>
        [UnityTest]
        public IEnumerator SlimeStaysPassableWhileAPlayerIsInside()
        {
            var player = new GameObject("Player").AddComponent<CharacterController>();
            player.transform.position = new Vector3(0f, 1f, 0f);
            World.AddPlayer(player);
            SlimeBody slime = Spawn(new Vector3(0f, 0.2f, 0f));
            Collider core = slime.GetComponent<Collider>();
            slime.Grab(slime.Center);
            yield return Run(0.1f, () => slime.CarryTo(new Vector3(0f, 0.4f, 0f), Vector3.zero));

            slime.Release();
            yield return Run(1f);
            Assert.That(Physics.GetIgnoreCollision(core, player), Is.True);

            player.enabled = false;
            player.transform.position = new Vector3(6f, 1f, 0f);
            player.enabled = true;
            yield return Run(0.5f);
            Assert.That(Physics.GetIgnoreCollision(core, player), Is.False);
        }

        /// <summary>A player whose capsule reaches below the middle of the slime pushes it sideways.</summary>
        [UnityTest]
        public IEnumerator PlayerBesideATallSlimePushesIt()
        {
            var player = new GameObject("Player").AddComponent<CharacterController>();
            World.AddPlayer(player);
            player.transform.position = new Vector3(-1f, 1.05f, 0f);
            SlimeBody slime = Spawn(Vector3.zero, 8f);

            yield return Run(1f);

            Assert.That(slime.transform.position.x, Is.GreaterThan(0.02f));
        }

        /// <summary>A sleeping slime wakes up as soon as it is told to walk.</summary>
        [UnityTest]
        public IEnumerator WalkingWakesASleepingSlime()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero);
            yield return Until(() => slime.Body.Rigidbody.IsSleeping(), 8f, "sleep");

            slime.SetMove(Vector3.right);
            yield return Run(1f);

            Assert.That(slime.transform.position.x, Is.GreaterThan(0.3f));
        }

        /// <summary>A strolling slime that runs into somebody shows a reaction and rests.</summary>
        [UnityTest]
        public IEnumerator BumpEndsTheStroll()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, "Sleepy");
            var brain = slime.GetComponent<SlimeBrain>();
            yield return Until(() => Peek<bool>(brain, "_walking"), 10f, "strolling");
            SlimeBody other = Spawn(slime.transform.position + Vector3.right * 2f, 1f, 0.5f, 0f);
            yield return Run(0.1f);

            other.Launch(new Vector3(-6f, 0.5f, 0f));
            yield return Until(() => CountOf(SlimeImpactKind.Bumped, slime.Body) > 0, 2f, "bump");

            Assert.That(slime.GetComponent<SlimeFace>().Current, Is.EqualTo(brain.Personality.TouchExpression));
            Assert.That(Peek<bool>(brain, "_walking"), Is.False);
        }

        /// <summary>Kneading a living slime shows in its face.</summary>
        [UnityTest]
        public IEnumerator KneadingShowsInTheFace()
        {
            LivingSlime slime = SpawnLiving(Vector3.zero, "Shy");
            var eyes = new Pose(new Vector3(0f, 1.6f, -2f), Quaternion.identity);
            var hand = new SlimeHand();
            yield return Run(0.4f);
            hand.TakeUp(World, new Ray(eyes.position, slime.Body.Center - eyes.position), 5f);
            hand.Carry(eyes, Vector3.zero, Frame);

            hand.Knead(Vector2.right * 0.01f);

            Assert.That(slime.GetComponent<SlimeFace>().Current, Is.EqualTo(slime.GetComponent<SlimeBrain>().Personality.TouchExpression));
            hand.Drop();
        }

        /// <summary>Values changed in the Inspector during play take effect at once.</summary>
        [UnityTest]
        public IEnumerator InspectorChangesApplyDuringPlay()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.1f);
            var serialized = new SerializedObject(slime);

            serialized.FindProperty("_properties.Volume").floatValue = 3f;
            serialized.ApplyModifiedProperties();

            Assert.That(slime.transform.localScale.x, Is.EqualTo(slime.Properties.Scale).Within(1e-4f));
            Assert.That(slime.Rigidbody.mass, Is.EqualTo(75f).Within(0.01f));
        }

        /// <summary>Removed floors in the list of the film are skipped.</summary>
        [UnityTest]
        public IEnumerator FilmSkipsMissingFloors()
        {
            SlimeFilm film = World.GetComponent<SlimeEffects>().Film;
            film.SetSurfaces(new[] { null, Floor.GetComponent<MeshFilter>() });
            film.Cover(Vector3.zero, 0.5f, 1f, Color.green);

            yield return Run(0.2f);

            Assert.That(film.Holds(Floor.GetComponent<Collider>()), Is.True);
        }
    }
}
