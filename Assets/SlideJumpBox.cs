using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class SlideJumpBox : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerController player;
    [SerializeField] private Image targetGraphic;

    [Header("High-Contrast Colors (No Text)")]
    [Tooltip("Color while sliding or climbing a ledge before/after timing window")]
    [SerializeField] private Color inactiveActionColor = new Color(0.12f, 0.25f, 0.38f, 0.95f); // Solid Deep Slate
    [Tooltip("Color when inside the bonus jump / superglide window")]
    [SerializeField] private Color windowActiveColor = new Color(1f, 0.92f, 0.05f, 1f);        // Electric Gold / Yellow
    [Tooltip("Color when the jump boost is actively primed/charged")]
    [SerializeField] private Color boostChargedColor = new Color(0.1f, 1f, 0.35f, 1f);        // Neon Emerald Green

    [Header("Juice & Effects")]
    [SerializeField] private bool punchOnWindowEntry = true;
    [SerializeField] private float punchScale = 1.3f;
    [SerializeField] private float smoothColorSpeed = 16f;

    private RectTransform rectTransform;
    private bool wasInWindow = false;
    private Vector3 baseScale;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        baseScale = rectTransform.localScale;

        if (targetGraphic == null) 
            targetGraphic = GetComponent<Image>() ?? GetComponentInChildren<Image>();

        if (player == null) 
            player = FindFirstObjectByType<PlayerController>();
    }

    private void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
        }

        if (targetGraphic == null) return;

        bool isSliding = player.IsSliding;
        bool isMantling = player.IsMantling;

        // 1. Box appears when either Sliding OR Mantling
        if (isSliding || isMantling)
        {
            targetGraphic.enabled = true;

            bool insideWindow = false;
            bool isCharged = false;

            if (isMantling)
            {
                // Active window for mantle is the Superglide frame window
                insideWindow = player.CanSuperglide;
            }
            else // Sliding
            {
                float time = player.CurrentSlideTimer;
                Vector2 window = player.SlideJumpWindow;
                insideWindow = time >= window.x && time <= window.y;
                isCharged = player.IsBoostCharged;
            }

            Color targetColor;

            if (isCharged)
            {
                // JUMP IS CHARGED & PRIMED (Emerald Green)
                targetColor = boostChargedColor;
            }
            else if (insideWindow)
            {
                // IN ACTIVE BONUS / SUPERGLIDE WINDOW (Electric Gold)
                targetColor = windowActiveColor;

                // Scale punch on window entry
                if (!wasInWindow && punchOnWindowEntry)
                {
                    rectTransform.localScale = baseScale * punchScale;
                }
            }
            else
            {
                // Actively sliding or mantling, but outside window (Slate Navy)
                targetColor = inactiveActionColor;
            }

            wasInWindow = insideWindow;

            targetGraphic.color = Color.Lerp(targetGraphic.color, targetColor, Time.deltaTime * smoothColorSpeed);
            rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, baseScale, Time.deltaTime * 12f);
        }
        else
        {
            targetGraphic.enabled = false;
            wasInWindow = false;
            rectTransform.localScale = baseScale;
        }
    }
}