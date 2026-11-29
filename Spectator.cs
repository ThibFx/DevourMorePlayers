using System;
using System.Collections.Generic;
using System.Reflection;
using Horror;
using Photon.Bolt;
using Rewired;
using UnityEngine;
using UnityEngine.UI;

namespace DevourMorePlayers;

internal static class Spectator
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const string PlayerTag = "Player";

    public static bool Active { get; private set; }

    private static GameObject? _root;
    private static Camera? _camera;
    private static Text? _hint;
    private static readonly List<GameObject> Targets = new();
    private static readonly List<AudioListener> Muted = new();
    private static int _index;
    private static float _refreshAt;

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(SurvivalNetworkCallbacks), "FadeInGame", Type.EmptyTypes,
            prefix: typeof(Spectator).GetMethod(nameof(FadeInGamePrefix), Flags));
    }

    private static bool FadeInGamePrefix(SurvivalNetworkCallbacks __instance)
    {
        if (!Roster.WantsSpectate || !BoltNetwork.IsClient) return true;
        try
        {
            var ui = __instance.gameUI;
            if (ui != null)
            {
                var loading = ui.loadingMenuCanvasGroup;
                if (loading != null) ui.StartCoroutine(CanvasFadeController.FadeOut(loading, 1f, 0f, false));
            }

            __instance.colorGradingController?.FadeIn(2f, false, false);
            Begin();
            Plugin.Logger.LogInfo("[spectateur] partie suivie en spectateur");
            return false;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[spectateur] mode spectateur impossible, apparition normale ({e.GetType().Name}: {e.Message})");
            End();
            return true;
        }
    }

    private static void Begin()
    {
        Active = true;
        _index = 0;
        _refreshAt = 0f;

        _root = new GameObject("DevourMorePlayers.Spectator");
        _camera = _root.AddComponent<Camera>();
        _camera.depth = 50f;
        _camera.fieldOfView = 70f;
        _camera.nearClipPlane = 0.05f;

        foreach (var listener in UnityEngine.Object.FindObjectsOfType<AudioListener>())
        {
            if (!listener.enabled) continue;
            listener.enabled = false;
            Muted.Add(listener);
        }
        _root.AddComponent<AudioListener>();

        var overlay = new GameObject("Hint");
        overlay.transform.SetParent(_root.transform, false);
        var canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;
        var scaler = overlay.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var label = new GameObject("Label").AddComponent<RectTransform>();
        label.SetParent(overlay.transform, false);
        label.anchorMin = label.anchorMax = new Vector2(0.5f, 0f);
        label.pivot = new Vector2(0.5f, 0f);
        label.anchoredPosition = new Vector2(0f, 30f);
        label.sizeDelta = new Vector2(1000f, 50f);
        _hint = label.gameObject.AddComponent<Text>();
        _hint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _hint.fontSize = 24;
        _hint.alignment = TextAnchor.MiddleCenter;
        _hint.color = Color.white;
        _hint.raycastTarget = false;
    }

    private static void End()
    {
        Active = false;
        foreach (var listener in Muted)
        {
            try { if (listener != null) listener.enabled = true; }
            catch (Exception) { }
        }
        Muted.Clear();
        Targets.Clear();

        if (_root != null) UnityEngine.Object.Destroy(_root);
        _root = null;
        _camera = null;
        _hint = null;
    }

    public static void Tick()
    {
        if (!Active) return;
        try
        {
            if (_root == null || UnityEngine.Object.FindObjectOfType<Survival>() == null)
            {
                End();
                return;
            }

            if (Time.unscaledTime >= _refreshAt)
            {
                _refreshAt = Time.unscaledTime + 1f;
                Targets.Clear();
                foreach (var player in GameObject.FindGameObjectsWithTag(PlayerTag)) Targets.Add(player);
                Targets.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
            }

            var keyboard = ReInput.controllers?.Keyboard;
            if (keyboard != null && Targets.Count > 0)
            {
                if (keyboard.GetKeyDown(KeyCode.RightArrow) || keyboard.GetKeyDown(KeyCode.D) || keyboard.GetKeyDown(KeyCode.Space)) _index++;
                if (keyboard.GetKeyDown(KeyCode.LeftArrow) || keyboard.GetKeyDown(KeyCode.A)) _index--;
            }

            if (Targets.Count == 0)
            {
                if (_hint != null) _hint.text = "Spectateur : en attente des joueurs";
                return;
            }

            _index = ((_index % Targets.Count) + Targets.Count) % Targets.Count;
            var target = Targets[_index].transform;
            var desired = target.position - target.forward * 3.2f + Vector3.up * 2.2f;
            var cam = _camera!.transform;
            var blend = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            cam.position = Vector3.Lerp(cam.position, desired, blend);
            cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(target.position + Vector3.up * 1.4f - cam.position), blend);

            if (_hint != null) _hint.text = $"Spectateur · joueur {_index + 1} / {Targets.Count} · flèches gauche / droite pour changer";
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[spectateur] camera interrompue ({e.GetType().Name}: {e.Message})");
            End();
        }
    }
}
