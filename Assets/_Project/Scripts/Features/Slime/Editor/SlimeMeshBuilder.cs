using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Slimes.Editor
{
    /// <summary>
    /// Turns a sculpt from <see cref="SlimeSculpts"/> into an even, smooth mesh.
    /// Object space: base on y = 0, face along +Z, roughly 1.3 units wide and 1.15 units tall.
    /// </summary>
    public static class SlimeMeshBuilder
    {
        private const int RelaxIterations = 6;
        private const int ThicknessSteps = 40;
        private const float GroundBlend = 0.075f;
        private const float MaxThickness = 1.1f;

        // Only set while Build runs.
        [NoAutoStaticsCleanup]
        private static Func<Vector3, float> s_sculpt;

        private static readonly Vector3 BoundsMin = new Vector3(-0.90f, -0.25f, -0.90f);
        private static readonly Vector3 BoundsMax = new Vector3(0.90f, 1.35f, 0.90f);

        /// <summary>
        /// Creates a closed, smooth mesh from a distance function. Colours carry thickness (r) and ambient occlusion (g).
        /// </summary>
        public static Mesh Build(string name, float cellSize, Func<Vector3, float> sculpt)
        {
            s_sculpt = sculpt;
            Vector3Int cells = Vector3Int.CeilToInt((BoundsMax - BoundsMin) / cellSize);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            ExtractSurface(cells, cellSize, vertices, triangles);
            Relax(vertices, triangles);

            var normals = new Vector3[vertices.Count];
            var colors = new Color[vertices.Count];
            var uvs = new Vector2[vertices.Count];
            for (var i = 0; i < vertices.Count; i++)
            {
                Vector3 position = vertices[i];
                Vector3 normal = Gradient(position, 0.006f);
                normals[i] = normal;
                colors[i] = new Color(Thickness(position, normal), Occlusion(position, normal), 0f, 1f);
                uvs[i] = new Vector2(0.5f - position.x / 1.5f, position.y / 1.2f);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.Optimize();
            s_sculpt = null;
            return mesh;
        }

        /// <summary>Signed distance to the sculpt, cut off flat at the ground. Negative inside.</summary>
        private static float Distance(Vector3 p)
        {
            return SlimeSculpts.SmoothIntersection(s_sculpt(p), -p.y, GroundBlend);
        }

        /// <summary>Direction in which the distance grows fastest. On the surface that is the normal.</summary>
        private static Vector3 Gradient(Vector3 p, float epsilon)
        {
            return new Vector3(
                Distance(p + new Vector3(epsilon, 0f, 0f)) - Distance(p - new Vector3(epsilon, 0f, 0f)),
                Distance(p + new Vector3(0f, epsilon, 0f)) - Distance(p - new Vector3(0f, epsilon, 0f)),
                Distance(p + new Vector3(0f, 0f, epsilon)) - Distance(p - new Vector3(0f, 0f, epsilon))).normalized;
        }

        /// <summary>Moves a point that is close to the surface onto it.</summary>
        private static Vector3 ProjectToSurface(Vector3 p)
        {
            for (var i = 0; i < 4; i++)
            {
                p -= Gradient(p, 0.002f) * Distance(p);
            }

            return p;
        }

        /// <summary>How much gel lies behind a point of the surface, from 0 to 1. The shader uses it for light shining through.</summary>
        private static float Thickness(Vector3 position, Vector3 normal)
        {
            const float step = MaxThickness / ThicknessSteps;
            for (var i = 1; i <= ThicknessSteps; i++)
            {
                if (Distance(position - normal * (i * step)) > 0f)
                {
                    return i / (float)ThicknessSteps;
                }
            }

            return 1f;
        }

        /// <summary>How much ambient light reaches a point of the surface, from 0 to 1. The ground also blocks light.</summary>
        private static float Occlusion(Vector3 position, Vector3 normal)
        {
            var occlusion = 0f;
            var weight = 1f;
            for (var i = 1; i <= 5; i++)
            {
                float reach = i * 0.055f;
                Vector3 sample = position + normal * reach;
                occlusion += Mathf.Max(reach - Mathf.Min(Distance(sample), sample.y), 0f) * weight;
                weight *= 0.72f;
            }

            return Mathf.Clamp01(1f - occlusion * 1.7f);
        }

        /// <summary>Surface nets: one vertex per crossed cell, one quad per crossed grid edge.</summary>
        private static void ExtractSurface(Vector3Int cells, float cellSize, List<Vector3> vertices, List<int> triangles)
        {
            Vector3Int points = cells + Vector3Int.one;
            var field = new float[points.x * points.y * points.z];
            for (var z = 0; z < points.z; z++)
            {
                for (var y = 0; y < points.y; y++)
                {
                    for (var x = 0; x < points.x; x++)
                    {
                        field[Index(x, y, z, points)] = Distance(BoundsMin + new Vector3(x, y, z) * cellSize);
                    }
                }
            }

            var cellVertices = new int[cells.x * cells.y * cells.z];
            var corners = new float[8];
            for (var z = 0; z < cells.z; z++)
            {
                for (var y = 0; y < cells.y; y++)
                {
                    for (var x = 0; x < cells.x; x++)
                    {
                        int cell = Index(x, y, z, cells);
                        cellVertices[cell] = -1;
                        if (!TryPlaceVertex(field, points, corners, x, y, z, out Vector3 offset))
                        {
                            continue;
                        }

                        cellVertices[cell] = vertices.Count;
                        vertices.Add(ProjectToSurface(BoundsMin + (new Vector3(x, y, z) + offset) * cellSize));
                    }
                }
            }

            for (var z = 1; z < cells.z; z++)
            {
                for (var y = 1; y < cells.y; y++)
                {
                    for (var x = 1; x < cells.x; x++)
                    {
                        bool inside = field[Index(x, y, z, points)] < 0f;
                        if (inside != field[Index(x + 1, y, z, points)] < 0f)
                        {
                            AddQuad(vertices, triangles, inside,
                                cellVertices[Index(x, y - 1, z - 1, cells)], cellVertices[Index(x, y, z - 1, cells)],
                                cellVertices[Index(x, y, z, cells)], cellVertices[Index(x, y - 1, z, cells)]);
                        }

                        if (inside != field[Index(x, y + 1, z, points)] < 0f)
                        {
                            AddQuad(vertices, triangles, inside,
                                cellVertices[Index(x - 1, y, z - 1, cells)], cellVertices[Index(x - 1, y, z, cells)],
                                cellVertices[Index(x, y, z, cells)], cellVertices[Index(x, y, z - 1, cells)]);
                        }

                        if (inside != field[Index(x, y, z + 1, points)] < 0f)
                        {
                            AddQuad(vertices, triangles, inside,
                                cellVertices[Index(x - 1, y - 1, z, cells)], cellVertices[Index(x, y - 1, z, cells)],
                                cellVertices[Index(x, y, z, cells)], cellVertices[Index(x - 1, y, z, cells)]);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Finds the vertex of a cell as the average of all edges the surface crosses. False if it does not pass through.
        /// </summary>
        private static bool TryPlaceVertex(float[] field, Vector3Int points, float[] corners, int x, int y, int z, out Vector3 offset)
        {
            offset = Vector3.zero;
            var insideCount = 0;
            for (var i = 0; i < 8; i++)
            {
                corners[i] = field[Index(x + (i & 1), y + ((i >> 1) & 1), z + (i >> 2), points)];
                insideCount += corners[i] < 0f ? 1 : 0;
            }

            if (insideCount == 0 || insideCount == 8)
            {
                return false;
            }

            var crossings = 0;
            for (var a = 0; a < 8; a++)
            {
                for (var axis = 0; axis < 3; axis++)
                {
                    int b = a | (1 << axis);
                    if (b == a || corners[a] < 0f == corners[b] < 0f)
                    {
                        continue;
                    }

                    var start = new Vector3(a & 1, (a >> 1) & 1, a >> 2);
                    var end = new Vector3(b & 1, (b >> 1) & 1, b >> 2);
                    offset += Vector3.Lerp(start, end, corners[a] / (corners[a] - corners[b]));
                    crossings++;
                }
            }

            offset /= crossings;
            return true;
        }

        /// <summary>Adds two triangles for four neighbouring cells. <paramref name="flip"/> turns the side that faces outwards.</summary>
        private static void AddQuad(List<Vector3> vertices, List<int> triangles, bool flip, int a, int b, int c, int d)
        {
            if (flip)
            {
                (b, d) = (d, b);
            }

            // Split along the shorter diagonal to keep triangles compact.
            bool shortAc = (vertices[a] - vertices[c]).sqrMagnitude <= (vertices[b] - vertices[d]).sqrMagnitude;
            if (shortAc)
            {
                AddTriangle(triangles, a, c, b);
                AddTriangle(triangles, a, d, c);
            }
            else
            {
                AddTriangle(triangles, a, d, b);
                AddTriangle(triangles, b, d, c);
            }
        }

        /// <summary>Adds the three corners of a triangle.</summary>
        private static void AddTriangle(List<int> triangles, int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>Evens out triangle sizes by smoothing, then snaps every vertex back onto the sculpted surface.</summary>
        private static void Relax(List<Vector3> vertices, List<int> triangles)
        {
            var sums = new Vector3[vertices.Count];
            var counts = new int[vertices.Count];
            for (var iteration = 0; iteration < RelaxIterations; iteration++)
            {
                Array.Clear(sums, 0, sums.Length);
                Array.Clear(counts, 0, counts.Length);
                for (var i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i];
                    int b = triangles[i + 1];
                    int c = triangles[i + 2];
                    sums[a] += vertices[b] + vertices[c];
                    sums[b] += vertices[c] + vertices[a];
                    sums[c] += vertices[a] + vertices[b];
                    counts[a] += 2;
                    counts[b] += 2;
                    counts[c] += 2;
                }

                for (var i = 0; i < vertices.Count; i++)
                {
                    vertices[i] = ProjectToSurface(Vector3.Lerp(vertices[i], sums[i] / counts[i], 0.6f));
                }
            }
        }

        /// <summary>Position of a grid point in the flat array.</summary>
        private static int Index(int x, int y, int z, Vector3Int size)
        {
            return x + size.x * (y + size.y * z);
        }
    }
}
