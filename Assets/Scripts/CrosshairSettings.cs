using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public static class CrosshairSettings
{
    public const string PreferenceKey = "Permafrost.Crosshair.V1";
    public static event Action Changed;
    public static string UserPresetDirectory => Path.Combine(Application.persistentDataPath, "Crosshairs");
    private static string BundledPresetDirectory => Path.Combine(Application.streamingAssetsPath, "Crosshairs");

    public static CrosshairSystem.CrosshairData Load(List<CrosshairSystem.CrosshairPart> fallback = null)
    {
        string json = PlayerPrefs.GetString(PreferenceKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { return Normalize(JsonUtility.FromJson<CrosshairSystem.CrosshairData>(json)); }
            catch (Exception exception) { Debug.LogWarning("Ignoring invalid crosshair preference: " + exception.Message); }
        }
        return fallback != null && fallback.Count > 0
            ? Normalize(new CrosshairSystem.CrosshairData { parts = fallback }) : Standard();
    }

    public static CrosshairSystem.CrosshairData Standard()
    {
        return new CrosshairSystem.CrosshairData
        {
            parts = new List<CrosshairSystem.CrosshairPart>
            {
                new CrosshairSystem.CrosshairPart { name = "Dot", shape = CrosshairSystem.CrosshairShape.Circle,
                    width = 4, height = 4, saturation = 0, value = 1 }
            }
        };
    }

    public static void Save(CrosshairSystem.CrosshairData data)
    {
        PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(Normalize(data)));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void Reset() => Save(Standard());

    public static CrosshairSystem.CrosshairData Normalize(CrosshairSystem.CrosshairData data)
    {
        if (data == null || data.parts == null) throw new ArgumentException("Crosshair data must contain a parts list.");
        var copy = new CrosshairSystem.CrosshairData();
        foreach (CrosshairSystem.CrosshairPart source in data.parts)
        {
            if (source == null) continue;
            var part = JsonUtility.FromJson<CrosshairSystem.CrosshairPart>(JsonUtility.ToJson(source));
            part.name = part.name ?? "Layer";
            if (!Enum.IsDefined(typeof(CrosshairSystem.CrosshairShape), part.shape))
                part.shape = CrosshairSystem.CrosshairShape.Square;
            part.offset = new Vector2(Finite(part.offset.x, -500, 500), Finite(part.offset.y, -500, 500));
            part.width = Finite(part.width, 0, 512);
            part.height = Finite(part.height, 0, 512);
            part.rotation = Mathf.Repeat(Finite(part.rotation, -3600, 3600), 360);
            part.outlineThickness = Finite(part.outlineThickness, 0.5f, 100);
            part.hue = Finite(part.hue, 0, 1);
            part.saturation = Finite(part.saturation, 0, 1);
            part.value = Finite(part.value, 0, 1);
            float alpha = Finite(part.cachedColor.a, 0, 1);
            part.cachedColor = Color.HSVToRGB(part.hue, part.saturation, part.value);
            part.cachedColor.a = alpha;
            part.needsRebuild = true;
            copy.parts.Add(part);
        }
        return copy;
    }

    private static float Finite(float value, float min, float max) =>
        float.IsNaN(value) || float.IsInfinity(value) ? min : Mathf.Clamp(value, min, max);

    public static IReadOnlyList<string> PresetNames()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string directory in new[] { BundledPresetDirectory, UserPresetDirectory })
            if (Directory.Exists(directory))
                foreach (string file in Directory.GetFiles(directory, "*.json"))
                    names.Add(Path.GetFileNameWithoutExtension(file));
        return names.ToList();
    }

    public static void SavePreset(string name, CrosshairSystem.CrosshairData data, string directory = null)
    {
        ValidateName(name);
        directory = directory ?? UserPresetDirectory;
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name + ".json"), JsonUtility.ToJson(Normalize(data), true));
    }

    public static void LoadPreset(string name, string directory = null)
    {
        ValidateName(name);
        string file = Path.Combine(directory ?? UserPresetDirectory, name + ".json");
        if (!File.Exists(file) && directory == null) file = Path.Combine(BundledPresetDirectory, name + ".json");
        Save(Normalize(JsonUtility.FromJson<CrosshairSystem.CrosshairData>(File.ReadAllText(file))));
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name != name.Trim()
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name == "." || name == "..")
            throw new ArgumentException("Use a valid preset filename without path separators.", nameof(name));
    }
}
