using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Jobs;

namespace Slimes
{
    /// <summary>
    /// Runs all slimes below it: soft contacts, sticking, grip and the visible deformation. Doing this
    /// in one place lets Burst jobs handle thousands of slimes. Slimes have to be children of a world.
    /// Only one world can run at a time, because all slimes are drawn from one shared buffer.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)]
    public sealed class SlimeWorld : MonoBehaviour
    {
        private const int StartCapacity = 64;
        private const int MaxOverlaps = 6;
        // Queries only see a CharacterController from its step height upwards. Low slimes have to look further to find feet.
        private const float FeetGap = 0.25f;
        private const float ObstacleReach = 1.2f;
        private const int MaxContacts = 256;
        // Slimes per step that may feel the shape of the ground or search concave meshes. In a crowd they take turns.
        private const int MaxGroundSearches = 48;
        private const int MaxConcaveSearches = 64;
        private const float GroundSearchHeight = 0.45f;
        private const float GroundSearchDepth = 0.4f;
        // High quality carries the better models this much further and allows this many more of them.
        private const float HighReach = 2f;
        private const int HighCount = 2;
        // Sleeping slimes look for players and machines only every few steps.
        private const int SleepingQueryInterval = 3;
        // From this number on, awake slimes take turns as well.
        private const int LargeCrowd = 1000;
        private const float GroundTolerance = 0.05f;
        private const float RestingTolerance = 0.3f;
        private const float RestingSpeed = 0.1f;
        private const float MinGroundSlope = 0.4f;
        private const float RisingSpeed = 0.6f;
        private const float LandingSquash = 0.32f;
        private const float BumpDent = 0.28f;
        // Bond from which two slimes look like one and are lifted together.
        private const float FirmBond = 0.4f;
        private const float CarriedMergeTime = 0.4f;
        private const float CarriedPull = 8f;

        // Large enough for jumps, stretching and strands pulled out by a hand.
        private static readonly Bounds PulledBounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(2.9f, 3f, 2.9f));
        private static readonly int InstancesId = Shader.PropertyToID("_SlimeInstances");
        private static readonly int IndexId = Shader.PropertyToID("_SlimeIndex");

        [SerializeField] private SlimeTuning _tuning;
        [Tooltip("Floors, walls, machines and players. Must not contain the layer of the slimes.")]
        [SerializeField] private LayerMask _obstacles = ~(1 << 8);
        [SerializeField] private SlimeQualityMode _quality;
        [Tooltip("Ordinary slimes that stick together become one. Off only leaves them stuck.")]
        [SerializeField] private bool _merging = true;
        [Tooltip("Optional. Otherwise the main camera decides what is visible and how detailed it is.")]
        [SerializeField] private Camera _viewer;

        // Only to notice a second world, not for access.
        // Cleared in OnDisable.
        [NoAutoStaticsCleanup]
        private static SlimeWorld s_running;

        private readonly List<SlimeBody> _bodies = new List<SlimeBody>();
        private readonly List<SlimeBody> _suspended = new List<SlimeBody>();
        private readonly List<SlimeBody> _held = new List<SlimeBody>();
        private readonly List<Collider> _players = new List<Collider>();
        private readonly List<SlimeImpact> _impacts = new List<SlimeImpact>();
        private readonly List<SlimeContact> _contacts = new List<SlimeContact>();
        private readonly List<Merge> _merges = new List<Merge>();
        private readonly List<Merge> _mergeRequests = new List<Merge>();
        private readonly Plane[] _planes = new Plane[6];

        private NativeArray<SlimeCore> _cores;
        private NativeArray<SlimeCore> _nextCores;
        private NativeArray<SlimeBonds> _bonds;
        private NativeArray<SlimeBonds> _nextBonds;
        private NativeArray<SlimeObstacles> _nearby;
        private NativeArray<SlimeStepResult> _results;
        private NativeArray<SlimeVisual> _visuals;
        private NativeArray<SlimeFacePose> _faces;
        private NativeArray<RigidTransform> _poses;
        private NativeArray<SlimeInstance> _instances;
        private NativeArray<RaycastCommand> _rays;
        private NativeArray<RaycastHit> _rayHits;
        private NativeArray<RaycastCommand> _groundRays;
        private NativeArray<RaycastHit> _groundHits;
        private NativeArray<int> _groundSlimes;
        private NativeArray<OverlapSphereCommand> _overlaps;
        private NativeArray<ColliderHit> _overlapHits;
        private NativeArray<int> _queried;
        private NativeArray<float4> _spheres;
        private NativeArray<float4> _frustum;
        private NativeArray<float3> _reach;
        private NativeParallelMultiHashMap<int, int> _cells;
        private TransformAccessArray _transforms;
        private GraphicsBuffer _buffer;
        private MaterialPropertyBlock _block;
        private float _cellSize;
        private bool _gridOutdated;
        private int _capacity;
        private int _nextId = 1;
        private int _step;
        private int _nextGroundSearch;
        private int _concaveSearches;
        private int _concaveTurns = 1;

        /// <summary>One slime flowing into another.</summary>
        private struct Merge
        {
            public SlimeBody From;
            public SlimeBody Into;
            public float StartVolume;
        }

