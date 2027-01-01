using System;
using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// One piece of slime: a viscous mass without a will of its own. It only reacts to gravity, floors,
    /// conveyors, players and other slimes. Living slimes are built on top of it.
    /// Has to be a child of a <see cref="SlimeWorld"/>, which does the actual work.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public sealed class SlimeBody : MonoBehaviour
    {
        /// <summary>Height and centre of a slime of scale 1. The shader and the shapes rely on these numbers.</summary>
        public const float RestHeight = 1.15f;
        public const float RestCenterHeight = 0.42f;

        /// <summary>Radius in which slimes press against each other. The solid core collider is much smaller.</summary>
        public const float SoftRadius = 0.62f;

        private const float MassPerVolume = 25f;
        private const float Knockback = 1.6f;
        private const float MaxPull = 0.75f;
        private const float HandStrength = 55f;
        private const float HandDamping = 7f;
        private const float MaxHandAcceleration = 60f;
        private const float CoreRadius = 0.36f;
        private const float CarryGain = 20f;
        private const float MaxCarrySpeed = 12f;
        private const float MaxCarryAcceleration = 160f;
        // Smaller pieces would hardly be visible.
        private const float MinSplitVolume = 0.1f;
        // Two lobes joined by a strand: distance from the middle and radius of the strand, when it forms and when it tears.
        private const float LobeStart = 0.68f;
        private const float LobeEnd = 1f;
        private const float StrandStart = 0.12f;
        private const float StrandEnd = 0.012f;
        private const float StrandSag = 0.24f;
        // Loose ends of two halves that stretch towards each other.
        private const float ReachRadius = 0.035f;
        private const float ReachStart = 0.5f;

        private static readonly int BodyColorId = Shader.PropertyToID("_BodyColor");
        private static readonly int DeepColorId = Shader.PropertyToID("_DeepColor");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

        [SerializeField] private SlimeShape _shape;
        [SerializeField] private SlimeProperties _properties = SlimeProperties.Default;
        [Tooltip("Off derives foot and glow colour from the colour of the mixture.")]
        [SerializeField] private bool _usePalette;
        [SerializeField] private SlimePalette _palette = SlimePalette.FromColor(SlimeProperties.Default.Color);
        [Tooltip("Sticks to other slimes and becomes one with them. Living slimes never do.")]
        [SerializeField] private bool _merges = true;
        [Tooltip("Optional. Replaces the usual sounds for this kind of slime.")]
        [SerializeField] private SlimeSoundSet _sounds;

        private SlimeWorld _world;
        private MeshFilter _filter;
        private Rigidbody _groundBody;
        private Collider _core;
        private Vector3 _hand;
        private Vector3 _handVelocity;
        private Vector3 _grabPoint;
        private int _shownTier = -1;
        private bool _hasAbsorbed;
        private bool _carried;

        /// <summary>Everything noticeable that happens to this slime.</summary>
        public event Action<SlimeImpact> Impact;

        public SlimeProperties Properties => _properties;
        public SlimePalette Palette => _usePalette ? _palette : SlimePalette.FromColor(_properties.Color);
        public SlimeShape Shape => _shape;
        public SlimeSoundSet Sounds => _sounds;
        public SlimeWorld World => _world;
        public Rigidbody Rigidbody { get; private set; }

        /// <summary>Uniform size; follows from the volume.</summary>
        public float Scale => _properties.Scale;

        public Vector3 Center => transform.position + Vector3.up * (RestCenterHeight * Scale);
        public Vector3 Velocity => IsActive ? (Vector3)_world.GetCore(Index).Velocity : Vector3.zero;
        public bool IsGrounded => IsActive && _world.GetCore(Index).Grounded;

        /// <summary>How hard it is squeezed: 0 not at all, about 0.4 strongly.</summary>
        public float Pressure => IsActive ? _world.GetCore(Index).Pressure : 0f;

        public bool IsHeld { get; private set; }

        /// <summary>Whether it sticks to other slimes and becomes one with them.</summary>
        public bool Merges
        {
            get => _merges;
            set
            {
                _merges = value;
                if (IsActive)
                {
                    _world.Refresh(this);
                }
            }
        }

        /// <summary>True once other slime has flowed into it, and already while it does.</summary>
        public bool IsMerged
        {
            get => _hasAbsorbed || (IsMerging && _world.GetCore(Index).MergeTarget == 0);
            internal set => _hasAbsorbed = value;
        }

        /// <summary>True for both sides while one flows into the other.</summary>
        internal bool IsMerging => IsActive && _world.GetCore(Index).Merging;

        /// <summary>
        /// Too much slime to be lifted, counting what is still flowing into it. It stays where it is; a hand only pulls
        /// pieces off. See <see cref="SlimeTuning.MaxLiftedVolume"/>.
        /// </summary>
        public bool IsMass => _merges && IsActive && _world.VolumeAfterMerges(this) > _world.Tuning.MaxLiftedVolume;

        /// <summary>Whether two hands can tear it in half. Living slimes only stretch.</summary>
        public bool CanSplit => _merges && !IsMerging && _properties.Volume >= MinSplitVolume;

        /// <summary>What it stands on, or null.</summary>
        public Collider Ground { get; private set; }

        public SlimeSurface Surface { get; private set; }

        /// <summary>Speed the slime wants relative to the ground. Zero for ordinary slime; living slimes walk with it.</summary>
        public Vector3 Drive
        {
            get => IsActive ? (Vector3)_world.GetCore(Index).Drive : Vector3.zero;
            set
            {
                if (!IsActive)
                {
                    return;
                }

                SlimeCore core = _world.GetCore(Index);
                core.Drive = value;
                _world.SetCore(Index, core);
                if (value != Vector3.zero && Rigidbody.IsSleeping())
                {
                    Rigidbody.WakeUp();
                }
            }
        }

        /// <summary>Face, tips and idle motion. Only living slimes set this.</summary>
        public SlimeFacePose Face
        {
            get => IsActive ? _world.GetFace(Index) : default;
            set
            {
                if (IsActive)
                {
                    _world.SetFace(Index, value);
                }
            }
        }

        internal int Index { get; set; } = -1;

        /// <summary>True while players do not collide with it, see <see cref="SlimeWorld.AddPlayer"/>.</summary>
        internal bool PassesPlayers { get; private set; }
        internal MeshRenderer Renderer { get; private set; }

        /// <summary>Bookkeeping of <see cref="SlimeEffects"/>.</summary>
        internal SlimeFilmMark FilmMark;

        internal Vector3 GroundVelocity
        {
            get
            {
                if (Surface != null)
                {
                    return Surface.Velocity;
                }

                return _groundBody != null ? _groundBody.linearVelocity : Vector3.zero;
            }
        }

        private bool IsActive => Index >= 0;

        /// <summary>Finds the components early, so other scripts can already configure the slime in their own Awake.</summary>
        private void Awake()
        {
            FindComponents();
        }

        /// <summary>Joins the <see cref="SlimeWorld"/> above it. In edit mode it only shows a preview.</summary>
        private void OnEnable()
        {
            FindComponents();
            if (!Application.isPlaying)
            {
                ShowPreview();
                return;
            }

            // The world alone decides about sleep; it knows about soft contacts, PhysX does not.
            Rigidbody.sleepThreshold = 0f;
            // The hard cores only keep slimes out of floors and walls, the soft contacts do the rest. That needs no precision.
            Rigidbody.solverIterations = 2;
            Rigidbody.solverVelocityIterations = 1;
            _shownTier = -1;
            ApplySize();
            _world = GetComponentInParent<SlimeWorld>();
            if (_world == null)
            {
                Debug.LogError($"{name} is not a child of a SlimeWorld and will not move. Put it below the SlimeWorld of the scene.", this);
                return;
            }

            _world.Register(this);
        }

        /// <summary>Leaves the world and lets go of everything that refers to it: hand, players and ground.</summary>
        private void OnDisable()
        {
            if (_world != null)
            {
                _world.Unregister(this);
            }

            IsHeld = false;
            SetPassing(false);
            StandOn(null);
        }

        /// <summary>Applies changed Inspector values at once, both in play mode and in the edit mode preview.</summary>
        private void OnValidate()
        {
            FindComponents();
            if (IsActive)
            {
                ApplySize();
                _world.Refresh(this);
            }
            else if (!Application.isPlaying)
            {
                ShowPreview();
#if UNITY_EDITOR
                // Mesh and scale must not be changed while Unity validates.
                UnityEditor.EditorApplication.delayCall += PreviewShape;
#endif
            }
        }

#if UNITY_EDITOR

        /// <summary>Shows mesh and size of the slime in edit mode. Runs delayed, so the slime may be gone by then.</summary>
        private void PreviewShape()
        {
            if (this == null || Application.isPlaying)
            {
                return;
            }

            Mesh mesh = _shape != null ? _shape.GetMesh(SlimeQuality.High) : null;
            if (mesh != null && _filter.sharedMesh != mesh)
            {
                _filter.sharedMesh = mesh;
            }

            Vector3 size = Vector3.one * Scale;
            if (transform.localScale != size)
            {
                transform.localScale = size;
            }
        }
#endif

        /// <summary>Changes what the slime is made of, for example to the result of <see cref="SlimeMixture"/>.</summary>
        public void Configure(SlimeProperties properties)
        {
            _properties = properties;
            _usePalette = false;
            RefreshLook();
        }

        /// <summary>Replaces the colours derived from the mixture.</summary>
        public void SetPalette(SlimePalette palette)
        {
            _palette = palette;
            _usePalette = true;
            RefreshLook();
        }

        /// <summary>Changes the look and contact shape at runtime. The mesh follows with the next frame.</summary>
        public void SetShape(SlimeShape shape)
        {
            _shape = shape;
            _shownTier = -1;
            if (IsActive)
            {
                _world.Refresh(this);
            }
        }

        /// <summary>Gives this slime its own sounds. Null uses those of the scene again.</summary>
        public void SetSounds(SlimeSoundSet sounds)
        {
            _sounds = sounds;
        }

        /// <summary>Moves the slime without treating the jump as motion.</summary>
        public void Teleport(Vector3 position)
        {
            Rigidbody.position = position;
            transform.position = position;
            Rigidbody.linearVelocity = Vector3.zero;
            Rigidbody.WakeUp();
            if (IsActive)
            {
                SlimeCore core = _world.GetCore(Index);
                core.Position = position;
                // Otherwise the speed before the jump would count as a hard landing.
                core.Velocity = Vector3.zero;
                _world.SetCore(Index, core);
                SlimeVisual visual = _world.GetVisual(Index);
                visual.Tracked = false;
                _world.SetVisual(Index, visual);
            }
        }

        /// <summary>A blow from outside: knocks the slime away and leaves a dent that swings out.</summary>
        /// <param name="push">World direction; a length of about 1 is a firm poke, 3 is a strong blow.</param>
        public void ApplyImpact(Vector3 worldPoint, Vector3 push)
        {
            if (!IsActive)
            {
                return;
            }

            // The floor swallows the downward part, so stomping only squashes.
            Vector3 knock = push;
            knock.y = IsGrounded ? Mathf.Max(knock.y, 0f) : knock.y;
            Rigidbody.AddForce(knock * Knockback, ForceMode.VelocityChange);
            Dent(worldPoint, push);
            _world.Raise(new SlimeImpact(SlimeImpactKind.Poked, this, worldPoint, push.magnitude));
        }

        /// <summary>Throws the slime, for example out of a machine or for a jump.</summary>
        public void Launch(Vector3 velocity)
        {
            if (!IsActive)
            {
                return;
            }

            Rigidbody.linearVelocity = velocity;
            _world.Raise(new SlimeImpact(SlimeImpactKind.Launched, this, transform.position, velocity.magnitude));
        }

        /// <summary>Positive stretches, negative squashes. Purely visual.</summary>
        public void AddSquash(float impulse)
        {
            if (IsActive)
            {
                SlimeVisual visual = _world.GetVisual(Index);
                visual.Solver.AddSquashImpulse(impulse);
                _world.SetVisual(Index, visual);
            }
        }

        /// <summary>Takes hold of the gel. Continue with <see cref="DragTo"/> and end with <see cref="Release"/>.</summary>
        public void Grab(Vector3 worldPoint)
        {
            if (!IsActive || IsHeld)
            {
                return;
            }

            _world.StopMergeOf(this);
            IsHeld = true;
            _carried = false;
            _hand = worldPoint;
            _grabPoint = Quaternion.Inverse(transform.rotation) * (worldPoint - transform.position) / Scale;
            _grabPoint.y = Mathf.Max(_grabPoint.y, 0.1f);
            SetHeld(true);
            _world.Raise(new SlimeImpact(SlimeImpactKind.Grabbed, this, worldPoint, 1f));
        }

        /// <summary>Moves the hand. First the gel stretches, then the whole slime comes along and tears off its neighbours.</summary>
        public void DragTo(Vector3 worldPosition)
        {
            _hand = worldPosition;
        }

        /// <summary>Carries the held slime as a whole instead of pulling at one point of it. Call it every frame.</summary>
        /// <param name="center">Where the middle of the slime should be.</param>
        /// <param name="velocity">Speed of the one who carries it, so it does not lag behind.</param>
        public void CarryTo(Vector3 center, Vector3 velocity)
        {
            _carried = true;
            _hand = center;
            _handVelocity = velocity;
        }

        /// <summary>Two hands work the held slime until <see cref="StopWork"/>. Purely visual.</summary>
        /// <param name="axis">World direction from one hand to the other, length 1.</param>
        /// <param name="amount">
        /// 1 is stretched, -1 is pressed flat. From 1 to 2 the middle flows out to a thin strand.
        /// </param>
        public void Work(Vector3 axis, float amount)
        {
            if (!IsActive || !IsHeld)
            {
                return;
            }

            SlimeVisual visual = _world.GetVisual(Index);
            visual.Worked = true;
            visual.WorkAxis = Quaternion.Inverse(transform.rotation) * axis;
            visual.WorkTarget = Mathf.Clamp(amount, -1f, 1f);
            float flow = Mathf.Clamp01(amount - 1f);
            if (visual.Lobes.x <= 0f || visual.Strand.w > 0.5f)
            {
                DrawStrand(ref visual, flow);
            }

            _world.SetVisual(Index, visual);
        }

        /// <summary>One squeeze while kneading: dents and swings, but does not push the slime away.</summary>
        internal void Squeeze(Vector3 worldPoint, Vector3 push)
        {
            if (IsActive)
            {
                Dent(worldPoint, push);
                _world.Raise(new SlimeImpact(SlimeImpactKind.Kneaded, this, worldPoint, 1f));
            }
        }

        /// <summary>The hands stop working; the gel swings back into its shape.</summary>
        public void StopWork()
        {
            if (IsActive)
            {
                SlimeVisual visual = _world.GetVisual(Index);
                visual.Worked = false;
                visual.Reaching = false;
                _world.SetVisual(Index, visual);
            }
        }

        /// <summary>
        /// Tears the held slime into two halves where its strand is thinnest. Each keeps its end of the strand, which
        /// then creeps back. Nobody holds the new one yet.
        /// </summary>
        /// <param name="axis">World direction from this half to the other, length 1.</param>
        public bool TrySplit(Vector3 axis, out SlimeBody other)
        {
            other = null;
            if (!IsActive || !IsHeld || !CanSplit)
            {
                return false;
            }

            Vector3 middle = Center;
            float scale = Scale;
            Vector4 lobes = _world.GetVisual(Index).Lobes;
            bool drawnOut = lobes.x > 0.5f;
            float reach = (drawnOut ? lobes.y : LobeEnd) * scale;
            float radius = (drawnOut ? lobes.z : StrandEnd) * scale;
            float sag = (drawnOut ? lobes.w : 0f) * scale;
            Vector3 ownCenter = FreePoint(middle, -axis, reach);
            Vector3 otherCenter = FreePoint(middle, axis, reach);
            other = Divide(_properties.Volume * 0.5f, otherCenter);
            Teleport(ownCenter + Vector3.down * (RestCenterHeight * Scale));
            LeaveStrand(axis, Vector3.Distance(ownCenter, middle), radius, sag);
            other.LeaveStrand(-axis, Vector3.Distance(otherCenter, middle), radius, sag);
            _world.Raise(new SlimeImpact(SlimeImpactKind.Torn, this, middle, 1f));
            return true;
        }

        /// <summary>Lets two torn halves stretch towards each other, or draw back again. Call it every frame.</summary>
        /// <param name="closeness">0 they ignore each other, 1 their ends meet in the middle.</param>
        /// <returns>True once the ends have met, so that <see cref="Join"/> continues without a jump.</returns>
        internal bool ReachFor(SlimeBody other, float closeness)
        {
            if (!IsActive || !other.IsActive)
            {
                return false;
            }

            Vector3 way = other.Center - Center;
            float distance = way.magnitude;
            Vector3 axis = distance > 0.001f ? way / distance : Vector3.right;
            bool ownMet = StretchTo(axis, distance * 0.5f, closeness);
            bool otherMet = other.StretchTo(-axis, distance * 0.5f, closeness);
            return ownMet && otherMet;
        }

        /// <summary>
        /// Takes in a half that was torn off before, at once and completely. The other slime is destroyed. Both still
        /// hang together on a strand that fills up.
        /// </summary>
        /// <param name="axis">World direction from this half to the other, length 1.</param>
        public void Join(SlimeBody other, Vector3 axis)
        {
            if (!IsActive || other == null || other == this || !other.IsActive)
            {
                return;
            }

            Vector3 seam = (Center + other.Center) * 0.5f;
            float reach = Vector3.Distance(Center, other.Center) * 0.5f;
            float radius = _world.GetVisual(Index).Lobes.z * Scale;
            float share = other._properties.Volume / (_properties.Volume + other._properties.Volume);
            Absorb(other, other._properties.Volume);
            other.gameObject.SetActive(false);
            Destroy(other.gameObject);
            Teleport(seam + Vector3.down * (RestCenterHeight * Scale));
            SlimeVisual visual = _world.GetVisual(Index);
            visual.Reaching = false;
            visual.Lobes = new Vector4(1f, reach / Scale, radius / Scale, 0f);
            visual.Strand = StrandAlong(axis, 1f);
            _world.SetVisual(Index, visual);
            _world.Raise(new SlimeImpact(SlimeImpactKind.Merged, this, seam, share));
        }

        /// <summary>
        /// Takes a handful off a mass at once, without pulling. Slime that can be lifted is returned as a whole, together
        /// with what it is just growing together with.
        /// </summary>
        public SlimeBody TakeHandful(Vector3 worldPoint)
        {
            if (!IsActive)
            {
                return this;
            }

            SlimeBody whole = _world.Unite(this);
            if (!whole.IsMass)
            {
                return whole;
            }

            SlimeBody piece = Divide(HandfulVolume, worldPoint);
            _world.Connect(this, piece, 0.9f);
            _world.Raise(new SlimeImpact(SlimeImpactKind.Torn, piece, worldPoint, 1f));
            return piece;
        }

        /// <summary>
        /// Pulls a handful off a mass once the hand is far enough away. The piece is held instead of the mass
        /// and still hangs on a strand for a moment. Call it after <see cref="DragTo"/>.
        /// </summary>
        public bool TryTearOff(out SlimeBody piece)
        {
            piece = null;
            if (!IsActive || !IsHeld || !IsMass)
            {
                return false;
            }

            float scale = Scale;
            Vector3 anchor = Rigidbody.position + transform.rotation * (_grabPoint * scale);
            if ((_hand - anchor).magnitude < Mathf.Min(MaxPull * 0.85f * scale, 0.6f))
            {
                return false;
            }

            piece = Divide(HandfulVolume, _hand);
            _world.Connect(this, piece, 0.9f);
            Release();
            piece.Grab(_hand);
            _world.Raise(new SlimeImpact(SlimeImpactKind.Torn, piece, anchor, 1f));
            return true;
        }

        /// <summary>Lets go; the strand snaps back.</summary>
        public void Release()
        {
            if (!IsHeld)
            {
                return;
            }

            IsHeld = false;
            if (!IsActive)
            {
                return;
            }

            float stretch = ((Vector3)_world.GetVisual(Index).GrabPull).magnitude;
            SetHeld(false);
            _world.Raise(new SlimeImpact(SlimeImpactKind.Released, this, _hand, stretch / MaxPull));
        }

        /// <summary>
        /// Pulls the slime towards the hand that holds it. Runs once per physics step. A mass is only stretched, not
        /// moved.
        /// </summary>
        internal void FollowHand(float deltaTime)
        {
            float scale = Scale;
            Vector3 anchor = Rigidbody.position + transform.rotation * (_grabPoint * scale);
            Vector3 way = _hand - anchor;
            float distance = way.magnitude;
            SlimeVisual visual = _world.GetVisual(Index);
            visual.GrabTarget = _carried
                ? Vector3.zero
                : Vector3.ClampMagnitude(Quaternion.Inverse(transform.rotation) * way / scale, MaxPull);
            _world.SetVisual(Index, visual);

            Rigidbody.WakeUp();
            // Can change while held, for example when a merge breaks off. Whatever can be lifted must not carry players.
            SlimeCore core = _world.GetCore(Index);
            core.Loose = !IsMass;
            _world.SetCore(Index, core);
            if (IsMass)
            {
                return;
            }

            if (_carried)
            {
                Vector3 wanted = _handVelocity + Vector3.ClampMagnitude((_hand - Center) * CarryGain, MaxCarrySpeed);
                Vector3 change = Vector3.ClampMagnitude(wanted - Rigidbody.linearVelocity, MaxCarryAcceleration * deltaTime);
                Rigidbody.AddForce(change - Physics.gravity * deltaTime, ForceMode.VelocityChange);
                return;
            }

            // Soft slime gives way for longer before the body follows.
            float slack = Mathf.Lerp(0.42f, 0.10f, _properties.Firmness) * scale;
            if (distance <= slack)
            {
                return;
            }

            Vector3 pull = way / distance * ((distance - slack) * HandStrength) - Rigidbody.linearVelocity * HandDamping;
            Rigidbody.AddForce(Vector3.ClampMagnitude(pull, MaxHandAcceleration) * deltaTime, ForceMode.VelocityChange);
        }

        /// <summary>
        /// Reports an event to the listeners of this slime. Use <see cref="SlimeWorld.Raise"/> so that sounds and effects
        /// hear it too.
        /// </summary>
        internal void Raise(in SlimeImpact impact)
        {
            Impact?.Invoke(impact);
        }

        /// <summary>Presses a visible dent into the gel and makes it ripple. Does not move the body.</summary>
        internal void Dent(Vector3 worldPoint, Vector3 push)
        {
            Vector3 local = Quaternion.Inverse(transform.rotation) * (worldPoint - transform.position) / Scale;
            SlimeVisual visual = _world.GetVisual(Index);
            visual.ImpactPoint = local;
            visual.Solver.AddImpact(push, Mathf.Clamp01(local.y / RestHeight), visual.Params);
            _world.SetVisual(Index, visual);
        }

        /// <summary>Takes in slime from a smaller one.</summary>
        internal void Absorb(SlimeBody other, float volume)
        {
            float share = volume / (_properties.Volume + volume);
            SlimePalette palette = SlimePalette.Blend(Palette, other.Palette, share);
            SlimeProperties mixed = SlimeProperties.Blend(_properties, other._properties, share);
            mixed.Volume += volume;
            _usePalette |= other._usePalette;
            _palette = palette;
            Take(mixed);
        }

        /// <summary>Loses slime to a larger one and takes on its nature on the way.</summary>
        internal void FlowInto(SlimeBody other, float volumeLeft, float share)
        {
            SlimePalette palette = SlimePalette.Blend(Palette, other.Palette, Mathf.Clamp01(share));
            SlimeProperties mixed = SlimeProperties.Blend(_properties, other._properties, Mathf.Clamp01(share));
            mixed.Volume = volumeLeft;
            _usePalette |= other._usePalette;
            _palette = palette;
            Take(mixed);
        }

        /// <summary>Lets the hard cores of two slimes pass through each other, or collide again. Needed while they flow together.</summary>
        internal static void IgnoreCores(SlimeBody first, SlimeBody second, bool ignore)
        {
            if (first != null && second != null && first._core != null && second._core != null)
            {
                Physics.IgnoreCollision(first._core, second._core, ignore);
            }
        }

        /// <summary>True for players while this slime lets them pass. Such a collider is neither ground nor obstacle.</summary>
        internal bool Ignores(Collider other)
        {
            return PassesPlayers && _world.IsPlayer(other);
        }

        /// <summary>Lets one collider pass through the hard core, or collide with it again.</summary>
        internal void IgnoreCore(Collider other, bool ignore)
        {
            // Unity refuses this for colliders that are switched off.
            if (_core != null && _core.enabled && other != null && other.enabled && other.gameObject.activeInHierarchy)
            {
                Physics.IgnoreCollision(other, _core, ignore);
            }
        }

        /// <summary>Landed slime becomes solid again as soon as no player is inside it any more.</summary>
        internal void UpdatePassing(bool loose)
        {
            if (loose || (PassesPlayers && _world.IsPlayerWithin(Center, CoreRadius * Scale + 0.05f)))
            {
                // Repeated, because Unity forgets it when a player is switched off and on, for example to teleport.
                SetPassing(true);
            }
            else if (PassesPlayers)
            {
                SetPassing(false);
            }
        }

        /// <summary>Remembers what the slime stands on. Looks up surface and rigidbody only when the ground changes.</summary>
        internal void StandOn(Collider ground)
        {
            if (ReferenceEquals(ground, Ground))
            {
                return;
            }

            Ground = ground;
            Surface = ground != null ? ground.GetComponentInParent<SlimeSurface>() : null;
            _groundBody = ground != null ? ground.attachedRigidbody : null;
        }

        /// <summary>Switches mesh, material and shadow to a quality tier. Does nothing if the tier is already shown.</summary>
        internal void ShowTier(SlimeQuality tier, SlimeQualityProfile profile)
        {
            if ((int)tier == _shownTier || _shape == null)
            {
                return;
            }

            _shownTier = (int)tier;
            SlimeQualityProfile.Tier settings = profile.Get(tier);
            _filter.sharedMesh = _shape.GetMesh(tier);
            Renderer.sharedMaterial = settings.Material;
            Renderer.shadowCastingMode = settings.CastShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Volume that comes off a mass at once. A small mass gives at most half of itself.</summary>
        private float HandfulVolume => Mathf.Min(_world.Tuning.Handful, _properties.Volume * 0.5f);

        /// <summary>Moves part of the volume into a new slime of the same kind.</summary>
        /// <param name="center">Middle of the new slime. It never starts below the foot of this one.</param>
        private SlimeBody Divide(float volume, Vector3 center)
        {
            SlimeProperties rest = _properties;
            rest.Volume -= volume;
            SlimeProperties torn = _properties;
            torn.Volume = volume;

            Vector3 position = center + Vector3.down * (RestCenterHeight * torn.Scale);
            position.y = Mathf.Max(position.y, Rigidbody.position.y);
            SlimeBody piece = Instantiate(this, position, transform.rotation, transform.parent);
            piece.name = name;
            piece.IsMerged = false;
            piece.Take(torn);
            Take(rest);
            // Hardly more than a handful is left, so it counts as a fresh slime again.
            IsMerged = IsMerged && rest.Volume > _world.Tuning.Handful * 1.5f;
            return piece;
        }

        /// <summary>Goes from a point in a direction, but stops in front of walls, so no half ends up behind them.</summary>
        private Vector3 FreePoint(Vector3 from, Vector3 direction, float distance)
        {
            bool blocked = Physics.SphereCast(from, CoreRadius * Scale * 0.8f, direction, out RaycastHit hit, distance,
                _world.Obstacles, QueryTriggerInteraction.Ignore);
            return from + direction * (blocked ? hit.distance : distance);
        }

        /// <summary>Lets the middle of a stretched slime flow out.</summary>
        /// <param name="flow">0 no strand, 1 as thin as it gets before it tears.</param>
        private static void DrawStrand(ref SlimeVisual visual, float flow)
        {
            float thinning = Mathf.Sqrt(flow);
            // A strand only sags as far as it runs sideways.
            float level = 1f - visual.WorkAxis.y * visual.WorkAxis.y;
            visual.LobesTarget = new Vector4(
                Mathf.SmoothStep(0f, 1f, flow / 0.4f),
                Mathf.Lerp(LobeStart, LobeEnd, flow),
                Mathf.Lerp(StrandStart, StrandEnd, thinning),
                StrandSag * flow * flow * level);
            if (visual.Lobes.x <= 0.005f)
            {
                visual.Lobes = visual.LobesTarget;
                visual.Lobes.x = 0f;
            }

            visual.Strand = new Unity.Mathematics.float4(visual.WorkAxis, 1f);
        }

        /// <summary>Starts as one half of the torn slime: a ball with its end of the strand. Lengths in metres.</summary>
        /// <param name="axis">World direction towards the other half.</param>
        private void LeaveStrand(Vector3 axis, float length, float radius, float sag)
        {
            SlimeVisual visual = _world.GetVisual(Index);
            visual.Worked = false;
            visual.Work = default;
            visual.Reaching = false;
            visual.Lobes = new Vector4(1f, length / Scale, radius / Scale, sag / Scale);
            visual.Strand = StrandAlong(axis, 0f);
            _world.SetVisual(Index, visual);
        }

        /// <summary>One side of <see cref="ReachFor"/>.</summary>
        /// <param name="length">Way to the point in the middle between both halves, in metres.</param>
        /// <returns>True once the end has arrived there.</returns>
        private bool StretchTo(Vector3 axis, float length, float closeness)
        {
            SlimeVisual visual = _world.GetVisual(Index);
            visual.Reaching = closeness > 0f;
            if (visual.Reaching)
            {
                float reach = Mathf.Lerp(ReachStart, length / Scale, closeness);
                visual.LobesTarget = new Vector4(Mathf.Clamp01(closeness * 2f), reach, ReachRadius, 0f);
                visual.Strand = StrandAlong(axis, 0f);
                if (visual.Lobes.x <= 0.005f)
                {
                    visual.Lobes = new Vector4(0f, ReachStart, ReachRadius, 0f);
                }
            }

            _world.SetVisual(Index, visual);
            return closeness >= 1f && visual.Lobes.x > 0.95f && Mathf.Abs(visual.Lobes.y - length / Scale) < 0.03f;
        }

        /// <summary>Axis of a strand in the layout of the shader, see <see cref="SlimeInstance.Strand"/>.</summary>
        private Vector4 StrandAlong(Vector3 axis, float joined)
        {
            Vector4 strand = Quaternion.Inverse(transform.rotation) * axis;
            strand.w = joined;
            return strand;
        }

        /// <summary>Tells simulation and visuals that a hand has taken hold of the slime or let it go.</summary>
        private void SetHeld(bool held)
        {
            SlimeCore core = _world.GetCore(Index);
            core.Held = held;
            core.Loose = held ? !IsMass : core.Loose;
            _world.SetCore(Index, core);
            SlimeVisual visual = _world.GetVisual(Index);
            visual.Grabbed = held;
            visual.GrabTarget = Vector3.zero;
            visual.Worked = false;
            visual.Reaching = false;
            if (held)
            {
                visual.GrabPoint = _grabPoint;
            }

            _world.SetVisual(Index, visual);
            _world.Hold(this, held);
            UpdatePassing(core.Loose);
            Rigidbody.WakeUp();
        }

        /// <summary>Lets all players pass through the slime, or makes it solid for them again.</summary>
        private void SetPassing(bool passing)
        {
            if (_world != null && (passing || PassesPlayers))
            {
                _world.IgnorePlayers(this, passing);
            }

            PassesPlayers = passing;
        }

        /// <summary>Takes over new properties. Unlike <see cref="Configure"/> it keeps a palette that was set.</summary>
        private void Take(in SlimeProperties properties)
        {
            _properties = properties;
            RefreshLook();
        }

        /// <summary>Passes changed properties on to size, mass, simulation and shader, and wakes the slime.</summary>
        private void RefreshLook()
        {
            ApplySize();
            if (IsActive)
            {
                _world.Refresh(this);
                Rigidbody.WakeUp();
            }
        }

        /// <summary>Derives scale and mass from the volume.</summary>
        private void ApplySize()
        {
            transform.localScale = Vector3.one * Scale;
            Rigidbody.mass = Mathf.Max(_properties.Volume * MassPerVolume, 0.1f);
        }

        /// <summary>Caches the required components. Also called in edit mode, where Awake does not run.</summary>
        private void FindComponents()
        {
            _filter = GetComponent<MeshFilter>();
            Renderer = GetComponent<MeshRenderer>();
            Rigidbody = GetComponent<Rigidbody>();
            _core = GetComponent<Collider>();
        }

        /// <summary>Colour, shape and size in the editor, where no simulation runs.</summary>
        private void ShowPreview()
        {
            if (Renderer == null)
            {
                return;
            }

            SlimePalette palette = Palette;
            var block = new MaterialPropertyBlock();
            block.SetColor(BodyColorId, palette.Body);
            block.SetColor(DeepColorId, palette.Deep);
            block.SetColor(GlowColorId, palette.Glow);
            Renderer.SetPropertyBlock(block);
        }
    }
}
