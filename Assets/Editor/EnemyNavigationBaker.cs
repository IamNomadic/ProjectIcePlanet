using System;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EnemyNavigationBaker
{
    // Rebake after changing terrain/colliders or the Humanoid slope, step and clearance settings.
    [MenuItem("Tools/Navigation/Rebuild Main Game Navigation")]
    public static void RebuildMainGame()
    {
        const string scenePath = "Assets/Scenes/FunkasMovment.unity";
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool openedHere = !scene.isLoaded;
        if (!openedHere && scene.isDirty)
            throw new InvalidOperationException("Save the main game scene before rebuilding its navigation.");

        if (openedHere)
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        try
        {
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (NavMeshSurface surface in root.GetComponentsInChildren<NavMeshSurface>(true))
            {
                var existing = surface.navMeshData;
                if (existing == null || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(existing)))
                    throw new InvalidOperationException("The navigation surface needs a saved NavMeshData asset.");

                surface.BuildNavMesh();
                var rebuilt = surface.navMeshData;
                if (rebuilt == null || rebuilt == existing)
                    throw new InvalidOperationException("The navigation bake did not produce new data.");

                surface.RemoveData();
                EditorUtility.CopySerialized(rebuilt, existing);
                surface.navMeshData = existing;
                surface.AddData();
                UnityEngine.Object.DestroyImmediate(rebuilt);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                count++;
            }

            if (count == 0)
                throw new InvalidOperationException("No NavMeshSurface found in the main game scene.");
            Debug.Log($"Rebuilt {count} enemy navigation surface(s) using the saved slope and collider settings.");
        }
        finally
        {
            if (openedHere)
                EditorSceneManager.CloseScene(scene, true);
        }
    }
}