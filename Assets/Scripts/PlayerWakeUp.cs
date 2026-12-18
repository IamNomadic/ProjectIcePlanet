using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PlayerWakeUp : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float duration = 3.5f;

    public bool IsWakingUp { get; private set; }

    private readonly List<Behaviour> suspended = new List<Behaviour>();
    private PlayerInput input;
    private bool inputWasActive;
    private Rigidbody body;
    private RigidbodyConstraints constraints;
    private Transform view;
    private Vector3 viewPosition;
    private Quaternion viewRotation;
    private GameObject overlay;
    private Material eyelids;
    private Volume blur;
    private VolumeProfile blurProfile;
    private UniversalAdditionalCameraData cameraData;
    private bool postProcessingWasEnabled;
    private LayerMask volumeMask;

    private void Awake()
    {
        Camera camera = GetComponentInChildren<Camera>();
        Shader shader = Resources.Load<Shader>("WakeEyes");
        if (camera == null || shader == null || !shader.isSupported)
        {
            Debug.LogError("Player wake-up requires a camera and the WakeEyes shader.", this);
            enabled = false;
            return;
        }

        view = camera.transform;
        viewPosition = view.localPosition;
        viewRotation = view.localRotation;
        input = GetComponent<PlayerInput>();
        inputWasActive = input != null && input.inputIsActive;
        if (inputWasActive) input.DeactivateInput();
        Suspend(GetComponent<PlayerController>());
        foreach (ToolManager tools in GetComponentsInChildren<ToolManager>(true)) Suspend(tools);
        foreach (GrapplingGun grapple in GetComponentsInChildren<GrapplingGun>(true)) Suspend(grapple);
        body = GetComponent<Rigidbody>();
        if (body != null)
        {
            PlaceOnGround();
            constraints = body.constraints;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.constraints = RigidbodyConstraints.FreezeAll;
        }
        IsWakingUp = true;

        overlay = new GameObject("Waking eyes", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        GameObject imageObject = new GameObject("Eyelids", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        imageObject.transform.SetParent(overlay.transform, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        eyelids = new Material(shader);
        RawImage image = imageObject.GetComponent<RawImage>();
        image.material = eyelids;
        image.raycastTarget = false;

        cameraData = camera.GetUniversalAdditionalCameraData();
        postProcessingWasEnabled = cameraData.renderPostProcessing;
        volumeMask = cameraData.volumeLayerMask;
        cameraData.renderPostProcessing = true;
        cameraData.volumeLayerMask |= 1 << camera.gameObject.layer;
        GameObject blurObject = new GameObject("Wake-up blur");
        blurObject.transform.SetParent(transform, false);
        blurObject.layer = camera.gameObject.layer;
        blur = blurObject.AddComponent<Volume>();
        blur.isGlobal = true;
        blur.priority = 1000f;
        blurProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        blur.sharedProfile = blurProfile;
        DepthOfField focus = blurProfile.Add<DepthOfField>(true);
        focus.mode.Override(DepthOfFieldMode.Gaussian);
        focus.gaussianStart.Override(0f);
        focus.gaussianEnd.Override(1f);
        focus.gaussianMaxRadius.Override(1.5f);
        focus.highQualitySampling.Override(true);
        SetProgress(0f);
    }

    private void Suspend(Behaviour behaviour)
    {
        if (behaviour == null || !behaviour.enabled) return;
        suspended.Add(behaviour);
        behaviour.enabled = false;
    }

    private IEnumerator Start()
    {
        yield return null;
        if (!PlaceOnGround())
            Debug.LogWarning("Player wake-up could not find ground beneath the player.", this);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.deltaTime;
            SetProgress(Mathf.Clamp01(elapsed / Mathf.Max(0.5f, duration)));
        }
        enabled = false;
    }

    private bool PlaceOnGround()
    {
        Collider playerCollider = GetComponentInChildren<Collider>();
        if (body == null || playerCollider == null) return false;
        Physics.SyncTransforms();
        Bounds bounds = playerCollider.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f;
        if (radius <= 0f) return false;
        RaycastHit[] hits = Physics.SphereCastAll(bounds.center, radius, Vector3.down, Mathf.Infinity,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.attachedRigidbody == body || hit.transform.IsChildOf(transform) || hit.normal.y <= 0.4f)
                continue;
            nearest = Mathf.Min(nearest, hit.distance);
        }
        if (float.IsPositiveInfinity(nearest)) return false;
        Vector3 position = body.position + Vector3.down * (nearest - (bounds.extents.y - radius));
        transform.position = position;
        body.position = position;
        Physics.SyncTransforms();
        return true;
    }

    private void SetProgress(float progress)
    {
        // A brief first opening and blink precede the final, slower opening.
        float opening = progress < 0.42f
            ? Mathf.Sin(Mathf.InverseLerp(0.12f, 0.42f, progress) * Mathf.PI) * 0.25f
            : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 1f, progress));
        eyelids.SetFloat("_Opening", opening);
        blur.weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, progress));
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, progress));
        view.localPosition = viewPosition + Vector3.down * (0.65f * (1f - rise));
        view.localRotation = viewRotation * Quaternion.Euler(18f * (1f - rise), 0f, -12f * (1f - rise));
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (IsWakingUp)
        {
            IsWakingUp = false;
            if (view != null) view.SetLocalPositionAndRotation(viewPosition, viewRotation);
            if (body != null) body.constraints = constraints;
            foreach (Behaviour behaviour in suspended)
                if (behaviour != null) behaviour.enabled = true;
            suspended.Clear();
            if (inputWasActive && input != null) input.ActivateInput();
            if (cameraData != null)
            {
                cameraData.renderPostProcessing = postProcessingWasEnabled;
                cameraData.volumeLayerMask = volumeMask;
            }
        }
        if (overlay != null)
        {
            overlay.SetActive(false);
            Destroy(overlay);
        }
        if (blur != null)
        {
            blur.enabled = false;
            Destroy(blur.gameObject);
        }
        if (blurProfile != null)
        {
            foreach (VolumeComponent component in blurProfile.components) Destroy(component);
            Destroy(blurProfile);
        }
        if (eyelids != null) Destroy(eyelids);
    }
}
