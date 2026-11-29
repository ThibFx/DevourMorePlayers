using System;
using UnityEngine;
using UnityEngine.UI;

namespace DevourMorePlayers;

internal static class Notice
{
    private const float Duration = 20f;

    private static volatile string? _pending;

    private static GameObject? _root;
    private static float _hideAt;

    public static void UpdateInstalled(Version version) =>
        _pending = $"DevourMorePlayers {version} est installé. Relancez le jeu pour l'activer.";

    public static void Tick()
    {
        var message = _pending;
        if (message != null)
        {
            _pending = null;
            try { Show(message); }
            catch (Exception e) { Plugin.Logger.LogWarning($"[maj] message non affiche ({e.GetType().Name}: {e.Message})"); }
        }

        if (_root != null && _root.activeSelf && Time.unscaledTime > _hideAt) _root.SetActive(false);
    }

    private static void Show(string message)
    {
        if (_root == null) Build();
        if (_root == null) return;

        _root.GetComponentInChildren<Text>().text = message;
        _root.SetActive(true);
        _hideAt = Time.unscaledTime + Duration;
    }

    private static void Build()
    {
        _root = new GameObject("DevourMorePlayers.Notice");
        UnityEngine.Object.DontDestroyOnLoad(_root);
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1100;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Panel").AddComponent<RectTransform>();
        panel.SetParent(_root.transform, false);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -24f);
        panel.sizeDelta = new Vector2(900f, 64f);
        panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);

        var label = new GameObject("Label").AddComponent<RectTransform>();
        label.SetParent(panel, false);
        label.anchorMin = Vector2.zero;
        label.anchorMax = Vector2.one;
        label.sizeDelta = Vector2.zero;
        var text = label.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 26;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
    }
}
