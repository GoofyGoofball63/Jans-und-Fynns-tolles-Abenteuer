using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Slimes
{
    /// <summary>
    /// Slime sticking to walls, fences, furniture and everything else that is not covered by <see cref="SlimeFilm"/>.
    /// The touched object is drawn a second time with a wet layer that only shows around the smears, so they fit every
    /// shape. Smears belong to their object and move along with it. On upright sides they slowly run down.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(41)]
    public sealed class SlimeSmears : MonoBehaviour
    {
        private const int MaxSmears = 192;
        private const int MaxPerObject = 48;

        // Same number as in SlimeSmear.shader.
        private const int MaxPerDraw = 16;

        // How far a smear reaches beyond its radius, including what runs down.
        private const float Reach = 2.2f;

        private static readonly int PlacesId = Shader.PropertyToID("_SmearPlaces");
        private static readonly int NormalsId = Shader.PropertyToID("_SmearNormals");
        private static readonly int ColorsId = Shader.PropertyToID("_SmearColors");
        private static readonly int AgesId = Shader.PropertyToID("_SmearAges");
        private static readonly int CountId = Shader.PropertyToID("_SmearCount");

        [Tooltip("Seconds until a smear is gone after the last touch.")]
        [SerializeField, Min(1f)] private float _dryingTime = 14f;
        [SerializeField] private Material _material;

        private readonly Dictionary<Collider, Target> _targets = new Dictionary<Collider, Target>();
        private readonly List<Target> _dirty = new List<Target>();
        private readonly Vector4[] _places = new Vector4[MaxPerDraw];
        private readonly Vector4[] _normals = new Vector4[MaxPerDraw];
        private readonly Vector4[] _colors = new Vector4[MaxPerDraw];
        private readonly float[] _ages = new float[MaxPerDraw];
        private MaterialPropertyBlock _properties;

        /// <summary>An object with slime on it.</summary>
        private sealed class Target
        {
            public Transform Root;
            public readonly List<MeshFilter> Meshes = new List<MeshFilter>();
            public readonly List<Smear> Smears = new List<Smear>();
        }

        /// <summary>Place and direction are relative to the object.</summary>
        private struct Smear
        {
            public Vector3 Place;
            public Vector3 Normal;
            public float Radius;
            public float Seed;
            public float Born;
            public float Touched;
            public Color Color;
        }

        /// <summary>Number of smears that are still wet.</summary>
        public int Count { get; private set; }

        /// <summary>Checks the material.</summary>
        private void OnEnable()
        {
            if (_material == null)
            {
                Debug.LogError("SlimeSmears needs its material. Assign it in the Inspector.", this);
                enabled = false;
                return;
            }

            _properties = new MaterialPropertyBlock();
        }

        /// <summary>Forgets all smears.</summary>
        private void OnDisable()
        {
            _targets.Clear();
            _dirty.Clear();
            Count = 0;
        }

        /// <summary>Removes dry smears and draws the others.</summary>
        private void LateUpdate()
        {
            for (int i = _dirty.Count - 1; i >= 0; i--)
            {
                Target target = _dirty[i];
                if (target.Root == null)
                {
                    Count -= target.Smears.Count;
                    target.Smears.Clear();
                }

                for (int k = target.Smears.Count - 1; k >= 0; k--)
                {
                    if (Time.time - target.Smears[k].Touched > _dryingTime)
                    {
                        target.Smears.RemoveAt(k);
                        Count--;
                    }
                }

                if (target.Smears.Count == 0)
                {
                    _dirty.RemoveAt(i);
                    continue;
                }

                Draw(target);
            }

            if (_dirty.Count == 0 && _targets.Count > 0)
            {
                // Objects may change or disappear while nothing is known about them.
                _targets.Clear();
            }
        }

        /// <summary>Leaves slime on an object. Touching the same place again keeps it wet, but does not pile up.</summary>
        /// <param name="normal">Away from the surface, towards the slime.</param>
        /// <param name="radius">Roughly where the smear ends while fresh, in metres.</param>
        public void Add(Collider touched, Vector3 point, Vector3 normal, float radius, Color color)
        {
            if (!isActiveAndEnabled || touched == null)
            {
                return;
            }

            Target target = TargetOf(touched);
            if (target.Meshes.Count == 0)
            {
                return;
            }

            Vector3 place = target.Root.InverseTransformPoint(point);
            Vector3 direction = target.Root.InverseTransformDirection(normal);
            for (var i = 0; i < target.Smears.Count; i++)
            {
                Smear known = target.Smears[i];
                if (Vector3.Dot(known.Normal, direction) > 0.7f && Vector3.Distance(target.Root.TransformPoint(known.Place), point) < known.Radius * 0.45f)
                {
                    known.Touched = Time.time;
                    known.Radius = Mathf.Max(known.Radius, radius);
                    known.Color = Color.Lerp(known.Color, color.linear, 0.2f);
                    target.Smears[i] = known;
                    return;
                }
            }

            if (target.Smears.Count >= MaxPerObject)
            {
                target.Smears.RemoveAt(0);
                Count--;
            }
            else if (Count >= MaxSmears)
            {
                RemoveOldest();
            }

            if (target.Smears.Count == 0 && !_dirty.Contains(target))
            {
                _dirty.Add(target);
            }

            target.Smears.Add(new Smear
            {
                Place = place,
                Normal = direction,
                Radius = radius,
                Seed = Random.value * 50f,
                Born = Time.time,
                Touched = Time.time,
                Color = color.linear
            });
            Count++;
        }

        /// <summary>Makes room for a new smear.</summary>
        private void RemoveOldest()
        {
            Target oldest = null;
            foreach (Target target in _dirty)
            {
                // The first one of a list is the oldest of its object.
                if (target.Smears.Count > 0 && (oldest == null || target.Smears[0].Born < oldest.Smears[0].Born))
                {
                    oldest = target;
                }
            }

            if (oldest != null)
            {
                oldest.Smears.RemoveAt(0);
                Count--;
            }
        }

        /// <summary>Finds out once per collider which meshes belong to it.</summary>
        private Target TargetOf(Collider touched)
        {
            if (_targets.TryGetValue(touched, out Target target))
            {
                return target;
            }

            // Colliders are often children of the visible object. Objects without a mesh are only groups.
            Transform root = touched.transform;
            MeshFilter[] meshes = root.GetComponentsInChildren<MeshFilter>();
            while (meshes.Length == 0 && root.parent != null)
            {
                root = root.parent;
                meshes = root.GetComponents<MeshFilter>();
            }

            foreach (Target other in _targets.Values)
            {
                if (other.Root == root)
                {
                    _targets.Add(touched, other);
                    return other;
                }
            }

            target = new Target { Root = root };
            _targets.Add(touched, target);
            foreach (MeshFilter mesh in meshes)
            {
                if (mesh.sharedMesh != null && mesh.TryGetComponent(out MeshRenderer view) && view.enabled && !IsSimpleModel(view))
                {
                    target.Meshes.Add(mesh);
                }
            }

            return target;
        }

        /// <summary>Whether this is only shown from far away, in place of a better model.</summary>
        private static bool IsSimpleModel(MeshRenderer view)
        {
            var group = view.GetComponentInParent<LODGroup>();
            if (group == null)
            {
                return false;
            }

            LOD[] levels = group.GetLODs();
            for (var i = 1; i < levels.Length; i++)
            {
                if (System.Array.IndexOf(levels[i].renderers, view) >= 0)
                {
                    return System.Array.IndexOf(levels[0].renderers, view) < 0;
                }
            }

            return false;
        }

        /// <summary>Draws the smears of one object, several at once.</summary>
        private void Draw(Target target)
        {
            for (var first = 0; first < target.Smears.Count; first += MaxPerDraw)
            {
                int count = Mathf.Min(MaxPerDraw, target.Smears.Count - first);
                for (var i = 0; i < count; i++)
                {
                    Smear smear = target.Smears[first + i];
                    Vector4 place = target.Root.TransformPoint(smear.Place);
                    place.w = smear.Radius;
                    Vector4 normal = target.Root.TransformDirection(smear.Normal);
                    normal.w = smear.Seed;
                    Vector4 color = smear.Color;
                    color.w = 1f - Mathf.Clamp01((Time.time - smear.Touched) / _dryingTime);
                    _places[i] = place;
                    _normals[i] = normal;
                    _colors[i] = color;
                    _ages[i] = Time.time - smear.Born;
                }

                _properties.SetVectorArray(PlacesId, _places);
                _properties.SetVectorArray(NormalsId, _normals);
                _properties.SetVectorArray(ColorsId, _colors);
                _properties.SetFloatArray(AgesId, _ages);
                _properties.SetInteger(CountId, count);
                DrawMeshes(target, count);
            }
        }

        /// <summary>Draws the parts of the object that the current smears can reach.</summary>
        private void DrawMeshes(Target target, int count)
        {
            var parameters = new RenderParams(_material)
            {
                matProps = _properties,
                layer = gameObject.layer,
                receiveShadows = true,
                shadowCastingMode = ShadowCastingMode.Off
            };
            foreach (MeshFilter filter in target.Meshes)
            {
                if (filter == null || filter.sharedMesh == null || !filter.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Mesh mesh = filter.sharedMesh;
                for (var part = 0; part < mesh.subMeshCount; part++)
                {
                    if (IsReached(mesh.GetSubMesh(part).bounds, filter.transform, count))
                    {
                        Graphics.RenderMesh(parameters, mesh, part, filter.transform.localToWorldMatrix);
                    }
                }
            }
        }

        /// <summary>Whether any of the current smears is close to a part of a mesh.</summary>
        private bool IsReached(Bounds bounds, Transform owner, int count)
        {
            Vector3 scale = owner.lossyScale;
            float smallest = Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            for (var i = 0; i < count; i++)
            {
                float reach = _places[i].w * Reach;
                if (bounds.SqrDistance(owner.InverseTransformPoint(_places[i])) * smallest * smallest < reach * reach)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
