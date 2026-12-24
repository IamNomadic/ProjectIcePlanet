using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways, RequireComponent(typeof(Text))]
public class UIFontBinding : MonoBehaviour
{
    [SerializeField] private UIFontRole role;
    private Text label;
    private string previousText;
    private bool configured;
    public UIFontRole Role => role;

    public void Configure(UIFontRole value)
    {
        role = value;
        configured = true;
        label = GetComponent<Text>();
        UIFontSettings.Changed -= Refresh;
        if (isActiveAndEnabled) UIFontSettings.Changed += Refresh;
        Refresh();
    }

    private void OnEnable()
    {
        if (!configured) return;
        UIFontSettings.Changed += Refresh;
        Refresh();
    }

    private void OnDisable() => UIFontSettings.Changed -= Refresh;
    private void OnDestroy() => UIFontSettings.Changed -= Refresh;

    private void LateUpdate()
    {
        if (configured && label != null && label.text != previousText) Refresh();
    }

    public void Refresh()
    {
        if (label == null) label = GetComponent<Text>();
        if (label == null) return;
        previousText = label.text;
        Font font = UIFontSettings.Resolve(role, previousText);
        if (label.font != font) label.font = font;
    }
}
