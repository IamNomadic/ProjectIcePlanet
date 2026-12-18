using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerPrefabTests
{
    [TestCase("Assets/Scenes/Chase.unity")]
    [TestCase("Assets/Scenes/IceField.unity")]
    [TestCase("Assets/Scenes/FunkasMovment.unity")]
    public void GameplaySceneUsesSharedPlayerSettings(string scenePath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        Assert.That(prefab, Is.Not.Null);
        Assert.That(prefab.GetComponents<PlayerStats>().Length, Is.EqualTo(1));
        Assert.That(prefab.GetComponent<PlayerStats>().MaxHealth, Is.EqualTo(3));
        Assert.That(prefab.GetComponent<PlayerStats>().CurrentHealth, Is.EqualTo(3));

        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool opened = !scene.isLoaded;
        if (opened)
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        try
        {
            PlayerController[] players = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerController>(true)).ToArray();
            Assert.That(players.Length, Is.EqualTo(1));
            GameObject player = players[0].gameObject;
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(player), Is.EqualTo(prefab));
            Assert.That(player.GetComponents<PlayerStats>().Length, Is.EqualTo(1));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(player.GetComponent<PlayerStats>()),
                Is.EqualTo(prefab.GetComponent<PlayerStats>()));

            var modifications = PrefabUtility.GetPropertyModifications(player);
            Assert.That(modifications.Where(m =>
                m.target == prefab.GetComponent<PlayerController>() ||
                m.target == prefab.GetComponent<GrapplingGun>() ||
                m.target == prefab.GetComponent<PlayerStats>()), Is.Empty);

            foreach (FallingScrapSpawner spawner in scene.GetRootGameObjects()
                         .SelectMany(root => root.GetComponentsInChildren<FallingScrapSpawner>(true)))
            {
                var serialized = new SerializedObject(spawner);
                Assert.That(serialized.FindProperty("player").objectReferenceValue,
                    Is.EqualTo(player.GetComponent<PlayerStats>()));
            }
        }
        finally
        {
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }
    }
}