        /// <summary>Landings, bumps, pokes, tears and so on of all slimes, after each physics step.</summary>
        public event Action<SlimeImpact> Impact;

        public IReadOnlyList<SlimeBody> Bodies => _bodies;
        public int Count => _bodies.Count;

        /// <summary>Colliders of everyone registered with <see cref="AddPlayer"/>.</summary>
        public IReadOnlyList<Collider> Players => _players;

        public SlimeTuning Tuning => _tuning;
        public LayerMask Obstacles => _obstacles;

        /// <summary>Quality of all slimes in this world.</summary>
        public SlimeQualityMode Quality
        {
            get => _quality;
            set => _quality = value;
        }

        /// <summary>Whether ordinary slimes that stick together become one.</summary>
        public bool Merging
        {
            get => _merging;
            set => _merging = value;
        }

        public Camera Viewer
        {
            get
            {
                if (_viewer == null)
                {
                    _viewer = Camera.main;
                }

                return _viewer;
            }
            set => _viewer = value;
        }

        /// <summary>
        /// Makes a player known. Players pass through all slime that is held or carried by anyone, so nobody can
        /// climb on it. Every player has to be added, and removed again when it leaves.
        /// </summary>
        public void AddPlayer(Collider player)
        {
            if (player != null && !_players.Contains(player))
            {
                _players.Add(player);
            }
        }

        /// <summary>
        /// Forgets a player collider and makes slimes solid for it again. Call it before the player is destroyed or
        /// disabled.
        /// </summary>
        public void RemovePlayer(Collider player)
        {
            if (!_players.Remove(player) || player == null)
            {
                return;
            }

            for (var i = 0; i < _bodies.Count; i++)
            {
                if (_bodies[i].PassesPlayers)
                {
                    _bodies[i].IgnoreCore(player, false);
                }
            }
        }

        /// <summary>Checks the settings and takes back the slimes that were in the world before it was switched off.</summary>
        private void OnEnable()
        {
            if (_tuning == null || _tuning.Quality == null)
            {
                Debug.LogError("SlimeWorld needs a SlimeTuning with a quality profile. Use the SlimeWorld prefab.", this);
                enabled = false;
                return;
            }

            if (s_running != null && s_running != this)
            {
                Debug.LogError("Two SlimeWorlds are running at the same time. Slimes will be drawn wrongly; keep only one.", this);
            }

            s_running = this;
            for (var i = 0; i < _suspended.Count; i++)
            {
                if (_suspended[i] != null && _suspended[i].isActiveAndEnabled)
                {
                    Register(_suspended[i]);
                }
            }

            _suspended.Clear();
        }

        /// <summary>Remembers its slimes for the next start and releases all buffers.</summary>
        private void OnDisable()
        {
            if (s_running == this)
            {
                s_running = null;
            }

            _suspended.AddRange(_bodies);
            Release();
        }

        /// <summary>Releases the buffers in case any are left. They are not freed by the garbage collector.</summary>
        private void OnDestroy()
        {
            Release();
        }

        /// <summary>
        /// One physics step of all slimes: read the bodies, find ground and obstacles, calculate forces in jobs, apply
        /// the results.
        /// </summary>
        private void FixedUpdate()
        {
            int count = Count;
            if (count == 0)
            {
                return;
            }

            _step++;
            float deltaTime = Time.fixedDeltaTime;
            for (var i = 0; i < _held.Count; i++)
            {
                _held[i].FollowHand(deltaTime);
            }

            GatherBodies(count, deltaTime);
            FindSurroundings(count);
            FeelGround(count);
            JobHandle grid = ScheduleGrid(count);
            new SlimeForceJob
            {
                Grid = new SlimeGrid { Cells = _cells, Spheres = _spheres, CellSize = _cellSize },
                Cores = _cores,
                Bonds = _bonds,
                Obstacles = _nearby,
                NextCores = _nextCores,
                NextBonds = _nextBonds,
                Results = _results,
                Forces = _tuning.Forces,
                Merging = _merging,
                Gravity = -Physics.gravity.y,
                DeltaTime = deltaTime
            }.Schedule(count, 16, grid).Complete();
            (_cores, _nextCores) = (_nextCores, _cores);
            (_bonds, _nextBonds) = (_nextBonds, _bonds);

            ApplyResults(count);
            StartMerges();
            AdvanceMerges(deltaTime);
            DispatchImpacts();
        }

