using UnityEngine;
using UnityEngine.EventSystems;

public class TitleBackgroundDrag : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private TitleAsteroidField asteroidField;
    private Material backgroundMaterial;
    private Material[] buttonMaterials;
    private RectTransform backgroundRect;
    private int pointerId = int.MinValue;
    private int asteroidIndex = -1;
    private bool draggingPlanet;
    private bool dragging;
    private Vector2 pointerStart;
    private Vector2 objectStart;
    private Vector2 lastDragPosition;
    private float planetSpin;
    private float eastCloudSpin;
    private float westCloudSpin;
    private float cloudSeparation;

    private void Update()
    {
        if (backgroundMaterial == null)
            return;

        cloudSeparation = Mathf.MoveTowards(cloudSeparation, draggingPlanet ? 1f : 0f, Time.deltaTime * 2f);
        backgroundMaterial.SetFloat("_PlanetSpin", planetSpin);
        asteroidField.PlanetSpin = planetSpin;
        backgroundMaterial.SetFloat("_EastCloudSpin", eastCloudSpin);
        backgroundMaterial.SetFloat("_WestCloudSpin", westCloudSpin);
        backgroundMaterial.SetFloat("_CloudSeparation", cloudSeparation);
    }

    public void Configure(TitleAsteroidField field, Material background, Material[] buttons)
    {
        asteroidField = field;
        backgroundMaterial = background;
        buttonMaterials = buttons;
        backgroundRect = (RectTransform)transform;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pointerId != int.MinValue || eventData.button != PointerEventData.InputButton.Left)
            return;

        Vector2 viewport;
        if (!TryGetViewport(eventData, out viewport))
            return;

        int picked = asteroidField.PickAsteroid(viewport);
        if (picked >= 0)
        {
            asteroidIndex = picked;
            objectStart = asteroidField.BeginAsteroidDrag(picked);
        }
        else
        {
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            Vector2 delta = viewport - asteroidField.PlanetCenter;
            delta.x *= aspect;
            if (backgroundMaterial == null || delta.magnitude > 0.21f * Mathf.Min(1f, aspect))
                return;
            draggingPlanet = true;
            objectStart = asteroidField.PlanetCenter;
        }

        pointerId = eventData.pointerId;
        pointerStart = viewport;
        lastDragPosition = objectStart;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.pointerId == pointerId)
            dragging = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != pointerId)
            return;
        Vector2 viewport;
        if (!TryGetViewport(eventData, out viewport))
            return;
        Vector2 target = objectStart + viewport - pointerStart;
        target = new Vector2(Mathf.Clamp01(target.x), Mathf.Clamp01(target.y));
        float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
        if (draggingPlanet)
        {
            float margin = 0.27f * Mathf.Min(1f, aspect);
            target.x = Mathf.Clamp(target.x, margin / aspect, 1f - margin / aspect);
            target.y = Mathf.Clamp(target.y, margin, 1f - margin);
        }
        Vector2 motion = target - lastDragPosition;
        motion.x *= aspect;
        float distance = motion.magnitude;
        lastDragPosition = target;
        if (draggingPlanet)
        {
            planetSpin = Mathf.Repeat(planetSpin + distance * 5f, Mathf.PI * 2f);
            eastCloudSpin = Mathf.Repeat(eastCloudSpin + distance * 8f, Mathf.PI * 2f);
            westCloudSpin = Mathf.Repeat(westCloudSpin - distance * 7f, Mathf.PI * 2f);
            asteroidField.PlanetOffset += target - asteroidField.PlanetCenter;
            Vector2 offset = asteroidField.PlanetOffset;
            Vector4 shaderOffset = new Vector4(offset.x, offset.y, 0f, 0f);
            backgroundMaterial.SetVector("_PlanetOffset", shaderOffset);
            foreach (Material material in buttonMaterials)
                if (material != null)
                    material.SetVector("_PlanetOffset", shaderOffset);
        }
        else if (asteroidIndex >= 0)
        {
            asteroidField.MoveAsteroid(target);
            asteroidField.AddDragSpin(distance * 1200f);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == pointerId && !dragging)
            Release();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (eventData.pointerId == pointerId)
            Release();
    }

    private bool TryGetViewport(PointerEventData eventData, out Vector2 viewport)
    {
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(backgroundRect, eventData.position,
                eventData.pressEventCamera, out local))
        {
            viewport = Vector2.zero;
            return false;
        }
        Rect rect = backgroundRect.rect;
        viewport = new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height);
        return true;
    }

    private void Release()
    {
        if (asteroidIndex >= 0 && asteroidField != null)
            asteroidField.EndAsteroidDrag();
        asteroidIndex = -1;
        draggingPlanet = false;
        dragging = false;
        pointerId = int.MinValue;
    }

    private void OnDisable()
    {
        Release();
    }
}
