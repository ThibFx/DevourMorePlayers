using System;
using System.Collections.Generic;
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

        var hide = Hook(nameof(HideExtrasPrefix));
        var restore = Hook(nameof(RestoreExtrasFinalizer));
        plugin.TryPatch(typeof(Survival), nameof(Survival.PlayWinEnding), null, prefix: hide, finalizer: restore);
        plugin.TryPatch(typeof(WinEndingController), nameof(WinEndingController.SetupPlayerPrefabs), Type.EmptyTypes, prefix: hide, finalizer: restore);
        plugin.TryPatch(typeof(AsylumWinEndingController), nameof(AsylumWinEndingController.SetupPlayerPrefabs), Type.EmptyTypes, prefix: hide, finalizer: restore);
        plugin.TryPatch(typeof(Survival._InstantiateCutscenePlayers_d__239), "MoveNext", Type.EmptyTypes,
            prefix: Hook(nameof(CutscenePrefix)), finalizer: restore);

        plugin.TryPatch(typeof(AsylumMorgueEndingController), nameof(AsylumMorgueEndingController.Start), Type.EmptyTypes,
            prefix: hide, postfix: Hook(nameof(MorguePostfix)), finalizer: restore);

        plugin.TryPatch(typeof(BehaviorDesigner.Runtime.Tasks.EnrageWait), nameof(BehaviorDesigner.Runtime.Tasks.EnrageWait.OnStart), Type.EmptyTypes,
            prefix: Hook(nameof(EnragePrefix)));

        plugin.TryPatch(typeof(SurvivalCarnivalAltarController), nameof(SurvivalCarnivalAltarController.GetPurgatorySpawnPoint), null,
            finalizer: Hook(nameof(PurgatoryFinalizer)));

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
            StatsExtras.ResetPending();
            while (stats.Count > StatsSlots)
            {
                StatsExtras.Keep(stats[stats.Count - 1]);
                stats.RemoveAt(stats.Count - 1);
            }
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

    private const string PlayerTag = "Player";
    private static readonly List<GameObject> Hidden = new();
    private static int _hideDepth;

    private static void HideExtrasPrefix(MethodBase __originalMethod, ref bool __state)
    {
        __state = true;
        if (_hideDepth++ > 0) return;
        HideExtras(__originalMethod.DeclaringType?.Name + "." + __originalMethod.Name);
    }

    private static void CutscenePrefix(Survival._InstantiateCutscenePlayers_d__239 __instance, ref bool __state)
    {
        __state = false;
        try
        {
            if (__instance.__1__state != 0) return;
        }
        catch (Exception)
        {
            return;
        }

        __state = true;
        if (_hideDepth++ > 0) return;
        HideExtras("cinematique");
    }

    private static void RestoreExtrasFinalizer(MethodBase __originalMethod, Exception? __exception, bool __state)
    {
        if (__state && --_hideDepth <= 0)
        {
            _hideDepth = 0;
            foreach (var player in Hidden)
            {
                try { if (player != null) player.tag = PlayerTag; }
                catch (Exception) { }
            }
            Hidden.Clear();
        }

        if (__exception != null)
        {
            Plugin.Logger.LogError($"[fin] {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name} interrompu ({__exception.GetType().Name}: {__exception.Message})");
        }
    }

    private static void HideExtras(string where)
    {
        try
        {
            var players = GameObject.FindGameObjectsWithTag(PlayerTag);
            if (players == null || players.Length <= ModConfig.VanillaMaxPlayers) return;

            var kept = new List<GameObject>();
            foreach (var player in players)
            {
                var entity = player.GetComponent<Photon.Bolt.BoltEntity>();
                if (entity != null && entity.IsAttached && entity.HasControl) kept.Add(player);
            }

            foreach (var player in players)
            {
                if (kept.Contains(player)) continue;
                if (kept.Count < ModConfig.VanillaMaxPlayers) { kept.Add(player); continue; }

                player.tag = "Untagged";
                Hidden.Add(player);
            }

            Plugin.Logger.LogInfo($"[fin] {where} : {players.Length} joueurs, {kept.Count} montres (limite du jeu)");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[fin] {where} : joueurs non limites ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void MorguePostfix(AsylumMorgueEndingController __instance)
    {
        try
        {
            var positions = __instance.m_playerPositions;
            if (positions != null && __instance.numPlayers > positions.Length) __instance.numPlayers = positions.Length;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[fin] morgue : nombre de joueurs non borne ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void EnragePrefix(BehaviorDesigner.Runtime.Tasks.EnrageWait __instance)
    {
        try
        {
            if (__instance.numPlayers > ModConfig.VanillaMaxPlayers) __instance.numPlayers = ModConfig.VanillaMaxPlayers;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[ia] rage : nombre de joueurs non borne ({e.GetType().Name}: {e.Message})");
        }
    }

    private static Exception? PurgatoryFinalizer(SurvivalCarnivalAltarController __instance, Exception? __exception, ref Transform __result)
    {
        if (__exception == null) return null;
        try
        {
            var points = __instance.PurgatorySpawnPoints;
            if (points != null && points.Length > 0)
            {
                __result = points[UnityEngine.Random.Range(0, points.Length)];
                Plugin.Logger.LogInfo("[carnaval] purgatoire : point de reserve attribue a un joueur au-dela du quatrieme");
                return null;
            }
        }
        catch (Exception)
        {
        }

        return __exception;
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
