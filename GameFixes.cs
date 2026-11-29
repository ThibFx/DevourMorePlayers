using System;
using System.Reflection;
using UnityEngine;

namespace DevourMorePlayers;

internal static class GameFixes
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const int StatsSlots = ModConfig.VanillaMaxPlayers;

    private static bool _buildingStats;

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(IngameStatsTracker), nameof(IngameStatsTracker.CreateGameStatsToken), Type.EmptyTypes,
            prefix: Hook(nameof(CreateStatsPrefix)), finalizer: Hook(nameof(CreateStatsFinalizer)));
        plugin.TryPatch(typeof(IngameStatsTracker), nameof(IngameStatsTracker.TryAddPlayer), new[] { typeof(Photon.Bolt.BoltEntity) },
            prefix: Hook(nameof(TryAddPlayerPrefix)));

        plugin.TryPatch(typeof(ClockController), nameof(ClockController.OnAnnaIntroEnd), Type.EmptyTypes,
            postfix: Hook(nameof(ClampClockPlayers)));
        plugin.TryPatch(typeof(ClockController), nameof(ClockController.EnrageEnd), new[] { typeof(GameObject) },
            prefix: Hook(nameof(ClampClockPlayers)));
    }

    private static MethodInfo Hook(string name) => typeof(GameFixes).GetMethod(name, Flags)!;

    private static void CreateStatsPrefix(IngameStatsTracker __instance)
    {
        _buildingStats = true;
        try
        {
            var stats = __instance.playerStats;
            if (stats == null) return;

            var before = stats.Count;
            while (stats.Count > StatsSlots) stats.RemoveAt(stats.Count - 1);
            if (before > StatsSlots)
            {
                Plugin.Logger.LogInfo($"[fin] statistiques : {before} joueurs suivis, {StatsSlots} transmis (limite du jeu)");
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[fin] statistiques non limitees ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void CreateStatsFinalizer(Exception __exception)
    {
        _buildingStats = false;
        if (__exception != null)
        {
            Plugin.Logger.LogError($"[fin] CreateGameStatsToken a echoue ({__exception.GetType().Name}: {__exception.Message})");
        }
    }

    private static bool TryAddPlayerPrefix(IngameStatsTracker __instance, ref int __result)
    {
        if (!_buildingStats) return true;
        try
        {
            var stats = __instance.playerStats;
            if (stats == null || stats.Count < StatsSlots) return true;
        }
        catch (Exception)
        {
            return true;
        }

        __result = -1;
        return false;
    }

    private static void ClampClockPlayers(ClockController __instance)
    {
        try
        {
            var multipliers = __instance.annaEnrageWaitMultipliers;
            if (multipliers == null || multipliers.Count == 0) return;
            if (__instance.numPlayers > multipliers.Count) __instance.numPlayers = multipliers.Count;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[horloge] nombre de joueurs non borne ({e.GetType().Name}: {e.Message})");
        }
    }
}