        /// <summary>Poses all slimes for this frame in jobs and uploads the result for the shader.</summary>
        private void LateUpdate()
        {
            int count = Count;
            Camera viewer = Viewer;
            if (count == 0 || viewer == null)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(viewer, _planes);
            for (var i = 0; i < 6; i++)
            {
                _frustum[i] = new float4(_planes[i].normal, _planes[i].distance);
            }

            JobHandle poses = new ReadPosesJob { Poses = _poses }.ScheduleReadOnly(_transforms, 64);
            JobHandle grid = _gridOutdated ? ScheduleGrid(count) : default;
            SlimeQualityProfile quality = _tuning.Quality;
            bool high = _quality == SlimeQualityMode.High;
            float3 reach = _reach[0];
            JobHandle posing = new SlimePoseJob
            {
                Grid = new SlimeGrid { Cells = _cells, Spheres = _spheres, CellSize = _cellSize },
                Poses = _poses,
                Cores = _cores,
                Bonds = _bonds,
                Obstacles = _nearby,
                Faces = _faces,
                Frustum = _frustum,
                Visuals = _visuals,
                Instances = _instances,
                High = SettingsOf(quality.Get(SlimeQuality.High), reach.x, high),
                Medium = SettingsOf(quality.Get(SlimeQuality.Medium), reach.y, high),
                Low = SettingsOf(quality.Get(SlimeQuality.Low), reach.z, high),
                Minimal = SettingsOf(quality.Get(SlimeQuality.Minimal), 0f, high),
                BondReach = _tuning.Forces.BondReach,
                MaxMergedVolume = _merging ? _tuning.MaxMergedVolume : 0f,
                Viewer = viewer.transform.position,
                BestTier = math.max((int)_quality - 1, 0),
                Frame = Time.frameCount,
                DeltaTime = math.max(Time.deltaTime, 0.0001f)
            }.Schedule(count, 16, JobHandle.CombineDependencies(poses, grid));
            new SlimeTierBudgetJob
            {
                Visuals = _visuals,
                Reach = _reach,
                Count = count,
                MaxCounts = new int3(quality.Get(SlimeQuality.High).MaxCount, quality.Get(SlimeQuality.Medium).MaxCount,
                    quality.Get(SlimeQuality.Low).MaxCount) * (high ? HighCount : 1)
            }.Schedule(posing).Complete();
            // Falls at once when it gets crowded, but rises slowly, so slimes do not switch back and forth.
            _reach[0] = math.min(_reach[0], math.lerp(reach, _reach[0], 1f - math.exp(-2f * Time.deltaTime)));

            _buffer.SetData(_instances, 0, 0, count);
            // Global on purpose: a buffer in the property blocks would stop Unity from drawing slimes in batches.
            Shader.SetGlobalBuffer(InstancesId, _buffer);
            for (var i = 0; i < count; i++)
            {
                _bodies[i].ShowTier((SlimeQuality)_visuals[i].Tier, quality);
            }
        }

        /// <summary>Adds a slime to the simulation. Does nothing if it is already part of it.</summary>
        internal void Register(SlimeBody body)
        {
            // Slimes start before the world. Without settings it reports the problem itself and stays off.
            if (body.Index >= 0 || _tuning == null || _tuning.Quality == null)
            {
                return;
            }

            int index = _bodies.Count;
            Reserve(index + 1);
            _bodies.Add(body);
            _transforms.Add(body.transform);
            _cores[index] = new SlimeCore { Id = _nextId++, Position = body.transform.position, Awake = true, GroundGrip = 1f, GroundBounce = 1f };
            _bonds[index] = default;
            _nearby[index] = default;
            _visuals[index] = default;
            _faces[index] = default;
            _gridOutdated = true;
            BindRenderer(index);
            Refresh(body);
        }

        /// <summary>Removes a slime. The last one moves into its place, so indices are only valid until then.</summary>
        internal void Unregister(SlimeBody body)
        {
            _suspended.Remove(body);
            int index = body.Index;
            if (index < 0)
            {
                return;
            }

            for (int i = _merges.Count - 1; i >= 0; i--)
            {
                if (_merges[i].From == body || _merges[i].Into == body)
                {
                    EndMerge(i);
                }
            }

            int last = _bodies.Count - 1;
            _held.Remove(body);
            body.Index = -1;
            _bodies[index] = _bodies[last];
            _bodies.RemoveAt(last);
            _transforms.RemoveAtSwapBack(index);
            _gridOutdated = true;
            if (index == last)
            {
                return;
            }

            _cores[index] = _cores[last];
            _bonds[index] = _bonds[last];
            _nearby[index] = _nearby[last];
            _visuals[index] = _visuals[last];
            _faces[index] = _faces[last];
            BindRenderer(index);
        }

        /// <summary>Takes over changed properties and colours.</summary>
        internal void Refresh(SlimeBody body)
        {
            int index = body.Index;
            SlimeProperties properties = body.Properties;
            SlimePalette palette = body.Palette;
            SlimeCore core = _cores[index];
            core.Scale = body.Scale;
            core.Firmness = properties.Firmness;
            core.Stickiness = properties.Stickiness;
            core.Merges = body.Merges;
            // Soft slime is lower, because it spreads under its own weight.
            core.Top = (body.Shape != null ? body.Shape.BodyTop : 0.9f) * (1f + SlimePoseJob.SagOf(properties.Firmness));
            core.LevelTop = body.Shape != null ? body.Shape.LevelTop : 0f;
            _cores[index] = core;

            SlimeVisual visual = _visuals[index];
            visual.Params = _tuning.Jiggle.ToParams(properties.Firmness);
            visual.Body = (Vector4)palette.Body.linear;
            visual.Deep = (Vector4)palette.Deep.linear;
            visual.Glow = (Vector4)palette.Glow.linear;
            visual.Glow.w = properties.Clarity;
            _visuals[index] = visual;
        }

