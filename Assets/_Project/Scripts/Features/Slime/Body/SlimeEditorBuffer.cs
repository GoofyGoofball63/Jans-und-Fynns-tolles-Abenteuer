#if UNITY_EDITOR
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Gives the slime shader one empty entry while no <see cref="SlimeWorld"/> is running. Without it
    /// slimes would be invisible in the scene and prefab view.
    /// </summary>
    [InitializeOnLoad]
    internal static class SlimeEditorBuffer
    {
        private static readonly int InstancesId = Shader.PropertyToID("_SlimeInstances");

        // Has to survive play mode. Dispose releases it.
        [NoAutoStaticsCleanup]
        private static GraphicsBuffer s_buffer;

        /// <summary>Creates the buffer when the editor loads and releases it before scripts are reloaded or the editor quits.</summary>
        static SlimeEditorBuffer()
        {
            EditorApplication.delayCall += Create;
            EditorApplication.playModeStateChanged += _ => Create();
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            EditorApplication.quitting += Dispose;
        }

        /// <summary>Binds a buffer with a single slime at rest, so the shader has valid data outside of play mode.</summary>
        private static void Create()
        {
            if (s_buffer == null)
            {
                s_buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, SlimeInstance.Size);
                s_buffer.SetData(new byte[SlimeInstance.Size]);
            }

            Shader.SetGlobalBuffer(InstancesId, s_buffer);
        }

        /// <summary>Releases the graphics memory. Safe to call more than once.</summary>
        private static void Dispose()
        {
            s_buffer?.Dispose();
            s_buffer = null;
        }
    }
}
#endif
