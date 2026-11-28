using System;
using System.Reflection;
using System.Text.RegularExpressions;
using Horror;
using Photon.Bolt;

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
            Type.EmptyTypes, prefix: Hook(nameof(FadeInGamePrefix)));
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
