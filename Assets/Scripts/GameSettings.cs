using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Shared preferences for the title and both gameplay scenes.</summary>
public static class GameSettings
{
    private const string Prefix = "Permafrost.Options.";
    public static event Action Changed;
    public static event Action BindingsChanged;
    public static float Volume => Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Volume", 0.8f));
    public static float Sensitivity => Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Sensitivity", 0.05f), 0.01f, 0.2f);
    public static float FieldOfView => Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "FOV", 80f), 60f, 110f);
    public static bool InvertY => PlayerPrefs.GetInt(Prefix + "InvertY", 0) == 1;
    public static bool HoldToCrouch => PlayerPrefs.GetInt("HoldToCrouch", 0) == 1;
    public static bool Fullscreen => PlayerPrefs.GetInt(Prefix + "Fullscreen", 1) == 1;
    public static bool VSync => PlayerPrefs.GetInt(Prefix + "VSync", 1) == 1;
    public static int FrameLimit => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "FrameLimit", 120), 30, 240);
    public static int ResolutionIndex => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Resolution", 1), 0, 2);
    public static readonly Vector2Int[] Resolutions =
    {
        new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440)
    };

    public static void SetFloat(string name, float value)
    {
        PlayerPrefs.SetFloat(Prefix + name, value);
        Save(false);
    }

    public static void SetBool(string name, bool value)
    {
        PlayerPrefs.SetInt(name == "HoldToCrouch" ? name : Prefix + name, value ? 1 : 0);
        Save(name == "Fullscreen");
    }

    public static void SetInt(string name, int value)
    {
        PlayerPrefs.SetInt(Prefix + name, value);
        Save(name == "Resolution");
    }

    private static void Save(bool updateDisplay)
    {
        PlayerPrefs.Save();
        Apply(updateDisplay);
        Changed?.Invoke();
    }

    public static void Apply(bool updateDisplay = true)
    {
        AudioListener.volume = Volume;
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = FrameLimit;
        if (updateDisplay && !Application.isEditor)
        {
            Vector2Int resolution = Resolutions[ResolutionIndex];
            Screen.SetResolution(resolution.x, resolution.y,
                Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }

    // Action IDs and binding IDs are stable across PlayerInput's private copy and the asset
    // used by the grapple/tool components. Keep the existing per-action save format.
    public static void LoadBindings(InputActionAsset asset)
    {
        if (asset == null) return;
        foreach (InputAction action in asset)
            LoadBinding(action);
    }

    public static void LoadBinding(InputAction action)
    {
        if (action == null) return;
        string json = PlayerPrefs.GetString(action.id.ToString(), "");
        action.RemoveAllBindingOverrides();
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            action.LoadBindingOverridesFromJson(json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Ignoring invalid saved binding for " + action.name + ": " + exception.Message);
        }
    }

    public static void SaveBinding(InputAction action)
    {
        PlayerPrefs.SetString(action.id.ToString(), action.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
        BindingsChanged?.Invoke();
    }

    public static bool IsBindable(InputBinding binding)
    {
        return !binding.isComposite && (binding.path.StartsWith("<Keyboard>/", StringComparison.Ordinal)
            || binding.path.StartsWith("<Mouse>/", StringComparison.Ordinal))
            && binding.path != "<Mouse>/delta" && binding.path != "<Mouse>/position"
            && binding.action != "RebindMenu";
    }

    public static bool HasConflict(InputActionAsset asset, InputAction action, int index, string path)
    {
        foreach (InputAction other in asset)
            for (int i = 0; i < other.bindings.Count; i++)
                if (!(other == action && i == index) && IsBindable(other.bindings[i])
                    && PathsOverlap(other.bindings[i].effectivePath, path))
                    return true;
        return false;
    }

    private static bool PathsOverlap(string first, string second)
    {
        if (string.Equals(first, second, StringComparison.OrdinalIgnoreCase)) return true;
        foreach (string modifier in new[] { "shift", "ctrl", "alt" })
        {
            string combined = "<Keyboard>/" + modifier;
            string left = "<Keyboard>/left" + modifier;
            string right = "<Keyboard>/right" + modifier;
            if (string.Equals(first, combined, StringComparison.OrdinalIgnoreCase)
                && (string.Equals(second, left, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(second, right, StringComparison.OrdinalIgnoreCase))) return true;
            if (string.Equals(second, combined, StringComparison.OrdinalIgnoreCase)
                && (string.Equals(first, left, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(first, right, StringComparison.OrdinalIgnoreCase))) return true;
        }
        return false;
    }

    public static void Reset(InputActionAsset asset)
    {
        foreach (string key in new[] { "Volume", "Sensitivity", "FOV", "InvertY", "Fullscreen",
                     "VSync", "FrameLimit", "Resolution" })
            PlayerPrefs.DeleteKey(Prefix + key);
        PlayerPrefs.DeleteKey("HoldToCrouch");
        CrosshairSettings.Reset();
        if (asset != null)
            foreach (InputAction action in asset)
            {
                action.RemoveAllBindingOverrides();
                PlayerPrefs.DeleteKey(action.id.ToString());
            }
        Save(true);
        BindingsChanged?.Invoke();
    }
}