        /// <summary>Copy of the physical state. Changes only count after <see cref="SetCore"/>.</summary>
        internal SlimeCore GetCore(int index) => _cores[index];

        /// <summary>Writes the physical state back. Not allowed while jobs are running.</summary>
        internal void SetCore(int index, in SlimeCore core) => _cores[index] = core;

        /// <summary>Copy of the visual state. Changes only count after <see cref="SetVisual"/>.</summary>
        internal SlimeVisual GetVisual(int index) => _visuals[index];

        /// <summary>Writes the visual state back. Not allowed while jobs are running.</summary>
        internal void SetVisual(int index, in SlimeVisual visual) => _visuals[index] = visual;

        /// <summary>Data the shader received for this slime in the last frame.</summary>
        internal SlimeInstance GetInstance(int index) => _instances[index];

        /// <summary>Current face of a slime. Ordinary slimes have an invisible one.</summary>
        internal SlimeFacePose GetFace(int index) => _faces[index];

        /// <summary>Changes the face. It is shown with the next frame.</summary>
        internal void SetFace(int index, in SlimeFacePose face) => _faces[index] = face;

        /// <summary>Adds a slime to those that follow a hand, or removes it.</summary>
        internal void Hold(SlimeBody body, bool held)
        {
            _held.Remove(body);
            if (held)
            {
                _held.Add(body);
            }
        }

        /// <summary>Joins two slimes with a bridge, for example a piece that was just pulled off.</summary>
        internal void Connect(SlimeBody first, SlimeBody second, float strength)
        {
            SlimeBonds bonds = _bonds[first.Index];
            bonds.Add(_cores[second.Index].Id, strength);
            _bonds[first.Index] = bonds;
            bonds = _bonds[second.Index];
            bonds.Add(_cores[first.Index].Id, strength);
            _bonds[second.Index] = bonds;
        }

        /// <summary>Someone took hold of a slime that is just flowing into another: what is left of it comes along.</summary>
        internal void StopMergeOf(SlimeBody body)
        {
            for (int i = _merges.Count - 1; i >= 0; i--)
            {
                if (_merges[i].From == body)
                {
                    EndMerge(i);
                }
            }
        }

        /// <summary>
        /// Before a slime is lifted: slimes that already hang together and are light enough become one at once, so nobody
        /// lifts only a part of them.
        /// </summary>
        /// <returns>The slime to lift. It may be a larger one that this slime is flowing into.</returns>
        internal SlimeBody Unite(SlimeBody body)
        {
            float limit = _tuning.MaxLiftedVolume;
            for (var i = 0; i < _merges.Count; i++)
            {
                if (_merges[i].From == body)
                {
                    return VolumeAfterMerges(_merges[i].Into) <= limit ? _merges[i].Into : body;
                }
            }

            SlimeBonds bonds = _bonds[body.Index];
            for (var i = 0; i < _bodies.Count && _merging; i++)
            {
                SlimeBody other = _bodies[i];
                if (other == body || other.IsHeld || !other.Merges || !body.Merges || bonds.Find(_cores[i].Id) < FirmBond
                    || VolumeAfterMerges(body) + VolumeAfterMerges(other) > limit)
                {
                    continue;
                }

                bool smaller = other.Scale <= body.Scale;
                SlimeBody from = smaller ? other : body;
                SlimeBody into = smaller ? body : other;
                if (_cores[from.Index].Merging || _cores[into.Index].MergeTarget != 0)
                {
                    continue;
                }

                StartMerge(new Merge { From = from, Into = into });
                if (!smaller)
                {
                    return into;
                }
            }

            return body;
        }

        /// <summary>True if the collider was registered with <see cref="AddPlayer"/>.</summary>
        internal bool IsPlayer(Collider other) => _players.Contains(other);

        /// <summary>Lets all players pass through one slime, or collide with it again.</summary>
        internal void IgnorePlayers(SlimeBody body, bool ignore)
        {
            for (var i = 0; i < _players.Count; i++)
            {
                body.IgnoreCore(_players[i], ignore);
            }
        }

