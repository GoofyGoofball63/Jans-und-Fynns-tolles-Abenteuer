using System;
using UnityEditor;
using UnityEngine;

namespace Slimes.Editor
{
    /// <summary>Rebuilds the slime meshes after changing a shape in <see cref="SlimeSculpts"/>.</summary>
    public static class SlimeMeshMenu
    {
        private const string MeshFolder = "Assets/_Project/Art/Slime/Meshes";

        /// <summary>Menu command: builds the meshes of all shapes again. Needed after changes to the sculpts or the mesh builder.</summary>
        [MenuItem("Tools/Slime/Rebuild Meshes")]
        public static void RebuildMeshes()
        {
            // The curl was the first shape and keeps its asset names, so existing references stay valid.
            Rebuild("Slime", SlimeSculpts.Curl);
            Rebuild("Slime_Round", SlimeSculpts.Round);
            Rebuild("Slime_Ears", SlimeSculpts.Ears);
            Rebuild("Slime_Cube", SlimeSculpts.Cube);
            Rebuild("Slime_Bobble", SlimeSculpts.Bobble);
            Rebuild("Slime_Dollop", SlimeSculpts.Dollop);
            Rebuild("Slime_Lumps", SlimeSculpts.Lumps);
            Rebuild("Slime_Mound", SlimeSculpts.Mound);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Builds one shape in all quality tiers.</summary>
        private static void Rebuild(string name, Func<Vector3, float> sculpt)
        {
            Rebuild($"{name}_High", 0.026f, sculpt);
            Rebuild($"{name}_Medium", 0.05f, sculpt);
            Rebuild($"{name}_Low", 0.085f, sculpt);
            Rebuild($"{name}_Minimal", 0.16f, sculpt);
        }

        /// <summary>Builds one mesh asset, or updates the existing one.</summary>
        private static void Rebuild(string name, float cellSize, Func<Vector3, float> sculpt)
        {
            string path = $"{MeshFolder}/{name}.asset";
            Mesh built = SlimeMeshBuilder.Build(name, cellSize, sculpt);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(built, path);
                return;
            }

            // Copy into the existing asset so prefabs and shapes keep their references.
            EditorUtility.CopySerialized(built, existing);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(built);
        }
    }
}