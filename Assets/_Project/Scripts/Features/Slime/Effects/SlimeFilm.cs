using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Slimes
{
    /// <summary>
    /// Slime lying on the floor. Slimes paint height and colour into one map seen from above, which
    /// lets puddles flow together and dry; the map is then drawn as a wet layer over the floor meshes.
    /// Also owns the flying droplets, because they end up in the same map.
    /// Only the floors listed here get dirty. A conveyor needs a film of its own, which moves along with it.
    /// In large surroundings the area can follow the viewer. Other shaders, such as grass, can read that film as well.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(40)]
    public sealed class SlimeFilm : MonoBehaviour
    {
        private const int MaxStamps = 2048;
        private const int MaxDroplets = 512;
        private const float DryingInterval = 1f / 15f;
        private const float DropletGravity = 13f;
        private const float DropletDrop = 4f;

        // Whole map lengths after which the belt offset starts again; keeps the numbers precise.
        private const float ScrollPeriod = 64f;

        // Slime this close to the edge of a moving area is left out, because the area may move on before it is drawn.
        private const float WindowMargin = 2f;

        private const int ColorPass = 0;
        private const int HeightPass = 1;
        private const int DryPass = 2;

        private static readonly int StampsId = Shader.PropertyToID("_Stamps");
        private static readonly int SourceId = Shader.PropertyToID("_Source");
        private static readonly int DryingId = Shader.PropertyToID("_Drying");
        private static readonly int FilmMapId = Shader.PropertyToID("_FilmMap");
        private static readonly int FilmAreaId = Shader.PropertyToID("_FilmArea");
        private static readonly int FilmScrollId = Shader.PropertyToID("_FilmScroll");
        private static readonly int FilmWindowId = Shader.PropertyToID("_FilmWindow");
        private static readonly int WindowMoveId = Shader.PropertyToID("_WindowMove");
        private static readonly int SharedMapId = Shader.PropertyToID("_SlimeFilmMap");
        private static readonly int SharedWindowId = Shader.PropertyToID("_SlimeFilmWindow");
        private static readonly int DropletsId = Shader.PropertyToID("_Droplets");

        [Header("Area")]
        [Tooltip("Edge length of the square around this object that can hold slime, in metres.")]
        [SerializeField, Min(1f)] private float _size = 36f;
        [Tooltip("Pixels along one edge. About 50 per metre give smooth puddles.")]
        [SerializeField, Range(256, 4096)] private int _resolution = 2048;
        [Tooltip("Lets the area move along with the camera. Slime further away than half the size leaves no trail then.")]
        [SerializeField] private bool _followsViewer;
        [Tooltip("Floor meshes that show the film. Their colliders have to be on the same objects.")]
        [SerializeField] private MeshFilter[] _surfaces = System.Array.Empty<MeshFilter>();

        [Tooltip("Only for a conveyor: carries the film along. The belt has to fit into the area.")]
        [SerializeField] private SlimeSurface _belt;

        [Header("Behaviour")]
        [Tooltip("Seconds until a fresh puddle is gone.")]
        [SerializeField, Min(1f)] private float _dryingTime = 14f;
        [Tooltip("How quickly gel levels out and flows into neighbouring puddles.")]
        [SerializeField, Range(0f, 0.8f)] private float _spreading = 0.3f;

        [Header("Assets")]
        [SerializeField] private Material _filmMaterial;
        [SerializeField] private Material _stampMaterial;
        [SerializeField] private Material _dropletMaterial;
        [SerializeField] private Mesh _dropletMesh;

        private readonly Stamp[] _stamps = new Stamp[MaxStamps];
        private readonly Droplet[] _droplets = new Droplet[MaxDroplets];
        private RenderTexture _film;
        private RenderTexture _filmBefore;
        private GraphicsBuffer _stampBuffer;
        private GraphicsBuffer _dropletBuffer;
        private CommandBuffer _commands;
        private MaterialPropertyBlock _stampProperties;
        private MaterialPropertyBlock _filmProperties;
        private MaterialPropertyBlock _dropletProperties;
        private Vector2 _scroll;
        private SlimeWorld _world;
        private Vector2 _window;
        private int _stampCount;
        private int _dropletCount;
        private float _wetUntil;
        private float _undriedTime;

        // Both structs are read by shaders; keep the layout in step with SlimeFilmStamp and SlimeDroplet.
        [StructLayout(LayoutKind.Sequential)]
        private struct Stamp
        {
            public const int Size = 32;
            public Vector2 Center;
            public float Radius;
            public float Height;
            public Vector4 Color;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Droplet
        {
            public const int Size = 48;
            public Vector3 Position;
            public float Radius;
            public Vector3 Velocity;
            public float FloorHeight;

            /// <summary>Linear colour. Alpha is 1 if the droplet leaves a mark, 0 if it falls on something else.</summary>
            public Vector4 Color;
        }

        /// <summary>Creates the maps and buffers. Starts with a dry, empty film.</summary>
        private void OnEnable()
        {
            if (_filmMaterial == null || _stampMaterial == null || _dropletMaterial == null || _dropletMesh == null)
            {
                Debug.LogError("SlimeFilm needs its materials and the droplet mesh. Assign them in the Inspector.", this);
                enabled = false;
                return;
            }

            _film = CreateMap("Slime Film A");
            _filmBefore = CreateMap("Slime Film B");
            _stampBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaxStamps, Stamp.Size);
            _dropletBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaxDroplets, Droplet.Size);
            _commands = new CommandBuffer { name = "Slime Film" };
            _stampProperties = new MaterialPropertyBlock();
            _stampProperties.SetBuffer(StampsId, _stampBuffer);
            _filmProperties = new MaterialPropertyBlock();
            _dropletProperties = new MaterialPropertyBlock();
            _dropletProperties.SetBuffer(DropletsId, _dropletBuffer);
            _stampCount = 0;
            _dropletCount = 0;
            _wetUntil = 0f;
            _world = GetComponentInParent<SlimeWorld>();
            _window = WindowTarget();
        }

        /// <summary>Releases all graphics memory. Film and droplets are gone afterwards.</summary>
        private void OnDisable()
        {
            if (_commands == null)
            {
                return;
            }

            _commands.Release();
            _commands = null;
            _stampBuffer.Release();
            _dropletBuffer.Release();
            Destroy(_film);
            Destroy(_filmBefore);
            if (_followsViewer)
            {
                Shader.SetGlobalVector(SharedWindowId, Vector4.zero);
            }
        }

        /// <summary>Moves the droplets, dries and extends the film, and draws both. A dry film is not updated.</summary>
        private void LateUpdate()
        {
            MoveDroplets(Time.deltaTime);
            Scroll(Time.deltaTime);
            if (_stampCount > 0)
            {
                _wetUntil = Time.time + _dryingTime + 1f;
            }

            if (Time.time < _wetUntil)
            {
                UpdateMap(Time.deltaTime);
                DrawFilm();
            }
            else if (_followsViewer)
            {
                // Nothing to lose in a dry map.
                _window = WindowTarget();
                Shader.SetGlobalVector(SharedWindowId, Vector4.zero);
            }

            if (_dropletCount > 0)
            {
                DrawDroplets();
            }
        }

        /// <summary>Changes with the floors, so nobody relies on an old answer of <see cref="Holds"/>.</summary>
        internal int SurfacesVersion { get; private set; }

        // Without a fixed place the map repeats endlessly, and only a window of its own size is valid.
        private bool Repeats => _belt != null || _followsViewer;

        /// <summary>Where the middle of a moving area should be, in x and z.</summary>
        private Vector2 WindowTarget()
        {
            Camera viewer = _followsViewer && _world != null ? _world.Viewer : null;
            Vector3 middle = viewer != null ? viewer.transform.position : transform.position;
            return new Vector2(middle.x, middle.z);
        }

        /// <summary>Whether slime on this collider becomes visible. Ramps and stairs below a floor belong to it.</summary>
        public bool Holds(Collider floor)
        {
            for (var i = 0; i < _surfaces.Length; i++)
            {
                if (_surfaces[i] != null && floor.transform.IsChildOf(_surfaces[i].transform))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Replaces the floors, for example after the factory was extended.</summary>
        public void SetSurfaces(MeshFilter[] surfaces)
        {
            _surfaces = surfaces;
            SurfacesVersion++;
        }

        /// <summary>Covers a round patch. Repeating it at the same place keeps the patch wet, but does not pile up.</summary>
        /// <param name="radius">Roughly where the film ends while fresh, in metres.</param>
        /// <param name="height">1 is a full layer; lower values dry sooner.</param>
        public void Cover(Vector3 position, float radius, float height, Color color)
        {
            if (_commands == null || _stampCount >= MaxStamps)
            {
                return;
            }

            Vector3 corner = AreaCorner;
            var center = new Vector2((position.x - corner.x) / _size, (position.z - corner.z) / _size);
            if (_followsViewer)
            {
                float reach = _size * 0.5f - WindowMargin - radius;
                if (Mathf.Abs(position.x - _window.x) > reach || Mathf.Abs(position.z - _window.y) > reach)
                {
                    return;
                }
            }
            else if (center.x < 0f || center.x > 1f || center.y < 0f || center.y > 1f)
            {
                return;
            }

            var stamp = new Stamp
            {
                Center = center,
                Radius = radius * 1.05f / _size,
                Height = height,
                Color = color.linear
            };
            if (!Repeats)
            {
                _stamps[_stampCount++] = stamp;
                return;
            }

            // An endless map: what sticks out on one side continues on the other.
            center -= _scroll / _size;
            center.x = Mathf.Repeat(center.x, 1f);
            center.y = Mathf.Repeat(center.y, 1f);
            float x = center.x < 0.5f ? center.x + 1f : center.x - 1f;
            float y = center.y < 0.5f ? center.y + 1f : center.y - 1f;
            AddWrapped(stamp, center);
            AddWrapped(stamp, new Vector2(x, center.y));
            AddWrapped(stamp, new Vector2(center.x, y));
            AddWrapped(stamp, new Vector2(x, y));
        }

        /// <summary>Queues a stamp if it reaches into the map. Coordinates run from 0 to 1.</summary>
        private void AddWrapped(Stamp stamp, Vector2 center)
        {
            float reach = stamp.Radius;
            if (_stampCount < MaxStamps && center.x > -reach && center.x < 1f + reach && center.y > -reach && center.y < 1f + reach)
            {
                stamp.Center = center;
                _stamps[_stampCount++] = stamp;
            }
        }

        /// <summary>Moves the film along with its belt.</summary>
        private void Scroll(float deltaTime)
        {
            if (_belt == null)
            {
                return;
            }

            Vector3 moved = _belt.Velocity * deltaTime;
            float period = _size * ScrollPeriod;
            _scroll.x = Mathf.Repeat(_scroll.x + moved.x, period);
            _scroll.y = Mathf.Repeat(_scroll.y + moved.z, period);
        }

        /// <summary>Irregular splat: a puddle with lobes and a few separate blobs around it.</summary>
        public void Splat(Vector3 position, float radius, Color color)
        {
            const int lobes = 9;
            Cover(position, radius, 1f, color);
            float turn = Random.Range(0f, 360f);
            for (var i = 0; i < lobes; i++)
            {
                float angle = turn + (i + Random.Range(-0.35f, 0.35f)) * 360f / lobes;
                float reach = Random.Range(0.75f, 1.25f);
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (radius * reach);
                Cover(position + offset, radius * Random.Range(0.18f, 0.36f) / reach, Random.Range(0.6f, 0.95f), color);
            }
        }

        /// <summary>Throws droplets outwards that leave their own small marks where they land.</summary>
        /// <param name="ringRadius">Distance from the position at which they start.</param>
        /// <param name="strength">0 dribbles, 1 is a hard splash.</param>
        /// <param name="scale">Size of the slime.</param>
        public void Spray(Vector3 position, float ringRadius, float strength, int count, float scale, Color color)
        {
            if (_commands == null)
            {
                return;
            }

            float speedScale = Mathf.Sqrt(scale) * Mathf.Lerp(0.55f, 1f, strength);
            for (var i = 0; i < count && _dropletCount < MaxDroplets; i++)
            {
                float angle = (i + Random.value) * 2f * Mathf.PI / count;
                var outwards = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // Mostly small drops with a few fat ones in between.
                float size = Random.value;
                var droplet = new Droplet
                {
                    Position = position + outwards * ringRadius + Vector3.up * (0.06f * scale),
                    Velocity = (outwards * Random.Range(0.7f, 2.3f) + Vector3.up * Random.Range(1.6f, 3.9f)) * speedScale,
                    Radius = Mathf.Lerp(0.016f, 0.058f, size * size) * scale
                };
                AddDroplet(droplet, color);
            }
        }

        private Vector3 AreaCorner
        {
            get
            {
                if (_followsViewer)
                {
                    return Vector3.zero;
                }

                Vector3 center = transform.position;
                return new Vector3(center.x - _size * 0.5f, 0f, center.z - _size * 0.5f);
            }
        }

        /// <summary>Creates an empty map. On belts and in a moving area it repeats, so the film can run around endlessly.</summary>
        private RenderTexture CreateMap(string mapName)
        {
            var map = new RenderTexture(_resolution, _resolution, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = mapName,
                wrapMode = Repeats ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            map.Create();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = map;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
            return map;
        }

        /// <summary>A single drop that falls off, for example from slime hanging in the air.</summary>
        public void Drip(Vector3 position, Vector3 velocity, float radius, Color color)
        {
            if (_commands == null || _dropletCount >= MaxDroplets)
            {
                return;
            }

            AddDroplet(new Droplet { Position = position, Velocity = velocity, Radius = radius }, color);
        }

        /// <summary>Completes a droplet with colour and landing spot and lets it fly. The caller checks for free space.</summary>
        private void AddDroplet(Droplet droplet, Color color)
        {
            FindLandingSpot(ref droplet, out bool marks);
            Vector4 linear = color.linear;
            linear.w = marks ? 1f : 0f;
            droplet.Color = linear;
            _droplets[_dropletCount++] = droplet;
        }

        /// <summary>One ray per droplet at launch instead of collision checks every frame.</summary>
        private void FindLandingSpot(ref Droplet droplet, out bool marks)
        {
            float airTime = 2f * Mathf.Max(droplet.Velocity.y, 0f) / DropletGravity;
            Vector3 above = droplet.Position + new Vector3(droplet.Velocity.x * airTime, 0.05f, droplet.Velocity.z * airTime);
            marks = false;
            droplet.FloorHeight = droplet.Position.y - DropletDrop;
            if (Physics.Raycast(above, Vector3.down, out RaycastHit hit, DropletDrop, ~0, QueryTriggerInteraction.Ignore))
            {
                droplet.FloorHeight = hit.point.y;
                marks = Holds(hit.collider);
            }
        }

        /// <summary>Lets the droplets fly. At their landing height they leave a mark, if there is film below, and disappear.</summary>
        private void MoveDroplets(float deltaTime)
        {
            for (int i = _dropletCount - 1; i >= 0; i--)
            {
                ref Droplet droplet = ref _droplets[i];
                droplet.Velocity.y -= DropletGravity * deltaTime;
                droplet.Position += droplet.Velocity * deltaTime;
                if (droplet.Position.y > droplet.FloorHeight)
                {
                    continue;
                }

                if (droplet.Color.w > 0f)
                {
                    Color color = ((Color)droplet.Color).gamma;
                    Cover(droplet.Position, droplet.Radius * 2.6f, 0.9f, color);
                }

                _droplets[i] = _droplets[--_dropletCount];
            }
        }

        /// <summary>Draws the queued stamps into the film and dries it at fixed intervals.</summary>
        private void UpdateMap(float deltaTime)
        {
            _commands.Clear();
            _undriedTime += deltaTime;
            if (_undriedTime >= DryingInterval)
            {
                (_film, _filmBefore) = (_filmBefore, _film);
                _commands.SetGlobalTexture(SourceId, _filmBefore);
                _commands.SetGlobalVector(DryingId, new Vector4(_undriedTime / _dryingTime, _spreading, _followsViewer ? 1f : 0f, 0f));
                if (_followsViewer)
                {
                    MoveWindow();
                }

                _commands.SetRenderTarget(_film, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
                _commands.DrawProcedural(Matrix4x4.identity, _stampMaterial, DryPass, MeshTopology.Triangles, 3);
                _undriedTime = 0f;
            }

            if (_stampCount > 0)
            {
                _stampBuffer.SetData(_stamps, 0, 0, _stampCount);
                _commands.SetRenderTarget(_film, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                _commands.DrawProcedural(Matrix4x4.identity, _stampMaterial, ColorPass, MeshTopology.Triangles, 6, _stampCount, _stampProperties);
                _commands.DrawProcedural(Matrix4x4.identity, _stampMaterial, HeightPass, MeshTopology.Triangles, 6, _stampCount, _stampProperties);
                _stampCount = 0;
            }

            Graphics.ExecuteCommandBuffer(_commands);
        }

        /// <summary>Moves the area to the viewer. The drying pass empties the parts of the map that now mean another place.</summary>
        private void MoveWindow()
        {
            Vector2 target = WindowTarget();
            if ((target - _window).sqrMagnitude > WindowMargin * WindowMargin)
            {
                // After a jump the queued stamps may lie outside.
                _stampCount = 0;
            }

            _commands.SetGlobalVector(WindowMoveId, new Vector4(_window.x, _window.y, target.x, target.y) / _size);
            _window = target;
        }

        /// <summary>Whether a surface reaches into the moving area. Everything else need not be drawn.</summary>
        private bool IsInWindow(Mesh mesh, Matrix4x4 place)
        {
            Vector3 middle = place.MultiplyPoint3x4(mesh.bounds.center);
            Vector3 reach = place.lossyScale;
            float radius = mesh.bounds.extents.magnitude * Mathf.Max(reach.x, reach.y, reach.z) + _size * 0.5f;
            return Mathf.Abs(middle.x - _window.x) < radius && Mathf.Abs(middle.z - _window.y) < radius;
        }

        /// <summary>Draws the film over all assigned surfaces.</summary>
        private void DrawFilm()
        {
            Vector3 corner = AreaCorner;
            _filmProperties.SetTexture(FilmMapId, _film);
            _filmProperties.SetVector(FilmAreaId, new Vector4(corner.x, corner.z, 1f / _size, 0f));
            _filmProperties.SetVector(FilmScrollId, _scroll);
            var window = new Vector4(_window.x, _window.y, _size * 0.5f, 1f / _size);
            _filmProperties.SetVector(FilmWindowId, _followsViewer ? window : Vector4.zero);
            if (_followsViewer)
            {
                Shader.SetGlobalTexture(SharedMapId, _film);
                Shader.SetGlobalVector(SharedWindowId, window);
            }

            var parameters = new RenderParams(_filmMaterial)
            {
                matProps = _filmProperties,
                layer = gameObject.layer,
                receiveShadows = true,
                shadowCastingMode = ShadowCastingMode.Off
            };
            for (var i = 0; i < _surfaces.Length; i++)
            {
                MeshFilter surface = _surfaces[i];
                if (surface == null || surface.sharedMesh == null)
                {
                    continue;
                }

                Mesh mesh = surface.sharedMesh;
                if (_followsViewer && !IsInWindow(mesh, surface.transform.localToWorldMatrix))
                {
                    continue;
                }

                for (var part = 0; part < mesh.subMeshCount; part++)
                {
                    Graphics.RenderMesh(parameters, mesh, part, surface.transform.localToWorldMatrix);
                }
            }
        }

        /// <summary>Draws all flying droplets at once.</summary>
        private void DrawDroplets()
        {
            _dropletBuffer.SetData(_droplets, 0, 0, _dropletCount);
            var parameters = new RenderParams(_dropletMaterial)
            {
                matProps = _dropletProperties,
                layer = gameObject.layer,
                receiveShadows = true,
                shadowCastingMode = ShadowCastingMode.Off,
                worldBounds = new Bounds(_followsViewer ? new Vector3(_window.x, transform.position.y, _window.y) : transform.position, new Vector3(_size, 80f, _size))
            };
            Graphics.RenderMeshPrimitives(parameters, _dropletMesh, 0, _dropletCount);
        }

        /// <summary>Shows the area covered by the film in the Scene view.</summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.7f, 0.8f);
            Gizmos.DrawWireCube(transform.position, new Vector3(_size, 0f, _size));
        }
    }
}
