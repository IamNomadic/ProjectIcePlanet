using System.Collections.Generic;
using UnityEngine;

public class CrosshairSystem : MonoBehaviour
{
    public enum CrosshairShape { Square, Circle, Triangle, Diamond }

    [System.Serializable]
    public class CrosshairPart
    {
        public string name = "Layer";
        public CrosshairShape shape = CrosshairShape.Square;
        public Vector2 offset = Vector2.zero;
        public float width = 20f, height = 20f, rotation;
        public Color cachedColor = Color.white;
        public float hue, saturation, value = 1f;
        public bool isOutline;
        public float outlineThickness = 2f;
        public bool isVisible = true;
        [System.NonSerialized] public Texture2D runtimeTexture;
        [System.NonSerialized] public bool needsRebuild = true;
        [System.NonSerialized] public bool useSliderX, useSliderY, useSliderW, useSliderH, useSliderR, useSliderThick;
    }

    [System.Serializable]
    public class CrosshairData { public List<CrosshairPart> parts = new List<CrosshairPart>(); }

    public List<CrosshairPart> parts = new List<CrosshairPart>();
    private const int TextureSize = 128;

    private void Awake() => ApplySettings();
    private void OnEnable()
    {
        CrosshairSettings.Changed += ApplySettings;
        ApplySettings();
    }
    private void OnDisable() => CrosshairSettings.Changed -= ApplySettings;
    private void OnDestroy()
    {
        CrosshairSettings.Changed -= ApplySettings;
        ReleaseTextures(parts);
    }

    private void ApplySettings()
    {
        CrosshairData data = CrosshairSettings.Load(parts);
        ReleaseTextures(parts);
        parts = data.parts;
    }

    public void LoadStandardPreset() => CrosshairSettings.Reset();

    private void OnGUI()
    {
        if (Time.timeScale <= 0f) return;
        Vector2 center = new Vector2(Screen.width / 2f, Screen.height / 2f);
        foreach (CrosshairPart part in parts)
        {
            if (!part.isVisible || part.width <= 0 || part.height <= 0) continue;
            if (part.needsRebuild || part.runtimeTexture == null) BuildPartTexture(part);
            GUI.color = part.cachedColor;
            Matrix4x4 backup = GUI.matrix;
            Vector2 position = center + part.offset;
            GUIUtility.RotateAroundPivot(part.rotation, position);
            GUI.DrawTexture(new Rect(position.x - part.width / 2, position.y - part.height / 2,
                part.width, part.height), part.runtimeTexture);
            GUI.matrix = backup;
        }
        GUI.color = Color.white;
    }

    public static Texture2D BuildPartTexture(CrosshairPart part)
    {
        if (part.runtimeTexture == null)
            part.runtimeTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp };
        var colors = new Color[TextureSize * TextureSize];
        float thickness = part.outlineThickness / Mathf.Max(1, Mathf.Min(part.width, part.height)) * TextureSize;
        float center = TextureSize / 2f, radius = center - 1;
        for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                bool on;
                if (part.shape == CrosshairShape.Square)
                {
                    float tx = part.outlineThickness / Mathf.Max(1, part.width) * TextureSize;
                    float ty = part.outlineThickness / Mathf.Max(1, part.height) * TextureSize;
                    on = !part.isOutline || x < tx || x >= TextureSize - tx || y < ty || y >= TextureSize - ty;
                }
                else if (part.shape == CrosshairShape.Circle)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    on = distance <= radius && (!part.isOutline || distance > radius - thickness);
                }
                else if (part.shape == CrosshairShape.Diamond)
                {
                    float distance = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    on = distance <= radius && (!part.isOutline || distance > radius - thickness);
                }
                else
                {
                    Vector3 b = Barycentric(new Vector2(x, y), new Vector2(center, TextureSize - 1),
                        new Vector2(1, 1), new Vector2(TextureSize - 1, 1));
                    float t = thickness / TextureSize;
                    on = b.x >= 0 && b.y >= 0 && b.z >= 0
                        && (!part.isOutline || b.x < t || b.y < t || b.z < t);
                }
                colors[y * TextureSize + x] = on ? Color.white : Color.clear;
            }
        part.runtimeTexture.SetPixels(colors);
        part.runtimeTexture.Apply();
        part.needsRebuild = false;
        return part.runtimeTexture;
    }

    public static void ReleaseTextures(IEnumerable<CrosshairPart> layers)
    {
        if (layers == null) return;
        foreach (CrosshairPart part in layers)
        {
            if (part == null || part.runtimeTexture == null) continue;
            if (Application.isPlaying) Destroy(part.runtimeTexture);
            else DestroyImmediate(part.runtimeTexture);
            part.runtimeTexture = null;
        }
    }

    private static Vector3 Barycentric(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 v0 = b - a, v1 = c - a, v2 = p - a;
        float d00 = Vector2.Dot(v0, v0), d01 = Vector2.Dot(v0, v1), d11 = Vector2.Dot(v1, v1);
        float d20 = Vector2.Dot(v2, v0), d21 = Vector2.Dot(v2, v1), d = d00 * d11 - d01 * d01;
        float v = (d11 * d20 - d01 * d21) / d, w = (d00 * d21 - d01 * d20) / d;
        return new Vector3(1 - v - w, v, w);
    }
}

public static class V2Ext
{
    public static Vector2 Rotate(this Vector2 v, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad, s = Mathf.Sin(radians), c = Mathf.Cos(radians);
        return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
    }
}
