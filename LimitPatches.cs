using System;
using System.Reflection;
using Horror;
using Photon.Bolt;
using Photon.Bolt.Internal;
using Steamworks;

namespace DevourMorePlayers;

internal static class LimitPatches
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;

    private static int MaxPlayers => ModConfig.ClampMaxPlayers(Plugin.Settings.MaxPlayers.Value);

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(SteamMatchmaking), nameof(SteamMatchmaking.CreateLobby),
            new[] { typeof(ELobbyType), typeof(int) }, prefix: Hook(nameof(CreateLobbyPrefix)));

        plugin.TryPatch(typeof(BoltCore), nameof(BoltCore.BeginStart),
            new[] { typeof(ControlCommandStart) }, prefix: Hook(nameof(BeginStartPrefix)));

        plugin.TryPatch(typeof(Menu), nameof(Menu.Connected),
            new[] { typeof(BoltConnection) }, postfix: Hook(nameof(ConnectedPostfix)));
        plugin.TryPatch(typeof(Menu), nameof(Menu.Disconnected),
            new[] { typeof(BoltConnection) }, postfix: Hook(nameof(DisconnectedPostfix)));
        plugin.TryPatch(typeof(SurvivalLobbyController), nameof(SurvivalLobbyController.LobbyIsFull),
            Type.EmptyTypes, postfix: Hook(nameof(LobbyIsFullPostfix)));
    }

    private static int _clients;

    internal static int ConnectedPlayers => _clients + 1;

    private static void ConnectedPostfix(Menu __instance)
    {
        if (!BoltNetwork.IsServer) return;
        _clients++;
        Plugin.Logger.LogInfo($"[limite] joueurs connectes : {_clients + 1} / {MaxPlayers}");
        ExtraPlayers.ShowPlayerCount(__instance, _clients + 1, MaxPlayers);
    }

    private static void DisconnectedPostfix(Menu __instance)
    {
        if (!BoltNetwork.IsServer) return;
        if (_clients > 0) _clients--;
        Plugin.Logger.LogInfo($"[limite] joueurs connectes : {_clients + 1} / {MaxPlayers}");
        ExtraPlayers.ShowPlayerCount(__instance, _clients + 1, MaxPlayers);
    }

    private static void LobbyIsFullPostfix(ref bool __result)
    {
        if (!BoltNetwork.IsServer) return;
        __result = _clients + 1 >= MaxPlayers;
    }

    private static MethodInfo Hook(string name) => typeof(LimitPatches).GetMethod(name, Flags)!;

    private static void CreateLobbyPrefix(ref int cMaxMembers)
    {
        var wanted = MaxPlayers;
        if (cMaxMembers == wanted) return;

        Plugin.Logger.LogInfo($"[limite] lobby Steam : cMaxMembers {cMaxMembers} -> {wanted}");
        cMaxMembers = wanted;
    }

    private static void BeginStartPrefix(ControlCommandStart cmd)
    {
        try
        {
            _clients = 0;
            AiArrays.Reset();
            if (cmd == null || cmd.Mode != BoltNetworkModes.Server) return;

            var config = cmd.Config;
            var wanted = MaxPlayers;
            if (config == null || config.serverConnectionLimit == wanted) return;

            Plugin.Logger.LogInfo($"[limite] Bolt : serverConnectionLimit {config.serverConnectionLimit} -> {wanted}");
            config.serverConnectionLimit = wanted;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[limite] Bolt : lecture de la configuration impossible ({e.GetType().Name}: {e.Message})");
        }
    }
}
