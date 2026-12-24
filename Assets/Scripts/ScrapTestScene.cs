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
    [SerializeField] private bool generateDamagedAssemblies;
    [SerializeField, Range(0.01f, 0.5f)] private float damageFraction = 0.2f;
    private Material smoke;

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
        Shader particles = Resources.Load<Shader>("ScrapParticles");
        if (particles == null || !particles.isSupported)
            throw new InvalidOperationException("Scrap Test requires the scrap particle shader.");
        smoke = new Material(particles);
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
            if (index >= (int)FallingScrap.ScrapSize.ShipAssembly) text.text += "\n[R] Damage";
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
        {
            CreateEntranceAccessRamp(scrap, display.transform);
            if (generateDamagedAssemblies) DamageAssembly(index);
        }
    }

    public void DamageAssembly(int index)
    {
        if (index < (int)FallingScrap.ScrapSize.ShipAssembly || index >= displays.Count)
            throw new ArgumentOutOfRangeException(nameof(index), "Select an assembly or wreck station.");
        FallingScrap scrap = displays[index].GetComponentInChildren<FallingScrap>();
        scrap.InitializeDamageEffects(smoke, 1f);
        scrap.ApplyInitialDamage(damageFraction);
    }

    private void CreateEntranceAccessRamp(FallingScrap scrap, Transform display)
    {
        Transform entrance = null;
        foreach (Transform threshold in scrap.transform.Find("Ship assembly/Entrances"))
        {
            if (scrap.transform.InverseTransformPoint(threshold.position).y >= 0f ||
                Vector3.Dot(threshold.forward, scrap.transform.forward) < 0.9f) continue;
            if (entrance == null || threshold.position.z < entrance.position.z) entrance = threshold;
        }
        if (entrance == null)
            throw new InvalidOperationException("The display assembly has no ground-floor front entrance.");
        Renderer[] parts = entrance.GetComponentsInChildren<Renderer>();
        Bounds bounds = parts[0].bounds;
        foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
        const float start = 4f;
        const float thickness = 0.2f;
        float floor = bounds.max.y;
        float run = bounds.min.z - start;
        float angle = Mathf.Atan2(floor, run) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(-angle, 0f, 0f);
        GameObject ramp = Box("Walk-in access ramp", display,
            new Vector3(entrance.position.x, floor * 0.5f, start + run * 0.5f) -
                rotation * Vector3.up * (thickness * 0.5f),
            new Vector3(3f, thickness, Mathf.Sqrt(run * run + floor * floor)), metal);
        ramp.transform.rotation = rotation;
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
        if (view == null || Time.timeScale <= 0f) return;
        focusedStation = -1;
        if (Physics.Raycast(view.transform.position, view.transform.forward, out RaycastHit hit, 4f,
            ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore))
            focusedStation = buttons.IndexOf(hit.collider);
        bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        if (focusedStation >= 0 && pressed) Regenerate(focusedStation);
        if (focusedStation >= (int)FallingScrap.ScrapSize.ShipAssembly &&
            Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            DamageAssembly(focusedStation);
        if (player.transform.position.y < -10f)
        {
            Rigidbody body = player.GetComponent<Rigidbody>();
            body.position = new Vector3(0f, 1.5f, -6f);
            body.linearVelocity = Vector3.zero;
        }
    }

    private void OnGUI()
    {
        if (Time.timeScale <= 0f) return;
        GUI.Label(new Rect(16f, 16f, 800f, 30f),
            "SCRAP TEST  |  Normal movement controls  |  Look at a green button and press E or click to regenerate.");
        GUI.Label(new Rect(Screen.width * 0.5f - 5f, Screen.height * 0.5f - 10f, 20f, 20f), "+");
        generateDamagedAssemblies = GUI.Toggle(new Rect(16f, Screen.height - 45f, 380f, 30f),
            generateDamagedAssemblies, "Generate damaged assemblies / wrecks");
        if (focusedStation >= 0)
            GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.5f + 25f, 300f, 30f),
                "[E / Click] Regenerate " + (FallingScrap.ScrapSize)focusedStation +
                (focusedStation >= (int)FallingScrap.ScrapSize.ShipAssembly ? "  [R] Damage" : ""));
    }

    private void OnDestroy()
    {
        if (metal != null) Destroy(metal);
        if (ground != null) Destroy(ground);
        if (buttonMaterial != null) Destroy(buttonMaterial);
        if (smoke != null) Destroy(smoke);
    }
}
