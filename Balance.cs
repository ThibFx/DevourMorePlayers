using System;
using System.Reflection;
using BehaviorDesigner.Runtime.Tasks;
using Photon.Bolt;

namespace DevourMorePlayers;

internal static class Balance
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;

    private const float DemonsPerExtraPlayer = 0.15f;

    private const float EnragePerExtraPlayer = 0.10f;

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(Survival), nameof(Survival.Awake), Type.EmptyTypes,
            postfix: typeof(Balance).GetMethod(nameof(SurvivalAwakePostfix), Flags));
        plugin.TryPatch(typeof(EnrageWait), nameof(EnrageWait.OnStart), Type.EmptyTypes,
            postfix: typeof(Balance).GetMethod(nameof(EnragePostfix), Flags));
    }

    private static float Extra
    {
        get
        {
            if (!BoltNetwork.IsServer) return 0f;
            var extra = LimitPatches.ConnectedPlayers - ModConfig.VanillaMaxPlayers;
            return extra <= 0 ? 0f : extra * Plugin.Settings.DifficultyScale.Value;
        }
    }

    private static void SurvivalAwakePostfix(Survival __instance)
    {
        try
        {
            var extra = Extra;
            if (extra <= 0f) return;

            var factor = 1f + DemonsPerExtraPlayer * extra;
            Scale(__instance.m_DemonSpawnCounts, factor);
            Scale(__instance.m_EasyDemonSpawnCounts, factor);
            Plugin.Logger.LogInfo($"[equilibrage] {LimitPatches.ConnectedPlayers} joueurs : demons x{factor:0.##}");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[equilibrage] nombre de demons non ajuste ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void Scale(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>? counts, float factor)
    {
        if (counts == null) return;
        for (var i = 0; i < counts.Length; i++)
        {
            if (counts[i] > 0) counts[i] = (int)MathF.Round(counts[i] * factor);
        }
    }

    private static void EnragePostfix(EnrageWait __instance)
    {
        try
        {
            var extra = Extra;
            if (extra <= 0f) return;
            __instance.waitDuration /= 1f + EnragePerExtraPlayer * extra;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[equilibrage] attente de la rage non ajustee ({e.GetType().Name}: {e.Message})");
        }
    }
}
