using System;
using System.Collections.Generic;
using System.Reflection;
using Horror;
using Photon.Bolt;
using Photon.Bolt.Internal;
using UdpKit;

namespace DevourMorePlayers;

internal static class VersionCheck
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const byte Marker = 0xD8;
    private const string Prefix = "DMP|";

    private static readonly Dictionary<IntPtr, string> Versions = new();

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(ServerConnectToken), nameof(ServerConnectToken.Write), new[] { typeof(UdpPacket) }, postfix: Hook(nameof(WritePostfix)));
        plugin.TryPatch(typeof(ServerConnectToken), nameof(ServerConnectToken.Read), new[] { typeof(UdpPacket) }, postfix: Hook(nameof(ReadPostfix)));
        plugin.TryPatch(typeof(Menu), nameof(Menu.ConnectRequest), new[] { typeof(UdpEndPoint), typeof(IProtocolToken) }, prefix: Hook(nameof(ConnectPrefix)));
        plugin.TryPatch(typeof(Menu), nameof(Menu.ConnectRefused), new[] { typeof(UdpEndPoint), typeof(IProtocolToken) }, prefix: Hook(nameof(RefusedPrefix)));
    }

    private static MethodInfo Hook(string name) => typeof(VersionCheck).GetMethod(name, Flags)!;

    private static void WritePostfix(UdpPacket packet)
    {
        try
        {
            if (!packet.CanWrite(8 + 8 * (Plugin.Version.Length + 4))) return;
            packet.WriteByte(Marker);
            packet.WriteString(Plugin.Version);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[version] version non jointe a la demande de connexion ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void ReadPostfix(ServerConnectToken __instance, UdpPacket packet)
    {
        try
        {
            if (!packet.CanRead(8) || packet.ReadByte() != Marker) return;
            if (Versions.Count > 32) Versions.Clear();
            Versions[__instance.Pointer] = packet.ReadString();
        }
        catch (Exception)
        {
        }
    }

    private static bool ConnectPrefix(UdpEndPoint endpoint, IProtocolToken token)
    {
        try
        {
            if (!Plugin.Settings.RequireSameVersion.Value || token == null) return true;

            Versions.TryGetValue(token.Pointer, out var theirs);
            if (theirs == Plugin.Version) return true;

            var reason = theirs == null
                ? $"Cette partie utilise le mod DevourMorePlayers {Plugin.Version}. Installez-le pour la rejoindre."
                : $"Version du mod différente : vous avez la {theirs}, l'hôte a la {Plugin.Version}. Relancez le jeu pour terminer la mise à jour.";

            BoltCore.RefuseConnection(endpoint, new ServerRefuseToken { reason = Prefix + reason }.Cast<IProtocolToken>());
            Plugin.Logger.LogInfo($"[version] connexion refusee : version {theirs ?? "absente"}, attendue {Plugin.Version}");
            return false;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[version] verification impossible, connexion laissee au jeu ({e.GetType().Name}: {e.Message})");
            return true;
        }
    }

    private static bool RefusedPrefix(Menu __instance, IProtocolToken token)
    {
        try
        {
            var reason = token?.TryCast<ServerRefuseToken>()?.reason;
            if (reason == null || !reason.StartsWith(Prefix, StringComparison.Ordinal)) return true;

            __instance.ShowJoinDiscordMessageModal(reason.Substring(Prefix.Length));
            __instance.OnServerBrowserBackButtonClick();
            return false;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[version] message de refus non affiche ({e.GetType().Name}: {e.Message})");
            return true;
        }
    }
}
