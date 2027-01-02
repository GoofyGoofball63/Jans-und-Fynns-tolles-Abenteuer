using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Slimes.Tests
{
    /// <summary>Several slimes together and their surroundings: sticking, merging, stacking, walls, belts, players, quality.</summary>
    public sealed class SlimeWorldTests : SlimeSceneTest
    {
        /// <summary>
        /// Two touching slimes become one. The volume adds up, and the properties end up between both, closer to those
        /// of the larger one.
        /// </summary>
        [UnityTest]
        public IEnumerator TouchingSlimesMerge()
        {
            SlimeBody large = Spawn(Vector3.zero, 1f, 0f, 1f);
            SlimeBody small = Spawn(Vector3.right * 0.55f, 0.5f, 1f, 1f);

            yield return Until(() => World.Count == 1, 15f, "merging");

            Assert.That(World.Bodies[0], Is.SameAs(large), "the larger one remains");
            Assert.That(small == null, Is.True);
            Assert.That(large.Properties.Volume, Is.EqualTo(1.5f).Within(0.01f));
            Assert.That(large.Properties.Firmness, Is.InRange(0.1f, 0.4f));
            Assert.That(large.IsMerged, Is.True);
            Assert.That(CountOf(SlimeImpactKind.Merged, large), Is.EqualTo(1));
        }

        /// <summary>The foot follows an edge or a bump, and becomes level again on level ground.</summary>
        [UnityTest]
        public IEnumerator TheFootFollowsTheGround()
        {
            Box(new Vector3(-1f, 0.25f, 0f), new Vector3(2f, 0.5f, 2f));
            SlimeBody onEdge = Spawn(new Vector3(-0.15f, 0.55f, 0f));
            SlimeBody level = Spawn(new Vector3(4f, 0.05f, 0f));
            onEdge.Merges = level.Merges = false;

            yield return Run(2f);

            Assert.That(onEdge.IsGrounded, Is.True);
            Assert.That(GroundAt(onEdge, "GroundOuter0").x, Is.LessThan(-0.25f), "does not hang over the edge");
            Assert.That(GroundAt(onEdge, "GroundOuter1").x, Is.EqualTo(0f).Within(0.02f), "the other side lies on the box");
            Assert.That(GroundAt(level, "GroundMiddle").magnitude, Is.LessThan(0.001f));

            onEdge.Teleport(new Vector3(2f, 0.05f, 2f));
            yield return Run(1.5f);
            Assert.That(GroundAt(onEdge, "GroundOuter0").x, Is.EqualTo(0f).Within(0.01f));
        }

        /// <summary>A concave mesh stops and dents a slime like a box does, also where it is hollow.</summary>
        [UnityTest]
        public IEnumerator ConcaveMeshesPressAgainstSlimes()
        {
            GameObject wall = Box(new Vector3(1.5f, 1f, 0f), new Vector3(1f, 2f, 4f));
            Mesh shape = wall.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(wall.GetComponent<Collider>());
            yield return NextFrame();
            wall.AddComponent<MeshCollider>().sharedMesh = shape;
            SlimeBody slime = Spawn(Vector3.zero);
            slime.Merges = false;
            yield return Run(0.3f);

            slime.Launch(Vector3.right * 4f);
            yield return Run(2f);

            Assert.That(slime.transform.position.x, Is.InRange(0f, 0.75f), "sinks into the wall");
        }

        /// <summary>Reads what the shader gets to know about the ground.</summary>
        private Vector4 GroundAt(SlimeBody slime, string field)
        {
            object instance = typeof(SlimeWorld).GetMethod("GetInstance", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(World, new object[] { World.Bodies.ToList().IndexOf(slime) });
            return (Unity.Mathematics.float4)instance.GetType().GetField(field).GetValue(instance);
        }

        /// <summary>The volume stays the same in every single frame of a merge.</summary>
        [UnityTest]
        public IEnumerator VolumeIsConstantWhileMerging()
        {
            Spawn(Vector3.zero, 1f, 0.5f, 1f);
            Spawn(Vector3.right * 0.55f, 0.6f, 0.5f, 1f);
            Spawn(Vector3.left * 0.55f, 0.4f, 0.5f, 1f);

            yield return Until(() => World.Count == 1, 25f, "merging", () => Assert.That(TotalVolume(), Is.EqualTo(2f).Within(0.01f)));
        }

        /// <summary>Three ways to stay separate: switched off in the world, at the slime, or not sticky.</summary>
        [UnityTest]
        public IEnumerator NothingMergesWhenItMustNot([Values("world", "slime", "slick")] string reason)
        {
            float stickiness = reason == "slick" ? 0f : 1f;
            SlimeBody first = Spawn(Vector3.zero, 1f, 0.5f, stickiness);
            Spawn(Vector3.right * 0.55f, 0.5f, 0.5f, stickiness);
            World.Merging = reason != "world";
            first.Merges = reason != "slime";

            yield return Run(6f);

            Assert.That(World.Count, Is.EqualTo(2));
            Assert.That(CountOf(SlimeImpactKind.Merged), Is.Zero);
        }

        /// <summary>Slimes do not merge beyond the largest volume.</summary>
        [UnityTest]
        public IEnumerator MergingStopsAtTheLargestVolume()
        {
            Spawn(Vector3.zero, 5f, 0.5f, 1f);
            Spawn(Vector3.right * 1f, 4f, 0.5f, 1f);

            yield return Run(6f);

            Assert.That(World.Count, Is.EqualTo(2));
        }

        /// <summary>Whoever is grabbed while flowing into another slime stays separate, and nothing is lost.</summary>
        [UnityTest]
        public IEnumerator GrabbingInterruptsAMerge()
        {
            Spawn(Vector3.zero, 1f, 0.5f, 1f);
            SlimeBody small = Spawn(Vector3.right * 0.55f, 0.8f, 0.5f, 1f);
            yield return Until(() => small.Properties.Volume < 0.7f, 12f, "start of the merge");

            small.Grab(small.Center);
            yield return Run(1f, () => small.CarryTo(new Vector3(4f, 1.5f, 0f), Vector3.zero));

            Assert.That(World.Count, Is.EqualTo(2));
            Assert.That(TotalVolume(), Is.EqualTo(1.8f).Within(0.01f));
        }

        /// <summary>Pulling stuck slimes apart tears their bridge.</summary>
        [UnityTest]
        public IEnumerator PullingStuckSlimesApartTears()
        {
            World.Merging = false;
            Spawn(Vector3.zero, 1f, 0.5f, 1f);
            SlimeBody second = Spawn(Vector3.right * 0.55f, 1f, 0.5f, 1f);
            yield return Run(3f);
            Impacts.Clear();

            second.Grab(second.Center);
            yield return Until(() => CountOf(SlimeImpactKind.Torn) > 0, 4f, "tearing", () => second.CarryTo(new Vector3(4f, 1f, 0f), Vector3.zero));
        }

        /// <summary>Lifting one of two connected light slimes brings the other one along as a whole.</summary>
        [UnityTest]
        public IEnumerator ConnectedSlimesAreLiftedTogether()
        {
            World.Merging = false;
            SlimeBody first = Spawn(Vector3.zero, 0.8f, 0.5f, 1f);
            Spawn(Vector3.right * 0.5f, 0.5f, 0.5f, 1f);
            yield return Run(3f);
            World.Merging = true;

            SlimeBody lifted = first.TakeHandful(first.Center);
            lifted.Grab(lifted.Center);
            yield return Until(() => World.Count == 1, 5f, "uniting in the hand", () => lifted.CarryTo(Vector3.up * 1.5f, Vector3.zero));

            Assert.That(TotalVolume(), Is.EqualTo(1.3f).Within(0.01f));
        }

        /// <summary>A slime that rolls into another one reports a bump.</summary>
        [UnityTest]
        public IEnumerator CollisionReportsABump()
        {
            Spawn(Vector3.zero, stickiness: 0f);
            SlimeBody fast = Spawn(Vector3.left * 2f, stickiness: 0f);
            yield return Run(0.2f);

            fast.Launch(new Vector3(5f, 1f, 0f));

            yield return Until(() => CountOf(SlimeImpactKind.Bumped) > 0, 2f, "bump");
        }

        /// <summary>A slime dropped onto a cube stays up there.</summary>
        [UnityTest]
        public IEnumerator SlimesCanBeStacked()
        {
            World.Merging = false;
            SlimeBody lower = Spawn(Vector3.zero, 2f, 1f, 0.5f);
            lower.SetShape(Shape("Cube"));
            yield return Run(0.5f);
            SlimeBody upper = Spawn(Vector3.up * 0.8f, 0.4f, 1f, 0.5f);

            yield return Run(3f);

            Assert.That(upper.transform.position.y, Is.GreaterThan(0.3f));
            Assert.That(lower.IsGrounded, Is.True);
        }

        /// <summary>Thrown against a wall, a slime does not get through. All supported kinds of colliders count.</summary>
        [UnityTest]
        public IEnumerator WallsStopSlimes([Values(PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Capsule)] PrimitiveType kind)
        {
            GameObject wall = GameObject.CreatePrimitive(kind);
            wall.transform.position = new Vector3(2f, 0.5f, 0f);
            wall.transform.localScale = Vector3.one * 2f;
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.2f);

            slime.Launch(new Vector3(6f, 0.5f, 0f));
            yield return Run(1.5f);

            Assert.That(slime.Center.x < 1.2f || Mathf.Abs(slime.Center.z) > 0.9f, Is.True, slime.Center.ToString());
        }

        /// <summary>A press squeezes the slime and reports it.</summary>
        [UnityTest]
        public IEnumerator SqueezingIsReported()
        {
            SlimeBody slime = Spawn(Vector3.zero, firmness: 0.2f);
            GameObject left = Box(new Vector3(-1.2f, 0.5f, 0f), Vector3.one);
            GameObject right = Box(new Vector3(1.2f, 0.5f, 0f), Vector3.one);
            left.AddComponent<Rigidbody>().isKinematic = true;
            right.AddComponent<Rigidbody>().isKinematic = true;
            yield return Run(0.5f);
            Impacts.Clear();

            var highest = 0f;
            yield return Run(1.5f, () =>
            {
                float x = Mathf.MoveTowards(right.transform.position.x, 0.62f, 0.01f);
                right.GetComponent<Rigidbody>().MovePosition(new Vector3(x, 0.5f, 0f));
                left.GetComponent<Rigidbody>().MovePosition(new Vector3(-x, 0.5f, 0f));
                highest = Mathf.Max(highest, slime.Pressure);
            });

            Assert.That(highest, Is.GreaterThan(0.34f));
            Assert.That(CountOf(SlimeImpactKind.Squeezed, slime), Is.GreaterThan(0));
        }

        /// <summary>A belt carries slimes, wakes sleeping ones when it starts and stops again.</summary>
        [UnityTest]
        public IEnumerator BeltCarriesSlimes()
        {
            var belt = Floor.AddComponent<SlimeSurface>();
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Until(() => slime.Rigidbody.IsSleeping(), 8f, "sleep on the standing belt");
            Assert.That(slime.Surface, Is.SameAs(belt));

            belt.TargetSpeed = 2f;
            yield return Run(2.5f);
            Assert.That(belt.CurrentSpeed, Is.EqualTo(2f).Within(0.01f));
            Assert.That(slime.Velocity.z, Is.EqualTo(2f).Within(0.3f));

            belt.TargetSpeed = 0f;
            yield return Run(2f);
            Assert.That(slime.Velocity.magnitude, Is.LessThan(0.2f));

            belt.TargetSpeed = 2f;
            yield return Run(1f);
            belt.enabled = false;
            Assert.That(belt.CurrentSpeed, Is.Zero);
            Assert.That(belt.Velocity, Is.EqualTo(Vector3.zero));
        }

        /// <summary>On ice a slime slides much further than on ordinary ground.</summary>
        [UnityTest]
        public IEnumerator GripDecidesHowFarSlimesSlide()
        {
            Floor.SetActive(false);
            GameObject ground = Box(new Vector3(-10f, -0.5f, 0f), new Vector3(18f, 1f, 40f));
            GameObject ice = Box(new Vector3(10f, -0.5f, 0f), new Vector3(18f, 1f, 40f));
            Set(ice.AddComponent<SlimeSurface>(), "_grip", 0f);
            SlimeBody onGround = Spawn(new Vector3(-10f, 0f, 0f));
            SlimeBody onIce = Spawn(new Vector3(10f, 0f, 0f));
            yield return Run(0.5f);

            onGround.Launch(Vector3.forward * 4f);
            onIce.Launch(Vector3.forward * 4f);
            yield return Run(1f);

            Assert.That(onIce.transform.position.z, Is.GreaterThan(onGround.transform.position.z * 1.5f));
            Assert.That(ground, Is.Not.Null);
        }

        /// <summary>Players pass through carried slime, but not through slime that lies around.</summary>
        [UnityTest]
        public IEnumerator PlayersPassThroughHeldSlime()
        {
            var player = new GameObject("Player").AddComponent<CharacterController>();
            player.transform.position = new Vector3(5f, 1f, 0f);
            World.AddPlayer(player);
            World.AddPlayer(player);
            World.AddPlayer(null);
            SlimeBody slime = Spawn(Vector3.zero);
            Collider core = slime.GetComponent<Collider>();
            yield return Run(0.3f);
            Assert.That(Physics.GetIgnoreCollision(core, player), Is.False);

            slime.Grab(slime.Center);
            yield return Run(0.5f, () => slime.CarryTo(Vector3.up * 1.5f, Vector3.zero));
            Assert.That(Physics.GetIgnoreCollision(core, player), Is.True);

            slime.Release();
            yield return Run(2f);
            Assert.That(Physics.GetIgnoreCollision(core, player), Is.False, "landed slime is solid again");

            slime.Grab(slime.Center);
            yield return Run(0.2f, () => slime.CarryTo(Vector3.up * 1.5f, Vector3.zero));
            World.RemovePlayer(player);
            Assert.That(Physics.GetIgnoreCollision(core, player), Is.False, "a player who leaves is forgotten");
            World.RemovePlayer(player);
        }

        /// <summary>A walking player shoves slimes aside.</summary>
        [UnityTest]
        public IEnumerator PlayerPushesSlimes()
        {
            var player = new GameObject("Player").AddComponent<CharacterController>();
            player.transform.position = new Vector3(-1.5f, 1.05f, 0f);
            World.AddPlayer(player);
            SlimeBody slime = Spawn(Vector3.zero, 0.5f);
            yield return Run(0.5f);

            yield return Run(1f, () => player.Move(Vector3.right * (1.5f * Time.deltaTime)));

            Assert.That(slime.transform.position.x, Is.GreaterThan(0.1f));
        }

        /// <summary>Quality changes material and mesh. Distant slimes use simpler ones in automatic mode.</summary>
        [UnityTest]
        public IEnumerator QualityPicksMeshAndMaterial()
        {
            SlimeQualityProfile profile = World.Tuning.Quality;
            SlimeBody near = Spawn(Vector3.back * 3f);
            SlimeBody far = Spawn(new Vector3(0f, 0f, 18f), 0.2f);
            var renderer = near.GetComponent<MeshRenderer>();
            yield return Run(0.2f);
            Assert.That(renderer.sharedMaterial, Is.SameAs(profile.Get(SlimeQuality.High).Material));
            Assert.That(VerticesOf(far), Is.LessThan(VerticesOf(near)));

            World.Quality = SlimeQualityMode.Low;
            yield return Run(0.2f);
            Assert.That(World.Quality, Is.EqualTo(SlimeQualityMode.Low));
            Assert.That(renderer.sharedMaterial, Is.SameAs(profile.Get(SlimeQuality.Low).Material));

            World.Quality = SlimeQualityMode.Medium;
            yield return Run(0.2f);
            Assert.That(renderer.sharedMaterial, Is.SameAs(profile.Get(SlimeQuality.Medium).Material));

            World.Quality = SlimeQualityMode.High;
            yield return Run(0.2f);
            Assert.That(renderer.sharedMaterial, Is.SameAs(profile.Get(SlimeQuality.High).Material));
        }

        /// <summary>The world grows beyond its first capacity and survives slimes being removed in between.</summary>
        [UnityTest]
        public IEnumerator HundredSlimesCanComeAndGo()
        {
            World.Merging = false;
            var slimes = new List<SlimeBody>();
            for (var i = 0; i < 100; i++)
            {
                slimes.Add(Spawn(new Vector3(i % 10 - 5f, 0.1f, i / 10), 0.2f));
            }

            yield return Run(0.5f);
            Assert.That(World.Count, Is.EqualTo(100));

            for (var i = 0; i < 100; i += 2)
            {
                Object.Destroy(slimes[i].gameObject);
            }

            yield return Run(0.5f);
            Assert.That(World.Count, Is.EqualTo(50));
            for (var i = 1; i < 100; i += 2)
            {
                Vector3 position = slimes[i].transform.position;
                Assert.That(float.IsNaN(position.x) || position.y < -0.5f, Is.False, $"slime {i} at {position}");
            }
        }

        /// <summary>Switching the world off and on again keeps its slimes.</summary>
        [UnityTest]
        public IEnumerator WorldTakesItsSlimesBack()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            SlimeBody removed = Spawn(Vector3.right * 3f);
            yield return Run(0.2f);

            World.enabled = false;
            Assert.That(World.Count, Is.Zero);
            Assert.That(slime.IsGrounded, Is.False);
            Object.Destroy(removed.gameObject);
            yield return Run(0.1f);

            World.enabled = true;
            yield return Run(0.2f);
            Assert.That(World.Bodies.Single(), Is.SameAs(slime));
            Assert.That(slime.IsGrounded, Is.True);
        }

        /// <summary>Two worlds cannot draw correctly, so the second one complains.</summary>
        [UnityTest]
        public IEnumerator SecondWorldIsReported()
        {
            LogAssert.Expect(LogType.Error, new Regex("Two SlimeWorlds"));
            Object.Instantiate(Prefab("SlimeWorld"));
            yield return null;
        }

        /// <summary>A world without settings switches itself off instead of failing every frame.</summary>
        [UnityTest]
        public IEnumerator WorldWithoutTuningSwitchesItselfOff()
        {
            LogAssert.Expect(LogType.Error, new Regex("needs a SlimeTuning"));
            var broken = new GameObject("Broken").AddComponent<SlimeWorld>();
            Object.Instantiate(Prefab("Slime"), Vector3.zero, Quaternion.identity, broken.transform);
            yield return Run(0.1f);

            Assert.That(broken.enabled, Is.False);
            Assert.That(broken.Count, Is.Zero);
        }

        /// <summary>Listeners may destroy or create slimes while events are being reported.</summary>
        [UnityTest]
        public IEnumerator ListenersMayDestroyAndCreateSlimes()
        {
            SlimeBody doomed = Spawn(Vector3.up);
            Spawn(new Vector3(3f, 1f, 0f));
            var created = false;
            World.Impact += impact =>
            {
                if (impact.Kind == SlimeImpactKind.Landed && !created)
                {
                    created = true;
                    Object.DestroyImmediate(doomed.gameObject);
                    Spawn(new Vector3(-3f, 0f, 0f));
                }
            };

            yield return Until(() => created, 3f, "landing");
            yield return Run(0.5f);

            Assert.That(World.Count, Is.EqualTo(2));
        }

        /// <summary>Without a camera nothing is drawn, but the physics go on.</summary>
        [UnityTest]
        public IEnumerator WorksWithoutACamera()
        {
            Viewer.gameObject.SetActive(false);
            World.Viewer = null;
            SlimeBody slime = Spawn(Vector3.up);

            yield return Run(1f);

            Assert.That(slime.IsGrounded, Is.True);
        }

        /// <summary>Number of vertices a slime is currently drawn with.</summary>
        private static int VerticesOf(SlimeBody slime)
        {
            return slime.GetComponent<MeshFilter>().sharedMesh.vertexCount;
        }

        /// <summary>Sets a private number of a component.</summary>
        private static void Set(Object target, string field, float value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
