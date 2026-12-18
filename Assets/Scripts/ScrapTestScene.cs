using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public sealed class ScrapTestScene : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    private readonly List<GameObject> displays = new List<GameObject>();
    private readonly List<Collider> buttons = new List<Collider>();
    private readonly float[] stationX = { 0f, 8f, 24f, 44f, 100f, 220f };
    private FallingScrapSpawner generator;
    private Material metal;
    private Material ground;
    private Material buttonMaterial;
    private Camera view;
    private int focusedStation = -1;

    private void Start()
    {
        if (player == null)
            throw new InvalidOperationException("Scrap Test requires its scene player.");
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            throw new InvalidOperationException("Scrap Test requires the URP Lit shader.");
        metal = new Material(shader) { name = "Test scrap metal", enableInstancing = true };
        metal.SetColor("_BaseColor", new Color(0.35f, 0.41f, 0.45f));
        metal.SetFloat("_Metallic", 0.65f);
        metal.SetFloat("_Smoothness", 0.35f);
        ground = new Material(shader) { name = "Test ground" };
        ground.SetColor("_BaseColor", new Color(0.19f, 0.23f, 0.26f));
        buttonMaterial = new Material(shader) { name = "Regenerate button" };
        buttonMaterial.SetColor("_BaseColor", new Color(0.1f, 0.8f, 0.55f));
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.65f, 0.7f, 0.8f);
        RenderSettings.fog = false;
        GameObject sun = new GameObject("Test sunlight", typeof(Light));
        sun.transform.SetParent(transform, false);
        sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        Light light = sun.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 2f;
        light.shadows = LightShadows.Soft;
        Box("Walkable test ground", transform, new Vector3(120f, -1f, 40f),
            new Vector3(360f, 2f, 180f), ground);
        generator = gameObject.AddComponent<FallingScrapSpawner>();
        generator.enabled = false;
        view = player.GetComponentInChildren<Camera>();
        view.farClipPlane = 600f;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(0.3f, 0.4f, 0.52f);
        foreach (FallingScrap.ScrapSize size in Enum.GetValues(typeof(FallingScrap.ScrapSize)))
        {
            int index = displays.Count;
            displays.Add(null);
            GameObject button = Box(size + " regenerate button", transform,
                new Vector3(stationX[index], 1.1f, 0f), new Vector3(1.2f, 0.5f, 0.3f), buttonMaterial);
            buttons.Add(button.GetComponent<Collider>());
            GameObject label = new GameObject(size + " label", typeof(TextMesh));
            label.transform.SetParent(transform, false);
            label.transform.position = new Vector3(stationX[index], 2.2f, -0.2f);
            TextMesh text = label.GetComponent<TextMesh>();
            text.text = size + "\n[E] Regenerate";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.characterSize = 0.07f;
            Regenerate(index);
        }
    }

    public void Regenerate(int index)
    {
        if (index < 0 || index >= displays.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (displays[index] != null)
        {
            // Return to the safe aisle before replacing geometry the player may be standing on.
            Rigidbody body = player.GetComponent<Rigidbody>();
            body.position = new Vector3(stationX[index], 1.5f, -3f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            displays[index].SetActive(false);
            Destroy(displays[index]);
        }
        GameObject display = new GameObject((FallingScrap.ScrapSize)index + " station");
        display.transform.SetParent(transform, false);
        displays[index] = display;
        FallingScrap scrap = generator.CreateDisplayPiece((FallingScrap.ScrapSize)index, Vector3.zero, metal);
        scrap.transform.SetParent(display.transform, true);
        Vector3 dimensions = scrap.transform.localScale;
        scrap.transform.position += new Vector3(stationX[index], 0f, 8f + dimensions.z * 0.5f);
        scrap.enabled = false;
        if (index >= (int)FallingScrap.ScrapSize.ShipAssembly)
            OpenEntrance(scrap, display.transform, index == (int)FallingScrap.ScrapSize.ShipWreck ? 24f : 12f);
    }

    private void OpenEntrance(FallingScrap scrap, Transform display, float roomSize)
    {
        Vector3 frontCell = Vector3.one * float.PositiveInfinity;
        foreach (BoxCollider cell in scrap.GetComponents<BoxCollider>())
        {
            if (cell.size.y >= 1f || cell.center.y >= 0f) continue;
            if (cell.center.z < frontCell.z ||
                (cell.center.z == frontCell.z && cell.center.x < frontCell.x))
                frontCell = cell.center;
        }
        if (float.IsPositiveInfinity(frontCell.x))
            throw new InvalidOperationException("The display assembly has no ground-floor room.");
        float x = scrap.transform.TransformPoint(frontCell).x;
        const float floor = 1.08f;
        float bevel = roomSize * 0.25f;
        Bounds entrance = new Bounds(new Vector3(x, floor + 1.7f, 8f + bevel * 0.5f),
            new Vector3(3f, 3.2f, bevel + 2.2f));
        Physics.SyncTransforms();
        foreach (Collider part in scrap.transform.Find("Ship assembly").GetComponentsInChildren<Collider>())
        {
            Bounds bounds = part.bounds;
            if (!entrance.Intersects(bounds) || bounds.max.y <= floor + 0.01f) continue;
            part.gameObject.SetActive(false);
        }
        float run = bevel + 6f;
        float angle = Mathf.Atan2(floor, run) * Mathf.Rad2Deg;
        GameObject ramp = Box("Walk-in access ramp", display, new Vector3(x, floor * 0.5f - 0.1f, 4f + run * 0.5f),
            new Vector3(3f, 0.2f, Mathf.Sqrt(run * run + floor * floor)), metal);
        ramp.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
    }

    private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.position = position;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        return box;
    }

    private void Update()
    {
        if (view == null) return;
        focusedStation = -1;
        if (Physics.Raycast(view.transform.position, view.transform.forward, out RaycastHit hit, 4f,
            ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore))
            focusedStation = buttons.IndexOf(hit.collider);
        bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        if (focusedStation >= 0 && pressed) Regenerate(focusedStation);
        if (player.transform.position.y < -10f)
        {
            Rigidbody body = player.GetComponent<Rigidbody>();
            body.position = new Vector3(0f, 1.5f, -6f);
            body.linearVelocity = Vector3.zero;
        }
    }

    private void OnGUI()
    {
        GUI.Label(new Rect(16f, 16f, 800f, 30f),
            "SCRAP TEST  |  Normal movement controls  |  Look at a green button and press E or click to regenerate.");
        GUI.Label(new Rect(Screen.width * 0.5f - 5f, Screen.height * 0.5f - 10f, 20f, 20f), "+");
        if (focusedStation >= 0)
            GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.5f + 25f, 300f, 30f),
                "[E / Click] Regenerate " + (FallingScrap.ScrapSize)focusedStation);
    }

    private void OnDestroy()
    {
        if (metal != null) Destroy(metal);
        if (ground != null) Destroy(ground);
        if (buttonMaterial != null) Destroy(buttonMaterial);
    }
}
