using System;
using System.Reflection;
using HarmonyLib;
using Horror;
using Photon.Bolt;
using Photon.Bolt.Internal;
using Steamworks;
using UdpKit;

namespace DevourMorePlayers;

internal static class Diagnostics
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private static bool? _lastLobbyIsFull;

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(SteamMatchmaking), nameof(SteamMatchmaking.CreateLobby),
            new[] { typeof(ELobbyType), typeof(int) }, prefix: Hook(nameof(CreateLobbyPrefix)));

        plugin.TryPatch(typeof(Menu), nameof(Menu.BoltStartDone),
            Type.EmptyTypes, postfix: Hook(nameof(BoltStartDonePostfix)));

        plugin.TryPatch(typeof(Menu), nameof(Menu.SessionCreatedOrUpdated),
            new[] { typeof(UdpSession) }, postfix: Hook(nameof(SessionCreatedOrUpdatedPostfix)));

        plugin.TryPatch(typeof(SurvivalLobbyController), nameof(SurvivalLobbyController.Attached),
            Type.EmptyTypes, postfix: Hook(nameof(LobbyAttachedPostfix)));

        plugin.TryPatch(typeof(SurvivalLobbyController), nameof(SurvivalLobbyController.LobbyIsFull),
            Type.EmptyTypes, postfix: Hook(nameof(LobbyIsFullPostfix)));

        if (Plugin.Settings.TraceConnections.Value)
        {
            InstallConnectionTraces(plugin);
        }

        InstallEndTraces(plugin);
    }

    private static void InstallEndTraces(Plugin plugin)
    {
        var enter = Hook(nameof(EndStepPrefix));
        var fail = Hook(nameof(EndStepFinalizer));
        plugin.TryPatch(typeof(Survival), nameof(Survival.OnEndingEvent), null, prefix: enter, finalizer: fail);
        plugin.TryPatch(typeof(Survival), nameof(Survival.PlayEnding), null, prefix: enter, finalizer: fail);
        plugin.TryPatch(typeof(Survival), nameof(Survival.OnEndingComplete), null, prefix: enter, finalizer: fail);
        plugin.TryPatch(typeof(GameUI), nameof(GameUI.ExitGame), null, prefix: enter, finalizer: fail);
        plugin.TryPatch(typeof(Menu), nameof(Menu.SceneLoadLocalDone), null, prefix: enter, finalizer: fail);
        plugin.TryPatch(typeof(Menu), nameof(Menu.ShowGameStats), null, prefix: enter, finalizer: fail);
    }

    private static void EndStepPrefix(MethodBase __originalMethod)
    {
        Log($"[fin] {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}");
    }

    private static void EndStepFinalizer(MethodBase __originalMethod, Exception? __exception)
    {
        if (__exception == null) return;
        Plugin.Logger.LogError($"[fin] {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name} a echoue : {__exception.GetType().Name}: {__exception.Message}");
    }

    private static void InstallConnectionTraces(Plugin plugin)
    {
        plugin.TryPatch(typeof(Menu), nameof(Menu.ConnectRequest),
            new[] { typeof(UdpEndPoint), typeof(IProtocolToken) }, prefix: Hook(nameof(ConnectRequestPrefix)));

        plugin.TryPatch(typeof(BoltCore), nameof(BoltCore.AcceptConnection),
            new[] { typeof(UdpEndPoint), typeof(Il2CppSystem.Object), typeof(IProtocolToken) }, prefix: Hook(nameof(AcceptConnectionPrefix)));

        plugin.TryPatch(typeof(BoltCore), nameof(BoltCore.RefuseConnection),
            new[] { typeof(UdpEndPoint), typeof(IProtocolToken) }, prefix: Hook(nameof(RefuseConnectionPrefix)));

        plugin.TryPatch(typeof(SurvivalLobbyController), nameof(SurvivalLobbyController.SetupPlayer),
            new[] { typeof(string), typeof(uint), typeof(string), typeof(bool), typeof(string), typeof(string) },
            prefix: Hook(nameof(SetupPlayerPrefix)), postfix: Hook(nameof(SetupPlayerPostfix)));

        plugin.TryPatch(typeof(Menu), nameof(Menu.Connected),
            new[] { typeof(BoltConnection) }, postfix: Hook(nameof(ConnectedPostfix)));

        plugin.TryPatch(typeof(Menu), nameof(Menu.Disconnected),
            new[] { typeof(BoltConnection) }, prefix: Hook(nameof(DisconnectedPrefix)));

        plugin.TryPatch(typeof(Menu), nameof(Menu.ConnectRefused),
            new[] { typeof(UdpEndPoint), typeof(IProtocolToken) }, prefix: Hook(nameof(ConnectRefusedPrefix)));

        plugin.TryPatch(typeof(Menu), nameof(Menu.SessionConnectFailed),
            new[] { typeof(UdpSession), typeof(IProtocolToken), typeof(UdpSessionError) }, prefix: Hook(nameof(SessionConnectFailedPrefix)));
    }

    private static string RefuseReason(IProtocolToken? token) =>
        Read(() => token?.TryCast<ServerRefuseToken>()?.reason ?? "(pas de jeton de refus)");

    private static void ConnectRequestPrefix()
    {
        Log("[hote] demande de connexion recue (Menu.ConnectRequest)");
    }

    private static void AcceptConnectionPrefix()
    {
        Log("[hote] connexion ACCEPTEE (BoltCore.AcceptConnection)");
    }

    private static void RefuseConnectionPrefix(IProtocolToken token)
    {
        Log($"[hote] connexion REFUSEE (BoltCore.RefuseConnection), raison = {RefuseReason(token)}");
    }

    private static void SetupPlayerPrefix(uint connectionId, bool isHost)
    {
        Log($"[hote] SetupPlayer : connexion {connectionId}, isHost={isHost}");
    }

    private static void SetupPlayerPostfix(SurvivalLobbyController __instance, uint connectionId)
    {
        var lobby = __instance;
        Log($"[hote] SetupPlayer termine pour la connexion {connectionId}. Cases : " + Read(() =>
        {
            var players = lobby.state.Players;
            var parts = new string[players.Length];
            for (var i = 0; i < players.Length; i++)
            {
                var p = players[i];
                parts[i] = string.IsNullOrEmpty(p.Name) ? $"{i}=vide" : $"{i}=connexion {p.ConnectionId}";
            }

            return string.Join(", ", parts);
        }));
    }

    private static void ConnectedPostfix(BoltConnection connection)
    {
        Log($"connexion etablie (Menu.Connected), id = {Read(() => connection.ConnectionId)}");
    }

    private static void DisconnectedPrefix(BoltConnection connection)
    {
        Log($"connexion fermee (Menu.Disconnected), id = {Read(() => connection.ConnectionId)}");
    }

    private static void ConnectRefusedPrefix(IProtocolToken token)
    {
        Log($"[client] l'hote a refuse la connexion (Menu.ConnectRefused), raison = {RefuseReason(token)}");
    }

    private static void SessionConnectFailedPrefix(UdpSessionError errorReason)
    {
        Log($"[client] echec de connexion a la session (Menu.SessionConnectFailed), erreur = {errorReason}");
    }

    private static MethodInfo Hook(string name) => typeof(Diagnostics).GetMethod(name, Flags)!;

    private static void Log(string message) => Plugin.Logger.LogInfo("[diag] " + message);

    private static string Read(Func<object?> getter)
    {
        try
        {
            return getter()?.ToString() ?? "null";
        }
        catch (Exception e)
        {
            return $"<erreur {e.GetType().Name}>";
        }
    }

    private static void CreateLobbyPrefix(ELobbyType eLobbyType, int cMaxMembers)
    {
        Log($"SteamMatchmaking.CreateLobby : type={eLobbyType}, cMaxMembers={cMaxMembers}");
    }

    private static void BoltStartDonePostfix()
    {
        Log($"Bolt demarre : IsServer={Read(() => BoltNetwork.IsServer)}, IsClient={Read(() => BoltNetwork.IsClient)}");
        Log($"  BoltNetwork.MaxConnections = {Read(() => BoltNetwork.MaxConnections)}");
        Log($"  BoltCore._config.serverConnectionLimit = {Read(() => BoltCore._config.serverConnectionLimit)}");
        Log($"  BoltCore._config.serverConnectionAcceptMode = {Read(() => BoltCore._config.serverConnectionAcceptMode)}");
        Log($"  BoltCore._udpConfig.ConnectionLimit = {Read(() => BoltCore._udpConfig.ConnectionLimit)}");
    }

    private static void SessionCreatedOrUpdatedPostfix(UdpSession session)
    {
        Log($"Session Bolt creee ou mise a jour : ConnectionsMax={Read(() => session.ConnectionsMax)}, ConnectionsCurrent={Read(() => session.ConnectionsCurrent)}");
    }

    private static void LobbyAttachedPostfix(SurvivalLobbyController __instance)
    {
        var lobby = __instance;
        Log("Lobby attache :");
        Log($"  state.Players.Length (tableau reseau Bolt) = {Read(() => lobby.state.Players.Length)}");
        Log($"  survivalPlayerLobbyPositions.Length = {Read(() => lobby.survivalPlayerLobbyPositions.Length)}");
        Log($"  survivalPlayerCanvases.Length = {Read(() => lobby.survivalPlayerCanvases.Length)}");
        Log($"  survivalPlayerSpotlights.Length = {Read(() => lobby.survivalPlayerSpotlights.Length)}");
        Log($"  speakingImages.Length = {Read(() => lobby.speakingImages.Length)}");
        Log($"  survivalPrefabs.Length (personnages) = {Read(() => lobby.survivalPrefabs.Length)}");
    }

    private static void LobbyIsFullPostfix(bool __result)
    {
        if (_lastLobbyIsFull == __result) return;
        _lastLobbyIsFull = __result;
        Log($"SurvivalLobbyController.LobbyIsFull -> {__result}");
    }
}
