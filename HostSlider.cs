using System;
using System.Reflection;
using Horror;
using UnityEngine;
using UnityEngine.UI;

namespace DevourMorePlayers;

internal static class HostSlider
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;

    private static GameObject? _root;
    private static Text? _label;
    private static Action<float>? _onChanged;
    private static Slider? _slider;
    private static Menu? _menu;
    private static readonly GamepadLink Link = new(() => _menu?.hostStartButton);

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(Menu), "OnHostButtonClick", Type.EmptyTypes, postfix: Hook(nameof(ShowPostfix)));
        plugin.TryPatch(typeof(Menu), "OnHostBackButtonClick", Type.EmptyTypes, postfix: Hook(nameof(HidePostfix)));
        plugin.TryPatch(typeof(Menu), "OnHostStartButtonClick", Type.EmptyTypes, postfix: Hook(nameof(HidePostfix)));
        plugin.TryPatch(typeof(Menu), nameof(Menu.ShowLobby), new[] { typeof(bool) }, postfix: Hook(nameof(HidePostfix)));
    }

    private static MethodInfo Hook(string name) => typeof(HostSlider).GetMethod(name, Flags)!;

    private static void ShowPostfix(Menu __instance)
    {
        try
        {
            if (_root == null) Build(__instance);
            if (_root != null) _root.SetActive(true);
            _menu = __instance;
            if (_slider != null) Link.Attach(_slider);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[curseur] affichage impossible ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void HidePostfix()
    {
        try
        {
            if (_root != null) _root.SetActive(false);
            Link.Detach();
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[curseur] masquage impossible ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void Build(Menu menu)
    {
        _root = new GameObject("DevourMorePlayers.HostSlider");
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _root.AddComponent<GraphicRaycaster>();

        var panel = NewChild("Panel", _root.transform);
        Place(panel, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(520f, 110f));
        panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        var labelRect = NewChild("Label", panel);
        Place(labelRect, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(480f, 40f));
        _label = labelRect.gameObject.AddComponent<Text>();
        var fontSource = menu.serverNameText;
        if (fontSource != null) _label.font = fontSource.font;
        _label.fontSize = 28;
        _label.alignment = TextAnchor.MiddleCenter;
        _label.color = Color.white;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;
        _label.verticalOverflow = VerticalWrapMode.Overflow;
        _label.raycastTarget = false;

        var sliderRect = NewChild("MaxPlayersSlider", panel);
        Place(sliderRect, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(440f, 28f));

        var background = NewChild("Background", sliderRect);
        Stretch(background, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), 0f, 0f);
        background.gameObject.AddComponent<Image>().color = new Color(0.25f, 0.25f, 0.25f, 1f);

        var fillArea = NewChild("Fill Area", sliderRect);
        Stretch(fillArea, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), 0f, 0f);
        var fill = NewChild("Fill", fillArea);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.sizeDelta = Vector2.zero;
        fill.gameObject.AddComponent<Image>().color = new Color(0.65f, 0.08f, 0.08f, 1f);

        var handleArea = NewChild("Handle Slide Area", sliderRect);
        Stretch(handleArea, Vector2.zero, Vector2.one, 10f, 10f);
        var handle = NewChild("Handle", handleArea);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = new Vector2(0f, 1f);
        handle.sizeDelta = new Vector2(20f, 0f);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Color.white;

        var slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.wholeNumbers = true;
        slider.minValue = ModConfig.MinPlayers;
        slider.maxValue = ModConfig.MaxPlayersCeiling;
        slider.value = ModConfig.ClampMaxPlayers(Plugin.Settings.MaxPlayers.Value);
        slider.interactable = true;
        _slider = slider;

        _onChanged = OnChanged;
        slider.onValueChanged.AddListener(_onChanged);
        Refresh((int)slider.value);

        Plugin.Logger.LogInfo($"[curseur] cree, valeur {slider.value} (de {slider.minValue} a {slider.maxValue})");
    }

    private static void OnChanged(float value)
    {
        var players = ModConfig.ClampMaxPlayers(Mathf.RoundToInt(value));
        if (Plugin.Settings.MaxPlayers.Value != players) Plugin.Settings.MaxPlayers.Value = players;
        Refresh(players);
    }

    private static void Refresh(int players)
    {
        if (_label != null) _label.text = $"Joueurs max : {players}";
    }

    private static RectTransform NewChild(string name, Transform parent)
    {
        var child = new GameObject(name);
        var rect = child.AddComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, float left, float right)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, 0f);
        rect.offsetMax = new Vector2(-right, 0f);
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
    }
}
