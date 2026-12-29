using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Slimes.Tests
{
    /// <summary>One slime on its own: falling, sleeping, being hit, held, stretched, divided and shown.</summary>
    public sealed class SlimeBodyTests : SlimeSceneTest
    {
        /// <summary>A slime falls, reports the landing once and comes to rest on the floor.</summary>
        [UnityTest]
        public IEnumerator FallsLandsAndFallsAsleep()
        {
            SlimeBody slime = Spawn(Vector3.up * 2f);
            var ownEvents = 0;
            slime.Impact += _ => ownEvents++;

            yield return Until(() => CountOf(SlimeImpactKind.Landed, slime) > 0, 3f, "landing");
            Assert.That(Impacts[0].Strength, Is.GreaterThan(3f));
            Assert.That(ownEvents, Is.GreaterThan(0), "the slime reports its own events too");

            yield return Until(() => slime.Rigidbody.IsSleeping(), 8f, "sleep");
            Assert.That(slime.IsGrounded, Is.True);
            Assert.That(slime.Ground.gameObject, Is.SameAs(Floor));
            Assert.That(slime.transform.position.y, Is.EqualTo(0f).Within(0.1f));
            Assert.That(slime.Velocity.magnitude, Is.LessThan(0.01f));
        }

        /// <summary>Firm slime bounces, soft slime stays where it lands.</summary>
        [UnityTest]
        public IEnumerator FirmSlimeBouncesHigherThanSoftSlime()
        {
            SlimeBody firm = Spawn(new Vector3(-3f, 2f, 0f), firmness: 1f, stickiness: 0f);
            SlimeBody soft = Spawn(new Vector3(3f, 2f, 0f), firmness: 0f, stickiness: 1f);
            yield return Until(() => CountOf(SlimeImpactKind.Landed, firm) > 0 && CountOf(SlimeImpactKind.Landed, soft) > 0, 3f, "landing");

            float firmTop = 0f, softTop = 0f;
            yield return Run(1f, () =>
            {
                firmTop = Mathf.Max(firmTop, firm.transform.position.y);
                softTop = Mathf.Max(softTop, soft.transform.position.y);
            });

            Assert.That(firmTop, Is.GreaterThan(softTop + 0.05f));
        }

        /// <summary>Size and mass follow from the volume.</summary>
        [UnityTest]
        public IEnumerator ConfigureChangesSizeMassAndColor()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            float mass = slime.Rigidbody.mass;
            SlimeProperties properties = slime.Properties;
            properties.Volume = 2f;
            properties.Color = Color.red;

            slime.Configure(properties);

            Assert.That(slime.Rigidbody.mass, Is.EqualTo(mass * 2f).Within(0.01f));
            Assert.That(slime.transform.localScale.x, Is.EqualTo(properties.Scale).Within(1e-4f));
            Assert.That(slime.Palette.Body, Is.EqualTo(Color.red));

            slime.SetPalette(new SlimePalette { Body = Color.blue, Deep = Color.black, Glow = Color.white });
            Assert.That(slime.Palette.Body, Is.EqualTo(Color.blue), "a palette replaces the derived colours");
            slime.Configure(properties);
            Assert.That(slime.Palette.Body, Is.EqualTo(Color.red), "a new mixture brings its own colours");
            yield return null;
        }

        /// <summary>A changed shape shows its own mesh in the next frame.</summary>
        [UnityTest]
        public IEnumerator SetShapeShowsTheNewMesh()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.1f);

            slime.SetShape(Shape("Mound"));
            yield return Run(0.1f);

            Assert.That(slime.Shape, Is.SameAs(Shape("Mound")));
            Assert.That(slime.GetComponent<MeshFilter>().sharedMesh.name, Does.Contain("Mound"));
        }

        /// <summary>A slime outside of a world explains what is wrong, and all commands stay harmless.</summary>
        [UnityTest]
        public IEnumerator SlimeWithoutWorldIsHarmless()
        {
            LogAssert.Expect(LogType.Error, new Regex("not a child of a SlimeWorld"));
            var slime = Object.Instantiate(Prefab("Slime"), Vector3.up, Quaternion.identity).GetComponent<SlimeBody>();

            slime.ApplyImpact(Vector3.zero, Vector3.up);
            slime.Launch(Vector3.up);
            slime.AddSquash(1f);
            slime.Grab(Vector3.zero);
            slime.Work(Vector3.right, 1f);
            slime.StopWork();
            slime.Release();
            slime.Join(null, Vector3.right);
            slime.Teleport(Vector3.up * 2f);
            slime.Drive = Vector3.right;
            slime.Face = new SlimeFacePose { Visible = 1f };
            slime.Merges = false;

            Assert.That(slime.IsHeld || slime.IsGrounded || slime.IsMass || slime.IsMerged, Is.False);
            Assert.That(slime.Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(slime.Drive, Is.EqualTo(Vector3.zero));
            Assert.That(slime.Pressure, Is.Zero);
            Assert.That(slime.Face.Visible, Is.Zero);
            Assert.That(slime.TryTearOff(out _), Is.False);
            Assert.That(slime.TrySplit(Vector3.right, out _), Is.False);
            Assert.That(slime.TakeHandful(Vector3.zero), Is.SameAs(slime));
            Object.Destroy(slime.gameObject);
            yield return null;
        }

        /// <summary>A poke moves the slime and is reported with its strength.</summary>
        [UnityTest]
        public IEnumerator PokeKnocksTheSlimeAway()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.5f);
            Impacts.Clear();

            slime.ApplyImpact(slime.Center - Vector3.right * 0.3f, Vector3.right * 3f);
            Assert.That(CountOf(SlimeImpactKind.Poked, slime), Is.EqualTo(1));
            Assert.That(Impacts[0].Strength, Is.EqualTo(3f).Within(1e-4f));

            yield return Run(0.4f);
            Assert.That(slime.transform.position.x, Is.GreaterThan(0.1f));
        }

        /// <summary>Stomping on a slime only squashes it.</summary>
        [UnityTest]
        public IEnumerator StompDoesNotMoveTheSlime()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(1f);

            slime.ApplyImpact(slime.Center + Vector3.up * 0.3f, Vector3.down * 4f);
            yield return Run(0.3f);

            Assert.That(slime.transform.position.magnitude, Is.LessThan(0.1f));
        }

        /// <summary>A launched slime flies, and a teleport does not count as a hard landing.</summary>
        [UnityTest]
        public IEnumerator LaunchFliesAndTeleportIsQuiet()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.5f);

            slime.Launch(new Vector3(0f, 6f, 0f));
            Assert.That(CountOf(SlimeImpactKind.Launched, slime), Is.EqualTo(1));
            yield return Run(0.2f);
            Assert.That(slime.transform.position.y, Is.GreaterThan(0.5f));
            Assert.That(slime.IsGrounded, Is.False);

            Impacts.Clear();
            slime.Teleport(new Vector3(5f, 0f, 0f));
            yield return Run(0.3f);
            Assert.That(slime.transform.position.x, Is.EqualTo(5f).Within(0.1f));
            Assert.That(CountOf(SlimeImpactKind.Landed, slime), Is.Zero);
        }

        /// <summary>A held slime follows the hand, and letting go reports how far it was stretched.</summary>
        [UnityTest]
        public IEnumerator GrabDragAndRelease()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.5f);

            slime.Grab(slime.Center);
            slime.Grab(slime.Center);
            Assert.That(CountOf(SlimeImpactKind.Grabbed, slime), Is.EqualTo(1), "only the first grab counts");
            Assert.That(slime.IsHeld, Is.True);
            yield return Run(1.5f, () => slime.DragTo(new Vector3(0f, 2f, 0f)));
            Assert.That(slime.Center.y, Is.GreaterThan(1f));

            slime.Release();
            slime.Release();
            Assert.That(CountOf(SlimeImpactKind.Released, slime), Is.EqualTo(1));
            Assert.That(slime.IsHeld, Is.False);
            yield return Until(() => slime.IsGrounded, 3f, "falling down again");
        }

        /// <summary>Carrying keeps the middle of the slime at the given point.</summary>
        [UnityTest]
        public IEnumerator CarryToHoldsTheCenter()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.5f);
            var target = new Vector3(1f, 1.5f, 0f);

            slime.Grab(slime.Center);
            yield return Run(1f, () => slime.CarryTo(target, Vector3.zero));

            Assert.That(Vector3.Distance(slime.Center, target), Is.LessThan(0.15f));
        }

        /// <summary>Tearing in half keeps the volume, and both halves are equal.</summary>
        [UnityTest]
        public IEnumerator SplitGivesTwoEqualHalves()
        {
            SlimeBody slime = Spawn(Vector3.up * 2f);
            slime.Grab(slime.Center);
            Assert.That(slime.CanSplit, Is.True);
            yield return Run(1.2f, () =>
            {
                slime.CarryTo(new Vector3(0f, 2.4f, 0f), Vector3.zero);
                slime.Work(Vector3.right, 2f);
            });

            Assert.That(slime.TrySplit(Vector3.right, out SlimeBody other), Is.True);

            Assert.That(slime.Properties.Volume, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(other.Properties.Volume, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(other.Center.x, Is.GreaterThan(slime.Center.x));
            Assert.That(CountOf(SlimeImpactKind.Torn, slime), Is.EqualTo(1));

            slime.Join(other, Vector3.right);
            Assert.That(slime.Properties.Volume, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(CountOf(SlimeImpactKind.Merged, slime), Is.EqualTo(1));
            yield return Run(0.1f);
            Assert.That(other == null, Is.True, "the other half is gone");
            Assert.That(World.Count, Is.EqualTo(1));
        }

        /// <summary>Halves do not end up behind a wall.</summary>
        [UnityTest]
        public IEnumerator SplitStopsInFrontOfWalls()
        {
            Box(new Vector3(0.75f, 2f, 0f), new Vector3(0.2f, 4f, 4f));
            SlimeBody slime = Spawn(Vector3.up * 1.5f);
            slime.Grab(slime.Center);

            Assert.That(slime.TrySplit(Vector3.right, out SlimeBody other), Is.True);

            Assert.That(other.Center.x, Is.LessThan(0.65f));
            yield return null;
        }

        /// <summary>Only slime that is held, merges and is large enough can be torn.</summary>
        [UnityTest]
        public IEnumerator SplitNeedsAHandAndEnoughSlime()
        {
            SlimeBody free = Spawn(Vector3.zero);
            SlimeBody tiny = Spawn(Vector3.right * 3f, 0.05f);
            tiny.Grab(tiny.Center);

            Assert.That(free.TrySplit(Vector3.right, out _), Is.False);
            Assert.That(tiny.TrySplit(Vector3.right, out _), Is.False);
            free.Join(free, Vector3.right);
            free.Join(null, Vector3.right);
            Assert.That(World.Count, Is.EqualTo(2));
            yield return null;
        }

        /// <summary>Slime above the limit cannot be lifted; a handful comes off and nothing gets lost.</summary>
        [UnityTest]
        public IEnumerator HandfulComesOffAMass()
        {
            SlimeBody mass = Spawn(Vector3.zero, 4f);
            yield return Run(0.3f);
            Assert.That(mass.IsMass, Is.True);

            SlimeBody piece = mass.TakeHandful(mass.Center + Vector3.up);

            Assert.That(piece, Is.Not.SameAs(mass));
            Assert.That(piece.Properties.Volume, Is.EqualTo(World.Tuning.Handful).Within(1e-4f));
            Assert.That(TotalVolume(), Is.EqualTo(4f).Within(1e-3f));
        }

        /// <summary>Pulling at a mass tears off a piece that is then in the hand.</summary>
        [UnityTest]
        public IEnumerator PullingAtAMassTearsOffAPiece()
        {
            SlimeBody mass = Spawn(Vector3.zero, 4f);
            yield return Run(0.5f);
            Vector3 top = mass.Center + Vector3.up * 0.4f;

            mass.Grab(top);
            Assert.That(mass.TryTearOff(out _), Is.False, "the hand has not moved yet");
            mass.DragTo(top + Vector3.up * 2f);
            Assert.That(mass.TryTearOff(out SlimeBody piece), Is.True);

            Assert.That(piece.IsHeld, Is.True);
            Assert.That(mass.IsHeld, Is.False);
            Assert.That(TotalVolume(), Is.EqualTo(4f).Within(1e-3f));
        }

        /// <summary>A held mass stays on the ground, no matter how hard somebody pulls.</summary>
        [UnityTest]
        public IEnumerator MassCannotBeLifted()
        {
            SlimeBody mass = Spawn(Vector3.zero, 4f);
            yield return Run(0.5f);

            mass.Grab(mass.Center);
            yield return Run(1f, () => mass.DragTo(Vector3.up * 5f));

            Assert.That(mass.transform.position.y, Is.LessThan(0.2f));
        }

        /// <summary>Squashing and kneading are visible in the data for the shader and fade away again.</summary>
        [UnityTest]
        public IEnumerator SquashIsShownAndFades()
        {
            SlimeBody slime = Spawn(Vector3.zero, firmness: 1f);
            yield return Run(1.5f);
            float before = ShownSquash(slime);

            slime.AddSquash(-3f);
            var lowest = 0f;
            yield return Run(0.3f, () => lowest = Mathf.Min(lowest, ShownSquash(slime)));
            Assert.That(lowest, Is.LessThan(before - 0.05f));

            yield return Run(4f);
            Assert.That(ShownSquash(slime), Is.EqualTo(before).Within(0.02f));
        }

        /// <summary>Disabling a held slime lets go of it, and enabling brings it back into the world.</summary>
        [UnityTest]
        public IEnumerator DisablingRemovesTheSlimeFromTheWorld()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            SlimeBody last = Spawn(Vector3.right * 3f);
            slime.Grab(slime.Center);

            slime.gameObject.SetActive(false);
            Assert.That(World.Bodies.Single(), Is.SameAs(last));
            Assert.That(slime.IsHeld, Is.False);
            yield return Run(0.1f);

            slime.gameObject.SetActive(true);
            yield return Run(0.1f);
            Assert.That(World.Count, Is.EqualTo(2));
            Assert.That(slime.IsGrounded, Is.True);
        }

        /// <summary>Squash the shader received in the last frame.</summary>
        private float ShownSquash(SlimeBody slime)
        {
            object instances = typeof(SlimeWorld).GetMethod("GetInstance", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(World, new object[] { World.Bodies.ToList().IndexOf(slime) });
            return Peek<Unity.Mathematics.float4>(instances, "Middle").w;
        }
    }
}
