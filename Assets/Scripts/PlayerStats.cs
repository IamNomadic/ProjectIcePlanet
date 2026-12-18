using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerStats : MonoBehaviour
{
    public int MaxHealth;
    public int CurrentHealth;
    public bool dead;
    public static event Action OnPlayerDamaged;

    [Header("Health Regeneration")]
    [SerializeField, Min(0f)] private float regenerationDelay = 5f;
    [SerializeField, Min(0.1f)] private float regenerationInterval = 1f;

    private float nextRegenerationAt = float.PositiveInfinity;
    private float damageFlash;
    private GameObject vignetteCanvas;
    private RawImage vignette;
    private Texture2D vignetteTexture;
    private PlayerWakeUp wakeUp;

    private void Start()
    {
        wakeUp = GetComponentInChildren<PlayerWakeUp>();
        CreateVignette();
        UpdateVignette();
    }

    private void Update()
    {
        if (!dead && CurrentHealth < MaxHealth && Time.time >= nextRegenerationAt)
        {
            HealDamage(1);
            nextRegenerationAt = Time.time + Mathf.Max(0.1f, regenerationInterval);
        }

        damageFlash = Mathf.MoveTowards(damageFlash, 0f, Time.deltaTime * 2f);
        UpdateVignette();
    }

    private void OnEnable()
    {
        if (vignetteCanvas != null)
            vignetteCanvas.SetActive(true);
    }

    private void OnDisable()
    {
        if (vignetteCanvas != null)
            vignetteCanvas.SetActive(false);
    }

    private void OnDestroy()
    {
        if (vignetteCanvas != null)
            Destroy(vignetteCanvas);
        if (vignetteTexture != null)
            Destroy(vignetteTexture);
    }

    public void RefreshHud()
    {
        OnPlayerDamaged?.Invoke();

    }

    public void TakeDamage(int damage)
    {
        if (wakeUp == null) wakeUp = GetComponentInChildren<PlayerWakeUp>();
        if (dead || damage <= 0 || (wakeUp != null && wakeUp.IsWakingUp)) return;

        CurrentHealth = Mathf.Max(CurrentHealth - damage, 0);
        nextRegenerationAt = Time.time + Mathf.Max(0f, regenerationDelay);
        damageFlash = 1f;
        UpdateVignette();
        if (CurrentHealth <= 0)
        {
            dead = true;
            StopPlayer();
        }

        OnPlayerDamaged?.Invoke();
        if (dead)
            SceneManager.LoadScene("Title");
    }

    private void StopPlayer()
    {
        foreach (ToolManager tools in GetComponentsInChildren<ToolManager>(true))
            tools.enabled = false;

        foreach (GrapplingGun grapple in GetComponentsInChildren<GrapplingGun>(true))
        {
            grapple.Unequip();
            grapple.enabled = false;
        }

        foreach (PlayerController controller in GetComponentsInChildren<PlayerController>(true))
        {
            controller.StopAllCoroutines();
            controller.enabled = false;
        }

        foreach (PlayerInput input in GetComponentsInChildren<PlayerInput>(true))
            input.DeactivateInput();

        foreach (CrosshairSystem crosshair in GetComponentsInChildren<CrosshairSystem>(true))
            crosshair.enabled = false;

        foreach (ResetOnFall reset in GetComponentsInChildren<ResetOnFall>(true))
            reset.enabled = false;

        foreach (Rigidbody body in GetComponentsInChildren<Rigidbody>(true))
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.constraints = RigidbodyConstraints.FreezeAll;
        }
    }

    public void HealDamage(int Health)
    {
        if (dead) return;

        CurrentHealth = Mathf.Min(CurrentHealth + Health, MaxHealth);
        UpdateVignette();
        OnPlayerDamaged?.Invoke();
    }

    private void CreateVignette()
    {
        const int resolution = 256;
        vignetteTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        vignetteTexture.name = "Blood vignette";
        vignetteTexture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            float nx = (x + 0.5f) / resolution * 2f - 1f;
            float ny = (y + 0.5f) / resolution * 2f - 1f;
            float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
            float noise = Mathf.PerlinNoise(x * 0.045f, y * 0.045f);
            float blood = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.98f, edge + (noise - 0.5f) * 0.2f));
            pixels[y * resolution + x] = new Color32(130, 0, 0, (byte)(blood * 220f));
        }
        vignetteTexture.SetPixels32(pixels);
        vignetteTexture.Apply(false, true);

        vignetteCanvas = new GameObject("Player health vignette", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = vignetteCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        GameObject imageObject = new GameObject("Blood", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        imageObject.transform.SetParent(vignetteCanvas.transform, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        vignette = imageObject.GetComponent<RawImage>();
        vignette.texture = vignetteTexture;
        vignette.raycastTarget = false;
    }

    private void UpdateVignette()
    {
        if (vignette == null)
            return;

        float missingHealth = MaxHealth > 0 ? 1f - Mathf.Clamp01((float)CurrentHealth / MaxHealth) : 0f;
        vignette.color = new Color(1f, 1f, 1f, Mathf.Clamp01(missingHealth * 0.85f + damageFlash * 0.35f));
    }
}