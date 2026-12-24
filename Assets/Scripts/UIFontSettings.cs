using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum UIFontRole { Console, Title, Buttons }

public static class UIFontSettings
{
    public sealed class Choice
    {
        public readonly string Id, Name;
        public Choice(string id, string name) { Id = id; Name = name; }
    }

    private static readonly Choice[] Choices =
    {
        new Choice("default", "Standard"),
        new Choice("ShareTechMono-Regular", "Share Tech Mono"),
        new Choice("Aldrich-Regular", "Aldrich"),
        new Choice("Audiowide-Regular", "Audiowide"),
        new Choice("Electrolize-Regular", "Electrolize"),
        new Choice("Orbitron-Bold", "Orbitron"),
        new Choice("Rajdhani-Bold", "Rajdhani"),
        new Choice("SpaceMono-Bold", "Space Mono"),
        new Choice("PressStart2P-Regular", "Press Start 2P"),
        new Choice("Silkscreen-Regular", "Silkscreen"),
        new Choice("VT323-Regular", "VT323"),
        new Choice("DotGothic16-Regular", "DotGothic16"),
        new Choice("Jersey10-Regular", "Jersey 10"),
        new Choice("UIFontFiles/CsAmoneSlitscanRegularDemo-KVYaX", "CS Amone (demo)"),
        new Choice("UIFontFiles/CyberHorizon-ARAvL", "Cyber Horizon"),
        new Choice("UIFontFiles/DeliriumNcv-Vm5e", "Delirium NCV"),
        new Choice("UIFontFiles/DeliriumNeonNcv-J1AK", "Delirium Neon NCV"),
        new Choice("UIFontFiles/Excludeditalic-jEr99", "Excluded Italic"),
        new Choice("UIFontFiles/Excluded-z8XrX", "Excluded"),
        new Choice("UIFontFiles/PixelSpaceFreePersonalUseR-zrppw", "Pixel Space (personal)"),
        new Choice("UIFontFiles/NeotechRegular-YqpMv", "Neotech"),
        new Choice("UIFontFiles/FutechRegular-6RWrM", "Futech")
    };
    private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();
    private static readonly HashSet<string> Warnings = new HashSet<string>();
    [Serializable] private class CoverageEntry { public string id; public int[] ranges; }
    [Serializable] private class CoverageRegistry { public CoverageEntry[] fonts; }
    private static Dictionary<string, int[]> coverage;
    private static readonly string[] LegacyTitleFonts =
        { "PressStart2P-Regular", "Silkscreen-Regular", "VT323-Regular", "DotGothic16-Regular", "Jersey10-Regular" };
    public static event Action Changed;

    public static string PreferenceKey(UIFontRole role) => "Permafrost.UIFont." + role + ".V1";

    private static string DefaultId(UIFontRole role)
    {
        if (role == UIFontRole.Console) return "ShareTechMono-Regular";
        if (role != UIFontRole.Title) return "default";
        int legacy = PlayerPrefs.GetInt("Permafrost.TitleFontV4", 4);
        return LegacyTitleFonts[legacy >= 0 && legacy < LegacyTitleFonts.Length ? legacy : 4];
    }

    public static IReadOnlyList<Choice> Available()
    {
        var available = new List<Choice>();
        foreach (Choice choice in Choices)
            if (LoadFont(choice.Id) != null) available.Add(choice);
        return available;
    }

    public static string SelectedId(UIFontRole role)
    {
        string id = PlayerPrefs.GetString(PreferenceKey(role), DefaultId(role));
        foreach (Choice choice in Choices)
            if (choice.Id == id && LoadFont(id) != null) return id;
        WarnOnce("saved:" + role + ":" + id, "Ignoring unavailable " + role + " UI font: " + id);
        return DefaultId(role);
    }

    public static string SelectedName(UIFontRole role)
    {
        string id = SelectedId(role);
        foreach (Choice choice in Choices) if (choice.Id == id) return choice.Name;
        return "Standard";
    }

    public static void Select(UIFontRole role, string id)
    {
        bool available = false;
        foreach (Choice choice in Available()) if (choice.Id == id) available = true;
        if (!available) throw new ArgumentException("Select an available UI font.", nameof(id));
        PlayerPrefs.SetString(PreferenceKey(role), id);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void Cycle(UIFontRole role)
    {
        IReadOnlyList<Choice> choices = Available();
        string selected = SelectedId(role);
        int index = 0;
        for (int i = 0; i < choices.Count; i++) if (choices[i].Id == selected) index = i;
        Select(role, choices[(index + 1) % choices.Count].Id);
    }

    public static Font Resolve(UIFontRole role, string text)
    {
        string id = SelectedId(role);
        Font selected = LoadFont(id) ?? LoadFont("default");
        if (SupportsFace(id, selected, text)) return selected;
        WarnOnce("glyphs:" + id, "UI font " + id + " lacks some glyphs; using Standard for affected text.");
        return LoadFont("default");
    }

    public static bool Supports(Font font, string text)
    {
        foreach (var pair in Fonts)
            if (pair.Value == font) return SupportsFace(pair.Key, font, text);
        return SupportsFace("", font, text);
    }

    private static bool SupportsFace(string id, Font font, string text)
    {
        if (font == null) return false;
        if (coverage == null)
        {
            coverage = new Dictionary<string, int[]>();
            TextAsset asset = Resources.Load<TextAsset>("UIFontGlyphCoverage");
            if (asset != null)
            {
                try
                {
                    foreach (CoverageEntry entry in JsonUtility.FromJson<CoverageRegistry>(asset.text).fonts)
                        if (entry.ranges != null && entry.ranges.Length % 2 == 0) coverage[entry.id] = entry.ranges;
                }
                catch (Exception exception)
                { WarnOnce("coverage", "UI font coverage unavailable; using font-engine fallback: " + exception.Message); }
            }
            else WarnOnce("coverage", "UI font coverage unavailable; using font-engine fallback.");
        }
        coverage.TryGetValue(id, out int[] ranges);
        if (text != null)
            for (int i = 0; i < text.Length; i++)
            {
                char character = text[i];
                if (char.IsWhiteSpace(character) || char.IsControl(character)) continue;
                int code = character;
                if (char.IsHighSurrogate(character) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    code = char.ConvertToUtf32(character, text[++i]);
                if (ranges == null)
                {
                    if (!font.HasCharacter(character)) return false;
                    continue;
                }
                int low = 0, high = ranges.Length / 2 - 1;
                bool found = false;
                while (low <= high)
                {
                    int middle = (low + high) / 2;
                    if (code < ranges[middle * 2]) high = middle - 1;
                    else if (code > ranges[middle * 2 + 1]) low = middle + 1;
                    else { found = true; break; }
                }
                if (!found) return false;
            }
        return true;
    }

    private static Font LoadFont(string id)
    {
        if (Fonts.TryGetValue(id, out Font cached) && cached != null) return cached;
        Font font = id == "default" ? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") : Resources.Load<Font>(id);
        if (font != null) Fonts[id] = font;
        else WarnOnce("missing:" + id, "UI font resource unavailable: " + id + ". Standard remains available.");
        return font;
    }

    private static void WarnOnce(string key, string message)
    {
        if (Warnings.Add(key)) Debug.LogWarning(message);
    }

    public static void Bind(Text text, UIFontRole role)
    {
        UIFontBinding binding = text.GetComponent<UIFontBinding>();
        if (binding == null) binding = text.gameObject.AddComponent<UIFontBinding>();
        binding.Configure(role);
    }
}
