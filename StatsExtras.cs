using System;
using System.Collections.Generic;
using System.Reflection;
using Horror;
using UdpKit;

namespace DevourMorePlayers;

internal static class StatsExtras
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const byte Marker = 0xD7;

    private const int BudgetBits = 1100 * 8;
    private const int PlayerBits = 160 * 8;

    private static readonly List<GameStatsPlayerToken> Pending = new();
    private static readonly Dictionary<IntPtr, List<GameStatsPlayerToken>> Extras = new();

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(IngameStatsTracker), nameof(IngameStatsTracker.CreateGameStatsToken), Type.EmptyTypes,
            postfix: Hook(nameof(CreatePostfix)));
        plugin.TryPatch(typeof(GameStatsToken), nameof(GameStatsToken.Write), new[] { typeof(UdpPacket) },
            postfix: Hook(nameof(WritePostfix)));
        plugin.TryPatch(typeof(GameStatsToken), nameof(GameStatsToken.Read), new[] { typeof(UdpPacket) },
            postfix: Hook(nameof(ReadPostfix)));
        plugin.TryPatch(typeof(Menu), nameof(Menu.GetMyPlayerToken), new[] { typeof(GameStatsToken) },
            postfix: Hook(nameof(GetMyPlayerTokenPostfix)));
    }

    private static MethodInfo Hook(string name) => typeof(StatsExtras).GetMethod(name, Flags)!;

    public static void Keep(IngameStatsTracker.StatsPlayer player)
    {
        try
        {
            var info = player.playerInfo;
            var stats = player.stats;
            if (info == null) return;

            Pending.Add(new GameStatsPlayerToken
            {
                playerPrefabId = info.prefabId,
                playerSteamName = info.steamName,
                playerId = info.playerId,
                hasPerk = info.hasPerk,
                numBanishes = stats?.banishes ?? 0,
                numRevives = stats?.revives ?? 0,
                numStaggers = stats?.staggers ?? 0,
                numDeaths = stats?.deaths ?? 0,
            });
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[fin] statistiques d'un joueur en trop non conservees ({e.GetType().Name}: {e.Message})");
        }
    }

    public static void ResetPending() => Pending.Clear();

    private static void CreatePostfix(GameStatsToken __result)
    {
        if (__result == null || Pending.Count == 0) return;
        if (Extras.Count > 8) Extras.Clear();
        Extras[__result.Pointer] = new List<GameStatsPlayerToken>(Pending);
        Plugin.Logger.LogInfo($"[fin] statistiques : {Pending.Count} joueur(s) en plus ajoute(s) au bilan");
        Pending.Clear();
    }

    private static void WritePostfix(GameStatsToken __instance, UdpPacket packet)
    {
        if (!Extras.TryGetValue(__instance.Pointer, out var extras) || extras.Count == 0) return;

        var start = packet.Position;
        try
        {
            if (!packet.CanWrite(16)) return;
            packet.WriteByte(Marker);
            var countPosition = packet.Position;
            packet.WriteByte(0);

            byte written = 0;
            foreach (var extra in extras)
            {
                if (packet.Position + PlayerBits > BudgetBits || !packet.CanWrite(PlayerBits)) break;
                extra.Write(packet);
                written++;
            }

            var end = packet.Position;
            packet.Position = countPosition;
            packet.WriteByte(written);
            packet.Position = end;

            if (written < extras.Count)
            {
                Plugin.Logger.LogWarning($"[fin] statistiques : {extras.Count - written} joueur(s) en plus non transmis (taille maximale du bilan)");
            }
        }
        catch (Exception e)
        {
            packet.Position = start;
            Plugin.Logger.LogError($"[fin] statistiques en plus non transmises ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void ReadPostfix(GameStatsToken __instance, UdpPacket packet)
    {
        try
        {
            if (!packet.CanRead(16) || packet.ReadByte() != Marker) return;

            var count = packet.ReadByte();
            var list = new List<GameStatsPlayerToken>(count);
            for (var i = 0; i < count && packet.CanRead(8); i++)
            {
                var token = new GameStatsPlayerToken();
                token.Read(packet);
                list.Add(token);
            }

            if (Extras.Count > 8) Extras.Clear();
            Extras[__instance.Pointer] = list;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[fin] statistiques en plus illisibles ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void GetMyPlayerTokenPostfix(Menu __instance, GameStatsToken gameStatsToken, ref GameStatsPlayerToken __result)
    {
        try
        {
            if (__result != null || gameStatsToken == null) return;
            if (!Extras.TryGetValue(gameStatsToken.Pointer, out var extras)) return;

            var me = __instance.GetPlayerId();
            foreach (var extra in extras)
            {
                if (extra.playerId == me)
                {
                    __result = extra;
                    return;
                }
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[fin] statistiques personnelles introuvables ({e.GetType().Name}: {e.Message})");
        }
    }
}
