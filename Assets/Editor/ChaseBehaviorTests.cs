using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class ChaseBehaviorTests
{
    private GameObject player;
    private GameObject wallObject;
    private GameObject terrainObject;
    private float previousTimeScale;
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return new EnterPlayMode();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 1f;
        player = new GameObject("Chase test player");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = previousTimeScale;
        if (wallObject != null) Object.Destroy(wallObject);
        if (terrainObject != null) Object.Destroy(terrainObject);
        if (player != null) Object.Destroy(player);
        yield return null;
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator PauseExitConfirmationCanBeCancelledAndReopened()
    {
        GameObject controller = new GameObject("Pause controller");
        controller.SetActive(false);
        controller.transform.SetParent(player.transform);
        RebindMenuUI pause = controller.AddComponent<RebindMenuUI>();
        GameObject panel = new GameObject("Pause panel", typeof(RectTransform), typeof(GridLayoutGroup));
        panel.transform.SetParent(controller.transform, false);
        var serialized = new SerializedObject(pause);
        serialized.FindProperty("menuPanel").objectReferenceValue = panel;
        serialized.FindProperty("allowExitToMenu").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        controller.SetActive(true);
        yield return null;

        Assert.That(panel.activeSelf, Is.False, "The serialized legacy scene menu must stay disabled.");
        panel = pause.MenuPanel;
        pause.OpenMenu();
        Assert.That(Time.timeScale, Is.Zero);
        Button exit = panel.transform.Find("Exit to Menu").GetComponent<Button>();
        GameObject confirmation = panel.transform.Find("Exit Confirmation").gameObject;
        Assert.That(panel.GetComponent<GridLayoutGroup>(), Is.Null, "Runtime pause must not inherit the legacy grid.");
        Assert.That(confirmation.activeSelf, Is.False);
        exit.onClick.Invoke();
        Assert.That(confirmation.activeSelf, Is.True);
        Button confirm = confirmation.transform.Find("Yes, exit").GetComponent<Button>();
        Button cancel = confirmation.transform.Find("Cancel").GetComponent<Button>();
        Assert.That(confirm.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
        Assert.That(confirm.navigation.selectOnRight, Is.EqualTo(cancel));
        Assert.That(cancel.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
        Assert.That(cancel.navigation.selectOnLeft, Is.EqualTo(confirm));
        confirmation.transform.Find("Cancel").GetComponent<Button>().onClick.Invoke();
        Assert.That(confirmation.activeSelf, Is.False);
        Assert.That(panel.activeSelf, Is.True);
        Assert.That(Time.timeScale, Is.Zero);
        exit.onClick.Invoke();
        pause.ToggleMenu();
        Assert.That(confirmation.activeSelf, Is.False);
        Assert.That(panel.activeSelf, Is.True);
        pause.CloseMenu();
        Assert.That(Time.timeScale, Is.EqualTo(1f));
        pause.OpenMenu();
        Assert.That(confirmation.activeSelf, Is.False);
    }

    [UnityTest]
    public IEnumerator ConfirmingPauseExitLoadsTitleAndResetsPause()
    {
        GameObject controller = new GameObject("Pause controller");
        controller.SetActive(false);
        controller.transform.SetParent(player.transform);
        RebindMenuUI pause = controller.AddComponent<RebindMenuUI>();
        GameObject panel = new GameObject("Pause panel", typeof(RectTransform));
        panel.transform.SetParent(controller.transform, false);
        var serialized = new SerializedObject(pause);
        serialized.FindProperty("menuPanel").objectReferenceValue = panel;
        serialized.FindProperty("allowExitToMenu").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        controller.SetActive(true);
        yield return null;

        Assert.That(panel.activeSelf, Is.False);
        panel = pause.MenuPanel;
        pause.OpenMenu();
        PauseMenu.GameIsPaused = true;
        panel.transform.Find("Exit to Menu").GetComponent<Button>().onClick.Invoke();
        panel.transform.Find("Exit Confirmation").Find("Yes, exit").GetComponent<Button>().onClick.Invoke();
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Title"));
        Assert.That(Time.timeScale, Is.EqualTo(1f));
        Assert.That(PauseMenu.GameIsPaused, Is.False);
        Assert.That(Cursor.visible, Is.True);
    }

    [UnityTest]
    public IEnumerator RuntimePauseReplacesLegacyControlsAndRestoresOwnedCursorAndSlowMotion()
    {
        GameObject controller = new GameObject("Runtime pause replacement test");
        controller.transform.SetParent(player.transform);
        controller.SetActive(false);
        RebindMenuUI menu = controller.AddComponent<RebindMenuUI>();
        GameObject legacy = new GameObject("Legacy scene pause", typeof(RectTransform), typeof(PauseMenu));
        legacy.transform.SetParent(controller.transform, false);
        PauseMenu adapter = legacy.GetComponent<PauseMenu>();
        adapter.pause = new GameObject("Old pause control", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
        adapter.pause.transform.SetParent(legacy.transform, false);
        adapter.unpause = new GameObject("Old resume control", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
        adapter.unpause.transform.SetParent(legacy.transform, false);
        adapter.pauseMenu = legacy;
        var serialized = new SerializedObject(menu);
        serialized.FindProperty("menuPanel").objectReferenceValue = legacy;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        controller.SetActive(true);
        yield return null;
        Assert.That(legacy.activeSelf, Is.False);
        Assert.That(adapter.enabled, Is.False);
        Assert.That(adapter.pause.gameObject.activeSelf, Is.False);
        Assert.That(adapter.unpause.gameObject.activeSelf, Is.False);
        Time.timeScale = 0.5f;
        PauseMenu.GameIsPaused = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        CursorLockMode priorLock = Cursor.lockState;
        bool priorVisible = Cursor.visible;
        menu.OpenMenu();
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(PauseMenu.GameIsPaused, Is.True);
        Assert.That(Cursor.visible, Is.True);
        Assert.That(menu.MenuPanel.GetComponent<Image>().material, Is.SameAs(Resources.Load<Material>("SettingsSteel")));
        Assert.That(menu.MenuPanel.GetComponent<RectTransform>().rect.size, Is.EqualTo(new Vector2(720, 580)));
        menu.MenuPanel.transform.Find("Options & Keybindings").GetComponent<Button>().onClick.Invoke();
        Assert.That(menu.OptionsPanel.activeSelf, Is.True);
        menu.ToggleMenu();
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(menu.MenuPanel.activeSelf, Is.True);
        adapter.ResumeGame();
        Assert.That(menu.IsMenuOpen, Is.False);
        Assert.That(menu.MenuPanel.activeInHierarchy, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(0.5f));
        Assert.That(PauseMenu.GameIsPaused, Is.False);
        Assert.That(Cursor.lockState, Is.EqualTo(priorLock));
        Assert.That(Cursor.visible, Is.EqualTo(priorVisible));
        Assert.That(legacy.activeSelf, Is.False, "The legacy adapter must not revive old UI.");
        menu.OpenMenu();
        controller.SetActive(false);
        Assert.That(Time.timeScale, Is.EqualTo(0.5f), "Disabling the owner releases only its own pause.");
        Assert.That(menu.MenuPanel.activeInHierarchy, Is.False);
    }

    [UnityTest]
    public IEnumerator WallStartsAtConfiguredDistanceWithoutImmediateCatchUp()
    {
        player.AddComponent<PlayerStats>();
        player.transform.position = new Vector3(12f, 4f, 50f);
        wallObject = new GameObject("Chase test wall");
        DeathWall wall = wallObject.AddComponent<DeathWall>();
        wall.player = player.transform;
        wall.startDistanceBehind = 300f;
        wall.maxDistanceBehind = 500f;
        wall.initialSpeed = 0f;
        wall.speedAcceleration = 0f;
        yield return null;
        yield return null;

        Assert.That(wall.transform.position.z, Is.EqualTo(player.transform.position.z - 300f).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator WallDamagesAtIntervalsUntilPlayerEscapes()
    {
        PlayerStats stats = player.AddComponent<PlayerStats>();
        stats.MaxHealth = stats.CurrentHealth = 10;
        wallObject = new GameObject("Chase test wall");
        DeathWall wall = wallObject.AddComponent<DeathWall>();
        wall.player = player.transform;
        wall.initialSpeed = 0f;
        wall.speedAcceleration = 0f;
        wall.damageInterval = 0.3f;
        yield return null;

        player.transform.position = wall.transform.position;
        yield return null;
        Assert.That(stats.CurrentHealth, Is.EqualTo(9));
        yield return new WaitForSeconds(0.15f);
        Assert.That(stats.CurrentHealth, Is.EqualTo(9));
        yield return new WaitForSeconds(0.2f);
        Assert.That(stats.CurrentHealth, Is.EqualTo(8));

        player.transform.position = wall.transform.position + Vector3.forward * 20f;
        yield return new WaitForSeconds(0.4f);
        Assert.That(stats.CurrentHealth, Is.EqualTo(8));

        player.transform.position = wall.transform.position - Vector3.forward * 20f;
        yield return null;
        Assert.That(stats.CurrentHealth, Is.EqualTo(7));
    }

    [UnityTest]
    public IEnumerator ChunksFollowPlayerBackwardsAndForwardsWithoutGaps()
    {
        terrainObject = new GameObject("Chase test terrain");
        ProceduralTerrainManager terrain = terrainObject.AddComponent<ProceduralTerrainManager>();
        terrain.playerTransform = player.transform;
        terrain.chunksBehindPlayer = 2;
        terrain.chunksAheadOfPlayer = 2;
        terrain.generateRamps = terrain.generatePillars = terrain.generateWalls = false;
        terrain.generateFloors = terrain.generateLedges = false;
        yield return null;

        AssertChunks(terrain, -2, 2);
        player.transform.position = Vector3.back * 175f;
        yield return null;
        AssertChunks(terrain, -6, -2);
        player.transform.position = Vector3.forward * 175f;
        yield return null;
        AssertChunks(terrain, 1, 5);
        player.transform.position = Vector3.zero;
        yield return null;
        AssertChunks(terrain, -2, 2);
    }

    [UnityTest]
    public IEnumerator BackwardGenerationPreservesForwardObstacleSchedule()
    {
        terrainObject = new GameObject("Chase test terrain");
        ProceduralTerrainManager terrain = terrainObject.AddComponent<ProceduralTerrainManager>();
        terrain.playerTransform = player.transform;
        terrain.chunksBehindPlayer = 1;
        terrain.chunksAheadOfPlayer = 2;
        terrain.generateRamps = terrain.generatePillars = terrain.generateWalls = false;
        terrain.generateFloors = false;
        terrain.generateLedges = true;
        terrain.ledgeSpawnChance = 1f;
        yield return null;

        float left = terrain.nextLeftLedgeZ;
        float right = terrain.nextRightLedgeZ;
        player.transform.position = Vector3.back * 51f;
        yield return null;
        AssertChunks(terrain, -3, 0);
        Assert.That(terrain.nextLeftLedgeZ, Is.EqualTo(left));
        Assert.That(terrain.nextRightLedgeZ, Is.EqualTo(right));

        var chunks = (Dictionary<int, ProceduralRavineChunk>)typeof(ProceduralTerrainManager)
            .GetField("activeChunks", PrivateInstance).GetValue(terrain);
        Assert.That(chunks[-3].transform.childCount, Is.GreaterThan(0));
    }

    private static void AssertChunks(ProceduralTerrainManager terrain, int first, int last)
    {
        var chunks = (Dictionary<int, ProceduralRavineChunk>)typeof(ProceduralTerrainManager)
            .GetField("activeChunks", PrivateInstance).GetValue(terrain);
        Assert.That(chunks.Count, Is.EqualTo(last - first + 1));
        for (int i = first; i <= last; i++)
        {
            Assert.That(chunks.ContainsKey(i), Is.True, "Missing chunk " + i);
            Assert.That(chunks[i].transform.position.z, Is.EqualTo(i * terrain.chunkLength));
            if (i == last) continue;

            Vector3[] end = chunks[i].GetComponent<MeshFilter>().sharedMesh.vertices;
            Vector3[] start = chunks[i + 1].GetComponent<MeshFilter>().sharedMesh.vertices;
            int row = terrain.zResolution * (terrain.xResolution + 1);
            for (int x = 0; x <= terrain.xResolution; x++)
            {
                Assert.That(end[row + x].x, Is.EqualTo(start[x].x).Within(0.001f));
                Assert.That(end[row + x].y, Is.EqualTo(start[x].y).Within(0.001f));
            }
        }
    }
}
