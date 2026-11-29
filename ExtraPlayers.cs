using System;
using System.Reflection;
using System.Text.RegularExpressions;
using Horror;
using Photon.Bolt;
using UnityEngine;

namespace DevourMorePlayers;

internal static class ExtraPlayers
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const int VanillaSpawnPoints = 4;

    private static bool _withoutSlot;

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(Menu), nameof(Menu.OnEvent),
            new[] { typeof(HostStartedGameEvent) }, prefix: Hook(nameof(HostStartedGamePrefix)));

        plugin.TryPatch(typeof(SurvivalNetworkCallbacks), "FadeInGame",
            Type.EmptyTypes, prefix: Hook(nameof(FadeInGamePrefix)), finalizer: Hook(nameof(FadeInGameFinalizer)));

        plugin.TryPatch(typeof(BoltNetwork), nameof(BoltNetwork.Instantiate),
            new[] { typeof(PrefabId), typeof(IProtocolToken), typeof(Vector3), typeof(Quaternion) },
            prefix: Hook(nameof(InstantiatePrefix)));
    }

    private static bool _spawning;

    private static void FadeInGameFinalizer() => _spawning = false;

    private static void InstantiatePrefix(ref Vector3 position)
    {
        if (!_spawning || !_withoutSlot) return;
        try
        {
            var server = BoltNetwork.Server;
            var seed = server == null ? UnityEngine.Random.Range(0, 360) : (int)server.ConnectionId;
            var free = FreeSpotAround(position, seed);
            if (free == position) return;

            Plugin.Logger.LogInfo($"[joueurs] apparition decalee de {Vector3.Distance(free, position):0.0} m pour ne pas se superposer");
            position = free;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[joueurs] apparition non decalee ({e.GetType().Name}: {e.Message})");
        }
    }

    private const float SpreadRadius = 1.1f;
    private const float CapsuleRadius = 0.35f;

    private static Vector3 FreeSpotAround(Vector3 origin, int seed)
    {
        var start = seed * 137.5f;
        var eye = Vector3.up * 1.2f;
        for (var step = 0; step < 8; step++)
        {
            var angle = (start + step * 45f) * Mathf.Deg2Rad;
            var candidate = origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SpreadRadius;

            if (Physics.Linecast(origin + eye, candidate + eye, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(candidate + Vector3.up * 1.5f, Vector3.down, out var ground, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;

            var feet = ground.point;
            var bottom = feet + Vector3.up * (CapsuleRadius + 0.05f);
            var top = feet + Vector3.up * 1.6f;
            if (Physics.CheckCapsule(bottom, top, CapsuleRadius, ~0, QueryTriggerInteraction.Ignore)) continue;

            return feet;
        }

        return origin;
    }

    private static MethodInfo Hook(string name) => typeof(ExtraPlayers).GetMethod(name, Flags)!;

    public static void ShowPlayerCount(Menu menu, int players, int max)
    {
        try
        {
            var label = menu.serverNameText;
            if (label == null) return;

            var name = Regex.Replace(label.text ?? string.Empty, @"\s*\[\d+/\d+\]$", string.Empty);
            label.text = $"{name} [{players}/{max}]";
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[joueurs] compteur du lobby non affiche ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void HostStartedGamePrefix()
    {
        _withoutSlot = false;
        try
        {
            if (!BoltNetwork.IsClient) return;

            var lobby = UnityEngine.Object.FindObjectOfType<SurvivalLobbyController>();
            var server = BoltNetwork.Server;
            if (lobby == null || server == null) return;

            var mine = (int)server.ConnectionId;
            var players = lobby.state.Players;
            var found = false;
            for (var i = 0; i < players.Length; i++)
            {
                if (players[i].ConnectionId == mine) found = true;
            }

            _withoutSlot = !found;
            Plugin.Logger.LogInfo($"[joueurs] lancement de la partie : connexion {mine}, case dans le lobby = {found}");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[joueurs] case du lobby non determinee ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void FadeInGamePrefix()
    {
        _spawning = true;
        if (!_withoutSlot) return;
        try
        {
            var session = SessionHelpers.singleton;
            if (session == null) return;

            session.playerIndex = UnityEngine.Random.Range(0, VanillaSpawnPoints);
            Plugin.Logger.LogInfo($"[joueurs] sans case dans le lobby : apparition sur le point {session.playerIndex + 1}");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[joueurs] point d'apparition non modifie ({e.GetType().Name}: {e.Message})");
        }
    }
}