        /// <summary>True if a player is close to the point. A slime only becomes solid again once nobody stands inside it.</summary>
        internal bool IsPlayerWithin(Vector3 center, float radius)
        {
            for (var i = 0; i < _players.Count; i++)
            {
                if (_players[i] != null && _players[i].bounds.SqrDistance(center) <= radius * radius)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Reports an event, first to the slime itself and then to everyone who listens to the world.</summary>
        internal void Raise(in SlimeImpact impact)
        {
            impact.Body.Raise(impact);
            Impact?.Invoke(impact);
        }

        /// <summary>
        /// Translates a tier of the quality profile for the jobs. The reach shortens its distance if the tier is over its
        /// budget.
        /// </summary>
        private static SlimeTierSettings SettingsOf(SlimeQualityProfile.Tier tier, float reach, bool high)
        {
            return new SlimeTierSettings
            {
                Rate = tier.SimulationRate,
                FrameInterval = tier.FrameInterval,
                SurfaceDetail = tier.SurfaceDetail,
                MaxDistance = math.min(tier.MaxDistance * (high ? HighReach : 1f), reach)
            };
        }

        /// <summary>Copies position and speed from the rigidbodies to the job data and picks the cell size of the grid.</summary>
        private void GatherBodies(int count, float deltaTime)
        {
            var largest = 0.1f;
            for (var i = 0; i < count; i++)
            {
                SlimeBody body = _bodies[i];
                SlimeCore core = _cores[i];
                largest = math.max(largest, core.Scale);
                body.UpdatePassing(core.Loose);
                bool awake = !body.Rigidbody.IsSleeping();
                if (awake)
                {
                    core.CalmTime = core.Awake ? core.CalmTime : 0f;
                    core.PreviousVelocity = core.Velocity;
                    core.Velocity = body.Rigidbody.linearVelocity;
                    core.Position = body.Rigidbody.position;
                }
                else
                {
                    core.PreviousVelocity = core.Velocity = float3.zero;
                }

                core.Awake = awake;
                core.GroundVelocity = body.GroundVelocity;
                _cores[i] = core;
            }

            // Neighbours that are still connected by a bridge must be found in the cells next door.
            _cellSize = 2f * SlimeBody.SoftRadius * largest * (1f + _tuning.Forces.BondReach);
        }

        /// <summary>Asks the physics scene in one batch what is below and around the slimes.</summary>
        private void FindSurroundings(int count)
        {
            var parameters = new QueryParameters(_obstacles, false, QueryTriggerInteraction.Ignore);
            var asked = 0;
            int awakeInterval = count > LargeCrowd ? 2 : 1;
            for (var i = 0; i < count; i++)
            {
                SlimeCore core = _cores[i];
                if ((_step + i) % (core.Awake ? awakeInterval : SleepingQueryInterval) != 0)
                {
                    continue;
                }

                Vector3 center = core.Center;
                _queried[asked] = i;
                _rays[asked] = new RaycastCommand(center, Vector3.down, parameters, core.Scale * 0.77f);
                _overlaps[asked] = new OverlapSphereCommand(center, core.Radius * 1.05f + FeetGap, parameters);
                asked++;
            }

            if (asked == 0)
            {
                return;
            }

            JobHandle rays = RaycastCommand.ScheduleBatch(_rays.GetSubArray(0, asked), _rayHits.GetSubArray(0, asked), 32);
            JobHandle overlaps = OverlapSphereCommand.ScheduleBatch(_overlaps.GetSubArray(0, asked),
                _overlapHits.GetSubArray(0, asked * MaxOverlaps), 32, MaxOverlaps);
            JobHandle.CombineDependencies(rays, overlaps).Complete();
            _concaveTurns = 1 + _concaveSearches / MaxConcaveSearches;
            _concaveSearches = 0;

            for (var i = 0; i < asked; i++)
            {
                int index = _queried[i];
                SlimeBody body = _bodies[index];
                SlimeCore core = _cores[index];
                FindGround(body, ref core, _rayHits[i]);
                _cores[index] = core;
                _nearby[index] = FindObstacles(body, in core, i * MaxOverlaps);
            }
        }

        /// <summary>Decides from the ray hit whether the slime stands, and reads speed, grip and bounce of the surface.</summary>
        private static void FindGround(SlimeBody body, ref SlimeCore core, in RaycastHit hit)
        {
            // The core may rest on both sides of a gap or on a branch, with the ground in the middle a little deeper.
            bool rests = math.lengthsq(core.Velocity) < RestingSpeed * RestingSpeed && math.lengthsq(core.PreviousVelocity) < RestingSpeed * RestingSpeed;
            float reach = (SlimeBody.RestCenterHeight + (rests ? RestingTolerance : GroundTolerance)) * core.Scale + 0.02f;
            core.Grounded = hit.normal.y > (rests ? 0.05f : MinGroundSlope) && !body.Ignores(hit.collider) && hit.distance <= reach && core.Velocity.y < RisingSpeed;
            body.StandOn(core.Grounded ? hit.collider : null);
            SlimeSurface surface = body.Surface;
            core.GroundVelocity = body.GroundVelocity;
            core.GroundGrip = surface != null ? surface.Grip : 1f;
            core.GroundBounce = surface != null ? surface.Bounce : 1f;
        }

        /// <summary>What slimes have touched since the list was last cleared. Whoever reads it has to clear it.</summary>
        internal List<SlimeContact> Contacts => _contacts;

        /// <summary>Remembers a touched surface, unless nobody reads the list.</summary>
        private void AddContact(SlimeBody body, Collider other, Vector3 point, Vector3 normal, float speed)
        {
            if (_contacts.Count < MaxContacts)
            {
                _contacts.Add(new SlimeContact { Body = body, Other = other, Point = point, Normal = normal, Speed = Mathf.Max(speed, 0f) });
            }
        }

        /// <summary>
        /// Measures the shape of the ground below visible slimes that have moved, so their foot can follow it.
        /// A few at a time; those that were left out come first in the next step.
        /// </summary>
        private void FeelGround(int count)
        {
            var parameters = new QueryParameters(_obstacles, false, QueryTriggerInteraction.Ignore);
            var asked = 0;
            int first = _nextGroundSearch % count;
            for (var n = 0; n < count && asked < MaxGroundSearches; n++)
            {
                int index = (first + n) % count;
                _nextGroundSearch = index + 1;
                SlimeCore core = _cores[index];
                SlimeVisual visual = _visuals[index];
                bool stands = core.Grounded && !core.Held;
                if (!stands || !visual.Visible)
                {
                    if (visual.GroundKnown)
                    {
                        visual.GroundKnown = false;
                        _visuals[index] = visual;
                    }

                    continue;
                }

                quaternion rotation = _bodies[index].Rigidbody.rotation;
                float3 forward = math.mul(rotation, new float3(0f, 0f, 1f));
                if (visual.GroundKnown && math.distance(visual.GroundPosition, core.Position) < 0.02f * core.Scale && math.dot(forward, visual.GroundForward) > 0.997f)
                {
                    continue;
                }

                visual.GroundPosition = core.Position;
                visual.GroundForward = forward;
                _visuals[index] = visual;
                for (var i = 0; i < SlimeGround.Samples; i++)
                {
                    float3 from = core.Position + (math.mul(rotation, SlimeGround.Offset(i)) + new float3(0f, GroundSearchHeight, 0f)) * core.Scale;
                    _groundRays[asked * SlimeGround.Samples + i] = new RaycastCommand(from, Vector3.down, parameters, (GroundSearchHeight + GroundSearchDepth) * core.Scale);
                }

                _groundSlimes[asked++] = index;
            }

            if (asked == 0)
            {
                return;
            }

            int rays = asked * SlimeGround.Samples;
            RaycastCommand.ScheduleBatch(_groundRays.GetSubArray(0, rays), _groundHits.GetSubArray(0, rays), 32).Complete();
            for (var n = 0; n < asked; n++)
            {
                SlimeVisual visual = _visuals[_groundSlimes[n]];
                float scale = _cores[_groundSlimes[n]].Scale;
                visual.GroundTarget = default;
                for (var i = 0; i < SlimeGround.Samples; i++)
                {
                    RaycastHit hit = _groundHits[n * SlimeGround.Samples + i];
                    Collider other = hit.collider;
                    float height = other == null ? -GroundSearchDepth : IsPlayer(other) ? 0f : GroundSearchHeight - hit.distance / scale;
                    visual.GroundTarget.Set(i, height);
                }

                visual.GroundKnown = true;
                _visuals[_groundSlimes[n]] = visual;
            }
        }

        /// <summary>Collects the colliders that touch the slime from the side or above. Ground and passing players do not count.</summary>
        private SlimeObstacles FindObstacles(SlimeBody body, in SlimeCore core, int firstHit)
        {
            var found = new SlimeObstacles();
            for (var i = 0; i < MaxOverlaps; i++)
            {
                Collider other = _overlapHits[firstHit + i].collider;
                if (other == null)
                {
                    break;
                }

                if (other == body.Ground || body.Ignores(other))
                {
                    continue;
                }

                if (SlimeObstacleProbe.IsConcave(other))
                {
                    _concaveSearches++;
                    if (!core.Awake || (_step + body.Index) % _concaveTurns != 0)
                    {
                        // Keeps what it found before. Concave shapes usually do not move.
                        return _nearby[body.Index];
                    }
                }

                if (!SlimeObstacleProbe.TryGetPlane(other, core.Center, core.Radius * ObstacleReach, core.Velocity, out float4 plane, out float3 velocity))
                {
                    continue;
                }

                float distance = plane.w - math.dot(plane.xyz, core.Center);
                if (distance < core.Radius * ObstacleReach)
                {
                    found.Add(plane, velocity);
                }

                if (distance < core.Radius && !(other is CharacterController))
                {
                    AddContact(body, other, core.Center + plane.xyz * distance, -plane.xyz, math.dot(core.Velocity - velocity, plane.xyz));
                }
            }

            return found;
        }

        /// <summary>Sorts all slimes into the grid that is used to find neighbours.</summary>
        private JobHandle ScheduleGrid(int count)
        {
            _cells.Clear();
            _gridOutdated = false;
            return new BuildGridJob { Cores = _cores, Cells = _cells.AsParallelWriter(), Spheres = _spheres, CellSize = _cellSize }.Schedule(count, 128);
        }

        /// <summary>Applies the results of the jobs to the rigidbodies and collects the events of this step.</summary>
        private void ApplyResults(int count)
        {
            for (var i = 0; i < count; i++)
            {
                SlimeStepResult result = _results[i];
                SlimeBody body = _bodies[i];
                if (result.MergeInto > 0)
                {
                    _mergeRequests.Add(new Merge { From = body, Into = _bodies[result.MergeInto - 1] });
                }

                if (result.Wake)
                {
                    body.Rigidbody.WakeUp();
                }

                if (result.Sleep)
                {
                    body.Rigidbody.Sleep();
                    continue;
                }

                if (result.Apply)
                {
                    body.Rigidbody.AddForce(result.VelocityChange, ForceMode.VelocityChange);
                }

                if (result.LandingSpeed > 0f)
                {
                    SlimeVisual visual = _visuals[i];
                    visual.Solver.AddSquashImpulse(-result.LandingSpeed * LandingSquash);
                    _visuals[i] = visual;
                    _impacts.Add(new SlimeImpact(SlimeImpactKind.Landed, body, _cores[i].Position, result.LandingSpeed));
                }

                if (result.BumpSpeed > 0f)
                {
                    Vector3 push = math.normalizesafe(_cores[i].Center - result.BumpPoint) * (result.BumpSpeed * BumpDent);
                    body.Dent(result.BumpPoint, push);
                    _impacts.Add(new SlimeImpact(SlimeImpactKind.Bumped, body, result.BumpPoint, result.BumpSpeed));
                }

                if (result.Squeezed)
                {
                    _impacts.Add(new SlimeImpact(SlimeImpactKind.Squeezed, body, _cores[i].Center, 1f));
                }

                if (result.Torn)
                {
                    _impacts.Add(new SlimeImpact(SlimeImpactKind.Torn, body, result.TearPoint, 1f));
                }
            }
        }

        /// <summary>Starts the merges requested in this step, unless one of the two is busy or the result would be too large.</summary>
        private void StartMerges()
        {
            for (var i = 0; i < _mergeRequests.Count; i++)
            {
                Merge merge = _mergeRequests[i];
                // The smaller one must not be swallowing somebody itself, the larger one must not be on its way.
                if (_cores[merge.From.Index].Merging || _cores[merge.Into.Index].MergeTarget != 0
                    || merge.From.Properties.Volume + VolumeAfterMerges(merge.Into) > _tuning.MaxMergedVolume)
                {
                    continue;
                }

                StartMerge(merge);
            }

            _mergeRequests.Clear();
        }

        /// <summary>Lets one slime begin to flow into another. Both must be free for it.</summary>
        private void StartMerge(Merge merge)
        {
            merge.StartVolume = merge.From.Properties.Volume;
            SetMerging(merge.From, true, _cores[merge.Into.Index].Id);
            SetMerging(merge.Into, true, 0);
            SlimeBody.IgnoreCores(merge.From, merge.Into, true);
            _merges.Add(merge);
        }

        /// <summary>The smaller slime flows over bit by bit, so size, colour and firmness change smoothly.</summary>
        private void AdvanceMerges(float deltaTime)
        {
            for (int i = _merges.Count - 1; i >= 0; i--)
            {
                Merge merge = _merges[i];
                SlimeCore from = _cores[merge.From.Index];
                SlimeCore into = _cores[merge.Into.Index];
                float mergeTime = _tuning.MergeTime;
                bool carried = merge.Into.IsHeld || into.Loose;
                if (carried)
                {
                    // Lifted together: the rest comes along and is taken in quickly.
                    mergeTime *= CarriedMergeTime;
                    merge.From.Rigidbody.linearVelocity = merge.Into.Rigidbody.linearVelocity + (Vector3)(into.Center - from.Center) * CarriedPull;
                }

                if (math.distance(from.Center, into.Center) > (from.Radius + into.Radius) * (carried ? 2.5f : 1.3f))
                {
                    EndMerge(i);
                    continue;
                }

                float left = merge.From.Properties.Volume;
                float flow = math.min(merge.StartVolume * deltaTime / mergeTime, left);
                bool done = left - flow < merge.StartVolume * 0.02f;
                merge.Into.Absorb(merge.From, done ? left : flow);
                if (!done)
                {
                    merge.From.FlowInto(merge.Into, left - flow, deltaTime / mergeTime * merge.StartVolume / left);
                    from = _cores[merge.From.Index];
                    from.MergeProgress = 1f - (left - flow) / merge.StartVolume;
                    _cores[merge.From.Index] = from;
                    continue;
                }

                float share = merge.StartVolume / merge.Into.Properties.Volume;
                merge.Into.AddSquash(-1.2f * share);
                _impacts.Add(new SlimeImpact(SlimeImpactKind.Merged, merge.Into, from.Center, share));
                // Ends the merge as well.
                merge.From.gameObject.SetActive(false);
                Destroy(merge.From.gameObject);
            }
        }

        /// <summary>Ends a merge, whether it is finished or was broken off, and makes both slimes solid for each other again.</summary>
        private void EndMerge(int index)
        {
            Merge merge = _merges[index];
            _merges.RemoveAt(index);
            SetMerging(merge.From, false, 0);
            SetMerging(merge.Into, IsReceiving(merge.Into), 0);
            // Broken off before half of it flowed over, the larger one still counts as unmerged.
            if (merge.From.Properties.Volume <= merge.StartVolume * 0.5f)
            {
                merge.Into.IsMerged = true;
            }

            SlimeBody.IgnoreCores(merge.From, merge.Into, false);
        }

        /// <summary>True while at least one other slime flows into this one.</summary>
        private bool IsReceiving(SlimeBody body)
        {
            for (var i = 0; i < _merges.Count; i++)
            {
                if (_merges[i].Into == body)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Volume of a slime once everything has arrived that is currently flowing into it.</summary>
        internal float VolumeAfterMerges(SlimeBody body)
        {
            float volume = body.Properties.Volume;
            for (var i = 0; i < _merges.Count; i++)
            {
                volume += _merges[i].Into == body ? _merges[i].From.Properties.Volume : 0f;
            }

            return volume;
        }

        /// <summary>Marks a slime as merging or not, and restarts its progress. The target is the id of the larger one or 0.</summary>
        private void SetMerging(SlimeBody body, bool merging, int target)
        {
            if (body == null || body.Index < 0)
            {
                return;
            }

            SlimeCore core = _cores[body.Index];
            core.Merging = merging;
            core.MergeTarget = target;
            core.MergeProgress = 0f;
            _cores[body.Index] = core;
            body.Rigidbody.WakeUp();
        }

        /// <summary>Runs last, because listeners may add or remove slimes.</summary>
        private void DispatchImpacts()
        {
            for (var i = 0; i < _impacts.Count; i++)
            {
                if (_impacts[i].Body != null && _impacts[i].Body.Index >= 0)
                {
                    Raise(_impacts[i]);
                }
            }

            _impacts.Clear();
        }

        /// <summary>Tells slime and shader which entry of the instance buffer belongs to them.</summary>
        private void BindRenderer(int index)
        {
            SlimeBody body = _bodies[index];
            body.Index = index;
            _block.SetFloat(IndexId, index);
            body.Renderer.SetPropertyBlock(_block);
            body.Renderer.localBounds = PulledBounds;
        }

        /// <summary>Makes room for the given number of slimes. Doubles the capacity, so it rarely happens.</summary>
        private void Reserve(int count)
        {
            if (count <= _capacity)
            {
                return;
            }

            int capacity = math.max(StartCapacity, _capacity);
            while (capacity < count)
            {
                capacity *= 2;
            }

            Grow(ref _cores, capacity);
            Grow(ref _nextCores, capacity);
            Grow(ref _bonds, capacity);
            Grow(ref _nextBonds, capacity);
            Grow(ref _nearby, capacity);
            Grow(ref _results, capacity);
            Grow(ref _visuals, capacity);
            Grow(ref _faces, capacity);
            Grow(ref _poses, capacity);
            Grow(ref _instances, capacity);
            Grow(ref _rays, capacity);
            Grow(ref _rayHits, capacity);
            Grow(ref _overlaps, capacity);
            Grow(ref _overlapHits, capacity * MaxOverlaps);
            Grow(ref _queried, capacity);
            Grow(ref _spheres, capacity);
            if (_capacity == 0)
            {
                _frustum = new NativeArray<float4>(6, Allocator.Persistent);
                _reach = new NativeArray<float3>(1, Allocator.Persistent);
                _reach[0] = SlimeTierBudgetJob.Farthest;
                _groundRays = new NativeArray<RaycastCommand>(MaxGroundSearches * SlimeGround.Samples, Allocator.Persistent);
                _groundHits = new NativeArray<RaycastHit>(MaxGroundSearches * SlimeGround.Samples, Allocator.Persistent);
                _groundSlimes = new NativeArray<int>(MaxGroundSearches, Allocator.Persistent);
                _transforms = new TransformAccessArray(capacity);
                _cells = new NativeParallelMultiHashMap<int, int>(capacity, Allocator.Persistent);
                _block ??= new MaterialPropertyBlock();
                _cellSize = 1f;
            }

            _cells.Capacity = capacity;
            _gridOutdated = true;
            _buffer?.Release();
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, SlimeInstance.Size);
            _capacity = capacity;
            for (var i = 0; i < _bodies.Count; i++)
            {
                BindRenderer(i);
            }
        }

        /// <summary>Replaces an array with a larger one and keeps its content.</summary>
        private static void Grow<T>(ref NativeArray<T> array, int length) where T : struct
        {
            var larger = new NativeArray<T>(length, Allocator.Persistent);
            if (array.IsCreated)
            {
                NativeArray<T>.Copy(array, larger, array.Length);
                array.Dispose();
            }

            array = larger;
        }

        /// <summary>Breaks off all merges, removes all slimes and frees every native and graphics buffer.</summary>
        private void Release()
        {
            for (int i = _merges.Count - 1; i >= 0; i--)
            {
                EndMerge(i);
            }

            for (var i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].Index = -1;
            }

            _bodies.Clear();
            _held.Clear();
            _impacts.Clear();
            _mergeRequests.Clear();
            if (_capacity == 0)
            {
                return;
            }

            _capacity = 0;
            _cores.Dispose();
            _nextCores.Dispose();
            _bonds.Dispose();
            _nextBonds.Dispose();
            _nearby.Dispose();
            _results.Dispose();
            _visuals.Dispose();
            _faces.Dispose();
            _poses.Dispose();
            _instances.Dispose();
            _rays.Dispose();
            _rayHits.Dispose();
            _groundRays.Dispose();
            _groundHits.Dispose();
            _groundSlimes.Dispose();
            _overlaps.Dispose();
            _overlapHits.Dispose();
            _queried.Dispose();
            _spheres.Dispose();
            _frustum.Dispose();
            _reach.Dispose();
            _cells.Dispose();
            _transforms.Dispose();
            _buffer.Release();
            _buffer = null;
        }
    }
}
