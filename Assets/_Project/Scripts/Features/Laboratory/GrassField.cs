using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Laboratory
{
    /// <summary>
    /// Draws thousands of small plants without an object for each of them. They are sorted into cells, and only cells in
    /// view and in reach are drawn. The plants cannot be touched and have no colliders.
    /// </summary>
    [ExecuteAlways]
    public sealed class GrassField : MonoBehaviour
    {
        private const float CellSize = 12f;
        // Unity draws at most this many instances at once.
        private const int MaxInstances = 1023;
        private const float PlantHeight = 1f;
        // Spreads the turns of neighbouring plants evenly.
        private const float GoldenAngle = 137.5f;
        private static readonly int ReachId = Shader.PropertyToID("_MapGrassReach");

        [SerializeField] private Mesh _mesh;
        [Tooltip("One per submesh, with GPU instancing switched on.")]
        [SerializeField] private Material[] _materials;
        [SerializeField] private GrassSpots _spots;

        private readonly List<Cell> _cells = new List<Cell>();
        private readonly Plane[] _planes = new Plane[6];
        private float _density = 1f;
        private float _distance = 45f;

        private sealed class Cell
        {
            public Bounds Bounds;
            public Matrix4x4[] Plants;
        }

        /// <summary>Sets how many plants are drawn, from 0 to 1, and how many metres away the last ones stand.</summary>
        public void Show(float density, float distance)
        {
            _density = Mathf.Clamp01(density);
            _distance = Mathf.Max(0f, distance);
            // The shader lets plants shrink away towards this distance, so none of them pops up.
            Shader.SetGlobalFloat(ReachId, _distance);
        }

        /// <summary>Prepares the cells and draws for every camera from now on.</summary>
        private void OnEnable()
        {
            BuildCells();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        /// <summary>Stops drawing.</summary>
        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            _cells.Clear();
        }

        /// <summary>Sorts all plants into square cells.</summary>
        private void BuildCells()
        {
            _cells.Clear();
            if (_spots == null)
            {
                return;
            }

            var sorted = new Dictionary<Vector2Int, List<Matrix4x4>>();
            Vector4[] spots = _spots.Spots;
            Vector2[] slopes = _spots.Slopes;
            for (var i = 0; i < spots.Length; i++)
            {
                Vector4 spot = spots[i];
                var key = new Vector2Int(Mathf.FloorToInt(spot.x / CellSize), Mathf.FloorToInt(spot.z / CellSize));
                if (!sorted.TryGetValue(key, out List<Matrix4x4> plants))
                {
                    plants = new List<Matrix4x4>();
                    sorted.Add(key, plants);
                }

                // Cells are limited to one draw call. More plants than that cannot be told apart anyway.
                if (plants.Count < MaxInstances)
                {
                    // Leaning with the slope gives the blades the same light as the ground below them.
                    var up = new Vector3(slopes[i].x, Mathf.Sqrt(Mathf.Max(0f, 1f - slopes[i].sqrMagnitude)), slopes[i].y);
                    Quaternion turn = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, i * GoldenAngle, 0f);
                    plants.Add(Matrix4x4.TRS(spot, turn, Vector3.one * spot.w));
                }
            }

            foreach (List<Matrix4x4> plants in sorted.Values)
            {
                var bounds = new Bounds(plants[0].GetPosition(), Vector3.zero);
                foreach (Matrix4x4 plant in plants)
                {
                    bounds.Encapsulate(plant.GetPosition());
                }

                bounds.Expand(PlantHeight * 2f);
                _cells.Add(new Cell { Bounds = bounds, Plants = plants.ToArray() });
            }
        }

        /// <summary>Draws the visible cells for one camera.</summary>
        private void Draw(ScriptableRenderContext context, Camera viewer)
        {
            if (_mesh == null || _density <= 0f || viewer.cameraType == CameraType.Preview || (viewer.cullingMask & (1 << gameObject.layer)) == 0)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(viewer, _planes);
            Vector3 eye = viewer.transform.position;
            for (var i = 0; i < _cells.Count; i++)
            {
                Cell cell = _cells[i];
                int count = Mathf.CeilToInt(cell.Plants.Length * _density);
                if (cell.Bounds.SqrDistance(eye) > _distance * _distance || !GeometryUtility.TestPlanesAABB(_planes, cell.Bounds))
                {
                    continue;
                }

                for (var part = 0; part < _materials.Length; part++)
                {
                    var settings = new RenderParams(_materials[part])
                    {
                        camera = viewer, worldBounds = cell.Bounds, layer = gameObject.layer, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off
                    };
                    Graphics.RenderMeshInstanced(settings, _mesh, part, cell.Plants, count);
                }
            }
        }
    }
}
