using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace DevourMorePlayers;

[BepInPlugin(Guid, Name, Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "devour.moreplayers";
    public const string Name = "DevourMorePlayers";
    public const string Version = "0.8.0";

    internal static ManualLogSource Logger = null!;
    internal static ModConfig Settings = null!;

    private Harmony _harmony = null!;

    public override void Load()
    {
        Logger = Log;
        Settings = new ModConfig(Config);
        _harmony = new Harmony(Guid);

        var requested = Settings.MaxPlayers.Value;
        Log.LogInfo($"{Name} {Version} : MaxPlayers demande = {requested}, retenu = {ModConfig.ClampMaxPlayers(requested)}");

        var pluginPath = typeof(Plugin).Assembly.Location;
        Updater.CleanUp(pluginPath, Log.LogInfo);
        if (Settings.AutoUpdate.Value)
        {
            Updater.Start(pluginPath, new Version(Version), Log.LogInfo);
        }

        LimitPatches.Install(this);
        ExtraPlayers.Install(this);
        HostSlider.Install(this);
        AiArrays.Install(this);
        GameFixes.Install(this);
        Roster.Install(this);
        Balance.Install(this);
        StatsExtras.Install(this);
        InventoryExtras.Install(this);
        VersionCheck.Install(this);
        Spectator.Install(this);

        if (Settings.Diagnostics.Value)
        {
            Diagnostics.Install(this);
        }
    }

    internal void TryPatch(Type target, string method, Type[]? parameters, MethodInfo? prefix = null, MethodInfo? postfix = null, MethodInfo? finalizer = null)
    {
        var label = $"{target.Name}.{method}";
        try
        {
            var original = AccessTools.Method(target, method, parameters);
            if (original == null)
            {
                Log.LogWarning($"[patch] {label} : methode introuvable");
                return;
            }

            _harmony.Patch(
                original,
                prefix: prefix == null ? null : new HarmonyMethod(prefix),
                postfix: postfix == null ? null : new HarmonyMethod(postfix),
                finalizer: finalizer == null ? null : new HarmonyMethod(finalizer));
            Log.LogInfo($"[patch] {label} : ok");
        }
        catch (Exception e)
        {
            Log.LogError($"[patch] {label} : echec ({e.GetType().Name}: {e.Message})");
        }
    }
}
