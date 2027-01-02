using System.Collections.Generic;
using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Leaves slime wherever a body touches something: under resting slimes, along their way, where
    /// they take off or land, and on walls and objects they hit. Splashes on hard impacts and drips while held up. Works for all slimes of a world.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30)]
    [RequireComponent(typeof(SlimeWorld))]
    public sealed class SlimeEffects : MonoBehaviour
    {
        private const float RefreshInterval = 0.5f;
        private const float RefreshDistance = 0.05f;
        private const float MinSplashSpeed = 1.5f;
        private const float FullSplashSpeed = 6.5f;
        private const int MaxDripsPerFrame = 6;
        // Average seconds between drops from a strand and from the loose end of a torn one, and drops left when it tears.
        private const float StrandDripInterval = 0.25f;
        private const float LooseEndDripInterval = 0.12f;
        private const int StrandBeads = 6;
        // Radius of a smear for a slime of scale 1: after a gentle touch and after a hard hit.
        private const float TouchRadius = 0.28f;
        private const float HitRadius = 0.62f;
        // Steeper surfaces never show the film on the floor.
        private const float FilmSlope = 0.7f;

        [Tooltip("The film on the floor. Without one there are neither puddles nor drops.")]
        [SerializeField] private SlimeFilm _film;
        [Tooltip("Slime on walls and objects, and on floors without a film. Without it they stay clean.")]
        [SerializeField] private SlimeSmears _smears;
        [Tooltip("Radius of the film for a resting slime of scale 1. The body itself is about 0.62.")]
        [SerializeField, Min(0f)] private float _radius = 0.66f;
        [Tooltip("Droplets for a hard landing. Runny slime splashes more, firm slime less.")]
        [SerializeField, Range(0, 40)] private int _landingDroplets = 18;
        [SerializeField, Range(0, 20)] private int _launchDroplets = 6;
        [Tooltip("For pokes, bumps, tearing and letting go.")]
        [SerializeField, Range(0, 20)] private int _touchDroplets = 5;
        [Tooltip("Drops per second lost by runny slime while it moves fast or hangs in the air.")]
        [SerializeField, Range(0f, 10f)] private float _drips = 2.5f;

        private SlimeWorld _world;

        public SlimeFilm Film
        {
            get => _film;
            set => _film = value;
        }

        /// <summary>Finds the world whose slimes get the effects.</summary>
        private void Awake()
        {
            _world = GetComponent<SlimeWorld>();
        }

        /// <summary>Starts listening to the events of all slimes.</summary>
        private void OnEnable()
        {
            _world.Impact += OnImpact;
        }

        /// <summary>Stops listening. Film and droplets stay until they dry.</summary>
        private void OnDisable()
        {
            _world.Impact -= OnImpact;
        }

        /// <summary>Leaves a trail behind every slime on the ground and lets moving or carried ones drip.</summary>
        private void LateUpdate()
        {
            SmearContacts();
            if (_film == null)
            {
                return;
            }

            float time = Time.time;
            float dripChance = _drips * Time.deltaTime;
            var drips = 0;
            for (var i = 0; i < _world.Count; i++)
            {
                SlimeBody body = _world.Bodies[i];
                SlimeCore core = _world.GetCore(i);
                Vector3 position = core.Position;
                if (core.Awake && drips < MaxDripsPerFrame)
                {
                    float effort = Mathf.Clamp01(((Vector3)core.Velocity).magnitude * 0.3f) + (core.Held && !core.Grounded ? 1f : 0f);
                    if (Random.value < dripChance * effort * (1.2f - core.Firmness))
                    {
                        drips++;
                        Drip(body, in core);
                    }
                }

                if (core.Held && time >= body.FilmMark.NextDrip)
                {
                    DripFromStrand(body, in core);
                }

                if (!core.Grounded)
                {
                    continue;
                }

                bool moved = (position - body.FilmMark.Position).sqrMagnitude > RefreshDistance * RefreshDistance;
                if (moved || time >= body.FilmMark.NextRefresh)
                {
                    bool onFilm = OnFilm(body);
                    if (!onFilm && (_smears == null || body.Surface != null))
                    {
                        continue;
                    }

                    // Spread over several frames, even if all slimes were created at once.
                    body.FilmMark.NextRefresh = time + RefreshInterval * Random.Range(0.7f, 1f);
                    body.FilmMark.Position = position;
                    // Squashed slime is wider, and so is what it leaves behind.
                    float width = 1f / Mathf.Sqrt(Mathf.Clamp(1f + _world.GetInstance(i).Middle.w, 0.4f, 1.5f));
                    if (!onFilm)
                    {
                        // For example the seat of a bench.
                        _smears.Add(body.Ground, position, Vector3.up, _radius * width * core.Scale, body.Palette.Body);
                        continue;
                    }

                    SlimeFilm film = FilmOf(body);
                    film.Cover(position, _radius * width * core.Scale, 1f, body.Palette.Body);
                    if (film != _film)
                    {
                        Ooze(film, body, in core);
                    }
                }
            }
        }

        /// <summary>Leaves slime on walls and objects. The harder the hit, the larger the smear.</summary>
        private void SmearContacts()
        {
            List<SlimeContact> contacts = _world.Contacts;
            for (var i = 0; i < contacts.Count && _smears != null; i++)
            {
                SlimeContact contact = contacts[i];
                if (contact.Body == null || contact.Other == null || (contact.Normal.y > FilmSlope && _film != null && _film.Holds(contact.Other)))
                {
                    continue;
                }

                float strength = Mathf.InverseLerp(MinSplashSpeed * 0.5f, FullSplashSpeed, contact.Speed);
                _smears.Add(contact.Other, contact.Point, contact.Normal, Mathf.Lerp(TouchRadius, HitRadius, strength) * contact.Body.Scale, contact.Body.Palette.Body);
            }

            contacts.Clear();
        }

        /// <summary>
        /// A belt takes the slime along with the puddle below it, so it would never leave a trail. Here it
        /// creeps out behind the body instead.
        /// </summary>
        private void Ooze(SlimeFilm film, SlimeBody body, in SlimeCore core)
        {
            Vector3 back = -Vector3.ClampMagnitude(core.GroundVelocity, 1f) * Random.Range(0f, 1.5f);
            Vector2 aside = Random.insideUnitCircle * 0.35f;
            var offset = new Vector3(back.x + aside.x, 0f, back.z + aside.y);
            film.Cover((Vector3)core.Position + offset * core.Scale, Random.Range(0.2f, 0.42f) * core.Scale, Random.Range(0.5f, 0.95f), body.Palette.Body);
        }

        /// <summary>Film a slime leaves its trail on: that of its surface, such as a belt, or that of the scene.</summary>
        private SlimeFilm FilmOf(SlimeBody body)
        {
            return body.Surface != null && body.Surface.Film != null ? body.Surface.Film : _film;
        }

        /// <summary>Shows an event with splats and droplets. Runny slime spills more than firm slime.</summary>
        private void OnImpact(SlimeImpact impact)
        {
            if (_film == null)
            {
                return;
            }

            SlimeBody body = impact.Body;
            SlimeFilm film = FilmOf(body);
            float scale = body.Scale;
            float runny = Mathf.Lerp(1.4f, 0.6f, body.Properties.Firmness);
            Color color = body.Palette.Body;
            switch (impact.Kind)
            {
                case SlimeImpactKind.Landed:
                    Splash(body, impact.Strength, runny, color);
                    break;
                case SlimeImpactKind.Launched:
                    if (OnFilm(body))
                    {
                        film.Splat(impact.Point, _radius * scale, color);
                    }

                    _film.Spray(impact.Point, _radius * 0.6f * scale, 0.35f, Mathf.RoundToInt(_launchDroplets * runny), scale, color);
                    break;
                case SlimeImpactKind.Bumped:
                    if (impact.Strength > MinSplashSpeed)
                    {
                        _film.Spray(impact.Point, 0.03f, Mathf.Clamp01(impact.Strength / FullSplashSpeed), Mathf.RoundToInt(_touchDroplets * runny), scale * 0.7f, color);
                    }

                    break;
                case SlimeImpactKind.Torn when BreakStrand(body, color):
                    break;
                case SlimeImpactKind.Poked:
                case SlimeImpactKind.Torn:
                case SlimeImpactKind.Released:
                    _film.Spray(impact.Point, 0.03f, Mathf.Clamp01(impact.Strength * 0.3f), Mathf.RoundToInt(_touchDroplets * runny), scale * 0.8f, color);
                    break;
            }
        }

        /// <summary>Splat and flying droplets of a landing. Gentle landings leave neither.</summary>
        private void Splash(SlimeBody body, float fallSpeed, float runny, Color color)
        {
            if (fallSpeed < MinSplashSpeed)
            {
                return;
            }

            float scale = body.Scale;
            float strength = Mathf.InverseLerp(MinSplashSpeed, FullSplashSpeed, fallSpeed);
            Vector3 position = body.transform.position;
            if (OnFilm(body))
            {
                FilmOf(body).Splat(position, _radius * Mathf.Lerp(1f, 1.2f, strength) * scale, color);
            }

            _film.Spray(position, _radius * 0.85f * scale, strength,
                Mathf.CeilToInt(_landingDroplets * runny * Mathf.Lerp(0.3f, 1f, strength)), scale, color);
        }

        /// <summary>Lets a single drop fall from the side of a slime.</summary>
        private void Drip(SlimeBody body, in SlimeCore core)
        {
            Vector2 around = Random.insideUnitCircle.normalized * (SlimeBody.SoftRadius * 0.8f * core.Scale);
            var offset = new Vector3(around.x, core.Scale * (core.Grounded ? 0.3f : 0.05f), around.y);
            float radius = Random.Range(0.018f, 0.04f) * core.Scale;
            _film.Drip((Vector3)core.Position + offset, (Vector3)core.Velocity * 0.4f, radius, body.Palette.Body);
        }

        /// <summary>Lets a drop fall from the lowest part of a drawn out strand. Does nothing without one.</summary>
        private void DripFromStrand(SlimeBody body, in SlimeCore core)
        {
            SlimeVisual visual = _world.GetVisual(body.Index);
            Vector4 lobes = visual.Lobes;
            if (lobes.x < 0.6f || visual.Reaching)
            {
                return;
            }

            // Between two lobes the middle hangs lowest, otherwise the loose end.
            bool joined = visual.Strand.w > 0.5f;
            body.FilmMark.NextDrip = Time.time + (joined ? StrandDripInterval : LooseEndDripInterval) * Random.Range(0.5f, 1.5f);
            float along = joined ? Random.Range(-0.3f, 0.3f) * lobes.y : lobes.y * 0.95f;
            Vector3 offset = body.transform.rotation * ((Vector3)visual.Strand.xyz * along) + Vector3.down * (lobes.w + lobes.z);
            float radius = Random.Range(0.02f, 0.04f) * core.Scale;
            _film.Drip(body.Center + offset * core.Scale, (Vector3)core.Velocity * 0.4f, radius, body.Palette.Body);
        }

        /// <summary>A torn strand falls apart into drops that fall down one after the other.</summary>
        /// <returns>False if the slime was torn in another way, without a strand.</returns>
        private bool BreakStrand(SlimeBody body, Color color)
        {
            if (body.Index < 0)
            {
                return false;
            }

            SlimeVisual visual = _world.GetVisual(body.Index);
            Vector4 lobes = visual.Lobes;
            if (lobes.x < 0.6f || visual.Strand.w > 0.5f)
            {
                return false;
            }

            float scale = body.Scale;
            Vector3 way = body.transform.rotation * ((Vector3)visual.Strand.xyz * (lobes.y * scale));
            Vector3 middle = body.Center + way + Vector3.down * (lobes.w * scale);
            for (var i = 0; i < StrandBeads; i++)
            {
                // Seen from the middle to both sides, up to where the strand gets thick.
                float along = ((i + Random.Range(0.2f, 0.8f)) / StrandBeads * 2f - 1f) * 0.4f;
                Vector3 position = middle + way * along + Vector3.up * (lobes.w * scale * along * along * 3f);
                _film.Drip(position, Vector3.down * Random.Range(0f, 0.5f), Random.Range(0.014f, 0.034f) * scale, color);
            }

            return true;
        }

        /// <summary>True if the ground can hold a trail. The answer is stored until ground or film change.</summary>
        private bool OnFilm(SlimeBody body)
        {
            Collider ground = body.Ground;
            SlimeFilm film = FilmOf(body);
            if (!ReferenceEquals(ground, body.FilmMark.Ground) || !ReferenceEquals(film, body.FilmMark.Film) || film.SurfacesVersion != body.FilmMark.SurfacesVersion)
            {
                body.FilmMark.Ground = ground;
                body.FilmMark.Film = film;
                body.FilmMark.SurfacesVersion = film.SurfacesVersion;
                body.FilmMark.Holds = ground != null && (body.Surface == null || body.Surface.KeepsFilm) && film.Holds(ground);
            }

            return body.FilmMark.Holds;
        }
    }

    /// <summary>What <see cref="SlimeEffects"/> remembers per slime.</summary>
    internal struct SlimeFilmMark
    {
        public Vector3 Position;
        public float NextRefresh;
        public float NextDrip;
        public Collider Ground;
        public SlimeFilm Film;
        public int SurfacesVersion;
        public bool Holds;
    }
}
