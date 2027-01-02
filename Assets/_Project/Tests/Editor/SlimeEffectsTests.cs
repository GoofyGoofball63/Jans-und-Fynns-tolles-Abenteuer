using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Slimes.Tests
{
    /// <summary>Slime film, droplets and sounds.</summary>
    public sealed class SlimeEffectsTests : SlimeSceneTest
    {
        private SlimeFilm Film => World.GetComponent<SlimeEffects>().Film;

        /// <summary>A landing wets a floor that belongs to the film and throws droplets.</summary>
        [UnityTest]
        public IEnumerator LandingLeavesFilmAndDroplets()
        {
            Film.SetSurfaces(new[] { Floor.GetComponent<MeshFilter>() });
            Assert.That(Film.Holds(Floor.GetComponent<Collider>()), Is.True);
            Spawn(Vector3.up * 3f, firmness: 0f);

            var droplets = 0;
            yield return Until(() => droplets > 0, 3f, "splash", () => droplets = Mathf.Max(droplets, Droplets(Film)));
            yield return Run(0.5f);

            Assert.That(WettestPixel(Film), Is.GreaterThan(0.1f));
        }

        /// <summary>The film dries and is gone after a while.</summary>
        [UnityTest]
        public IEnumerator FilmDries()
        {
            Film.SetSurfaces(new[] { Floor.GetComponent<MeshFilter>() });
            Film.Splat(Vector3.zero, 0.5f, Color.green);
            yield return Run(0.2f);
            float fresh = WettestPixel(Film);
            Assert.That(fresh, Is.GreaterThan(0.1f));

            yield return Run(18f);

            Assert.That(WettestPixel(Film), Is.LessThan(fresh * 0.2f));
        }

        /// <summary>Slime outside of the area is ignored.</summary>
        [UnityTest]
        public IEnumerator FilmIgnoresPlacesOutsideOfItsArea()
        {
            Film.Cover(new Vector3(500f, 0f, 0f), 1f, 1f, Color.green);
            Film.Cover(new Vector3(0f, 0f, -500f), 1f, 1f, Color.green);

            Assert.That(Peek<int>(Film, "_stampCount"), Is.Zero);
            Film.Cover(Vector3.zero, 1f, 1f, Color.green);
            Assert.That(Peek<int>(Film, "_stampCount"), Is.EqualTo(1));
            yield return null;
        }

        /// <summary>A wall gets dirty where a slime hits it. The smear belongs to the wall and dries.</summary>
        [UnityTest]
        public IEnumerator HitWallGetsSmearedAndDries()
        {
            var smears = World.GetComponentInChildren<SlimeSmears>();
            Film.SetSurfaces(new[] { Floor.GetComponent<MeshFilter>() });
            GameObject wall = Box(new Vector3(0f, 1.5f, 2f), new Vector3(4f, 3f, 0.2f));
            // Otherwise physics finds the new box at the origin for one more step.
            Physics.SyncTransforms();
            SlimeBody slime = Spawn(Vector3.up * 0.5f);
            yield return Run(0.5f);
            Assert.That(smears.Count, Is.Zero, "smears without a touch");

            slime.Launch(new Vector3(0f, 3f, 7f));
            yield return Until(() => smears.Count > 0, 2f, "smear on the wall");

            Object.Destroy(slime.gameObject);
            yield return Run(1f);
            int count = smears.Count;
            Assert.That(count, Is.InRange(1, 12));
            yield return Run(15f);
            Assert.That(smears.Count, Is.Zero, "does not dry");

            smears.Add(wall.GetComponent<Collider>(), new Vector3(0f, 1f, 1.9f), Vector3.back, 0.3f, Color.green);
            Object.Destroy(wall);
            yield return Run(0.1f);
            Assert.That(smears.Count, Is.Zero, "remembers a destroyed wall");
        }

        /// <summary>Touching the same place keeps one smear wet. Many places are limited, and objects without a mesh stay clean.</summary>
        [UnityTest]
        public IEnumerator SmearsDoNotPileUp()
        {
            var smears = World.GetComponentInChildren<SlimeSmears>();
            var wall = Box(new Vector3(0f, 1.5f, 2f), new Vector3(400f, 3f, 0.2f)).GetComponent<Collider>();
            for (var i = 0; i < 20; i++)
            {
                smears.Add(wall, new Vector3(0f, 1f, 1.9f), Vector3.back, 0.3f, Color.green);
            }

            Assert.That(smears.Count, Is.EqualTo(1));
            for (var i = 0; i < 300; i++)
            {
                smears.Add(wall, new Vector3(i * 0.5f - 75f, 1f, 1.9f), Vector3.back, 0.3f, Color.green);
            }

            int full = smears.Count;
            Assert.That(full, Is.LessThan(100));
            smears.Add(new GameObject("Invisible").AddComponent<BoxCollider>(), Vector3.zero, Vector3.up, 0.3f, Color.green);
            Assert.That(smears.Count, Is.EqualTo(full));
            yield return Run(0.1f);
        }

        /// <summary>Droplets fly, land and disappear. Their number is limited.</summary>
        [UnityTest]
        public IEnumerator DropletsAreLimitedAndDisappear()
        {
            Film.Spray(Vector3.up, 0.1f, 1f, 5000, 1f, Color.green);
            Film.Drip(Vector3.up, Vector3.zero, 0.02f, Color.green);
            Assert.That(Droplets(Film), Is.EqualTo(512));

            yield return Run(3f);

            Assert.That(Droplets(Film), Is.Zero);
        }

        /// <summary>A switched off film ignores everything.</summary>
        [UnityTest]
        public IEnumerator DisabledFilmIsHarmless()
        {
            SlimeFilm film = Film;
            film.enabled = false;

            film.Cover(Vector3.zero, 1f, 1f, Color.green);
            film.Spray(Vector3.zero, 0.1f, 1f, 5, 1f, Color.green);
            film.Drip(Vector3.zero, Vector3.zero, 0.1f, Color.green);
            Assert.That(Droplets(film), Is.Zero);

            film.enabled = true;
            film.Drip(Vector3.up, Vector3.zero, 0.1f, Color.green);
            Assert.That(Droplets(film), Is.EqualTo(1));
            yield return null;
        }

        /// <summary>A film without materials says so and switches itself off.</summary>
        [UnityTest]
        public IEnumerator FilmWithoutMaterialsIsReported()
        {
            LogAssert.Expect(LogType.Error, new Regex("SlimeFilm needs its materials"));

            var film = new GameObject("Broken Film").AddComponent<SlimeFilm>();

            Assert.That(film.enabled, Is.False);
            yield return null;
        }

        /// <summary>A belt has a film of its own, which moves along with it.</summary>
        [UnityTest]
        public IEnumerator BeltMovesItsOwnFilm()
        {
            var belt = Floor.AddComponent<SlimeSurface>();
            belt.TargetSpeed = 2f;
            GameObject second = Object.Instantiate(Film.gameObject, World.transform);
            second.SetActive(false);
            var beltFilm = second.GetComponent<SlimeFilm>();
            Set(beltFilm, "_belt", belt);
            Set(belt, "_film", beltFilm);
            beltFilm.SetSurfaces(new[] { Floor.GetComponent<MeshFilter>() });
            second.SetActive(true);
            Assert.That(belt.Film, Is.SameAs(beltFilm));

            Spawn(Vector3.up);
            yield return Run(2f);

            Assert.That(Peek<Vector2>(beltFilm, "_scroll").y, Is.GreaterThan(1f));
            Assert.That(WettestPixel(beltFilm), Is.GreaterThan(0.1f));
            Assert.That(WettestPixel(Film), Is.LessThan(0.01f), "the film of the scene stays clean");
        }

        /// <summary>Every event passes through the effects without errors, with and without a film.</summary>
        [UnityTest]
        public IEnumerator EveryEventIsHandled([Values] bool withFilm)
        {
            Film.SetSurfaces(new[] { Floor.GetComponent<MeshFilter>() });
            World.GetComponent<SlimeEffects>().Film = withFilm ? Film : null;
            SlimeBody slime = Spawn(Vector3.zero, firmness: 0f);
            yield return Run(0.3f);

            foreach (SlimeImpactKind kind in System.Enum.GetValues(typeof(SlimeImpactKind)))
            {
                foreach (float strength in new[] { 0.1f, 2f, 8f })
                {
                    Raise(new SlimeImpact(kind, slime, slime.Center, strength));
                }
            }

            yield return Run(0.3f);
            Assert.That(World.Count, Is.EqualTo(1));
        }

        /// <summary>Slime that is pulled out to a strand drips, and the strand falls apart when it tears.</summary>
        [UnityTest]
        public IEnumerator StrandsDrip()
        {
            SlimeBody slime = Spawn(Vector3.up * 2f, firmness: 1f);
            slime.Grab(slime.Center);
            var dripped = 0;
            yield return Run(1.5f, () =>
            {
                slime.CarryTo(Vector3.up * 2.5f, Vector3.zero);
                slime.Work(Vector3.right, 2f);
                dripped = Mathf.Max(dripped, Droplets(Film));
            });
            Assert.That(dripped, Is.GreaterThan(0));

            int before = Droplets(Film);
            Assert.That(slime.TrySplit(Vector3.right, out _), Is.True);
            Assert.That(Droplets(Film), Is.GreaterThanOrEqualTo(before + 6));
        }

        /// <summary>A hard landing is heard at the place where it happens.</summary>
        [UnityTest]
        public IEnumerator LandingIsHeard()
        {
            SlimeBody slime = Spawn(new Vector3(1f, 2f, 0f));

            yield return Until(() => CountOf(SlimeImpactKind.Landed, slime) > 0, 3f, "landing");

            AudioSource voice = Voices().Single(source => source.clip != null);
            Assert.That(voice.clip.name, Does.Contain("Land"));
            Assert.That(voice.volume, Is.GreaterThan(0f));
            Assert.That(Vector3.Distance(voice.transform.position, slime.transform.position), Is.LessThan(0.5f));
        }

        /// <summary>Quiet, distant and too frequent events do not take up a voice.</summary>
        [UnityTest]
        public IEnumerator UnimportantSoundsAreSkipped()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.3f);

            Raise(new SlimeImpact(SlimeImpactKind.Landed, slime, Vector3.zero, 0.5f));
            Raise(new SlimeImpact(SlimeImpactKind.Landed, slime, Vector3.right * 200f, 6f));
            Assert.That(Voices().Count(source => source.clip != null), Is.Zero);

            for (var i = 0; i < 5; i++)
            {
                Raise(new SlimeImpact(SlimeImpactKind.Kneaded, slime, Vector3.zero, 1f));
            }

            Assert.That(Voices().Count(source => source.clip != null), Is.EqualTo(1));
        }

        /// <summary>A slime with its own sound set replaces the usual sounds; an empty set makes it silent.</summary>
        [UnityTest]
        public IEnumerator OwnSoundSetReplacesTheUsualOne()
        {
            SlimeBody slime = Spawn(Vector3.zero);
            yield return Run(0.3f);
            var silent = ScriptableObject.CreateInstance<SlimeSoundSet>();

            slime.SetSounds(silent);
            Assert.That(slime.Sounds, Is.SameAs(silent));
            slime.ApplyImpact(Vector3.zero, Vector3.up);
            Assert.That(Voices().Any(source => source.clip != null), Is.False);

            slime.SetSounds(null);
            slime.ApplyImpact(Vector3.zero, Vector3.up);
            Assert.That(Voices().Any(source => source.clip != null), Is.True);
        }

        /// <summary>A stomp sounds like a landing. Large slimes sound lower than small ones.</summary>
        [UnityTest]
        public IEnumerator StrengthAndSizeChangeTheSound()
        {
            SlimeBody small = Spawn(Vector3.left * 2f, 0.1f);
            SlimeBody large = Spawn(Vector3.right * 2f, 8f);
            yield return Run(0.5f);

            Raise(new SlimeImpact(SlimeImpactKind.Poked, small, small.Center, 3f));
            yield return Run(0.1f);
            Raise(new SlimeImpact(SlimeImpactKind.Poked, large, large.Center, 3f));

            AudioSource[] used = Voices().Where(source => source.clip != null).ToArray();
            Assert.That(used.All(source => source.clip.name.Contains("Land")), Is.True);
            AudioSource high = used.OrderBy(source => Vector3.Distance(source.transform.position, small.Center)).First();
            AudioSource low = used.OrderBy(source => Vector3.Distance(source.transform.position, large.Center)).First();
            Assert.That(high.pitch, Is.GreaterThan(low.pitch));
        }

        /// <summary>Reports an event as if the simulation had done it.</summary>
        private void Raise(SlimeImpact impact)
        {
            typeof(SlimeWorld).GetMethod("Raise", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(World, new object[] { impact });
        }

        /// <summary>All audio sources the world can use.</summary>
        private AudioSource[] Voices()
        {
            return World.GetComponentsInChildren<AudioSource>();
        }

        /// <summary>Number of droplets in the air.</summary>
        private static int Droplets(SlimeFilm film)
        {
            return Peek<int>(film, "_dropletCount");
        }

        /// <summary>Largest height in the film map. Reads it back from the graphics card in a smaller size.</summary>
        private static float WettestPixel(SlimeFilm film)
        {
            var map = Peek<RenderTexture>(film, "_film");
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = map;
            var copy = new Texture2D(map.width, map.height, TextureFormat.RGBAHalf, false, true);
            copy.ReadPixels(new Rect(0f, 0f, map.width, map.height), 0, 0);
            RenderTexture.active = before;
            float wettest = copy.GetPixels().Max(pixel => pixel.a);
            Object.Destroy(copy);
            return wettest;
        }
    }
}
