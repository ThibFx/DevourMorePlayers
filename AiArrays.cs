using System;
using System.Collections.Generic;
using System.Reflection;
using BehaviorDesigner.Runtime.Tasks.Movement;
using BehaviorDesigner.Runtime.Tasks.Unity.UnityGameObject;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace DevourMorePlayers;

internal static class AiArrays
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const int VanillaSize = ModConfig.VanillaMaxPlayers;
    private const int TargetSize = ModConfig.MaxPlayersCeiling;

    private static readonly HashSet<string> Reported = new();

    private static readonly Dictionary<string, Type> Tasks = new()
    {
        [nameof(PlayerFlashlightOnMe)] = typeof(PlayerFlashlightOnMe),
        [nameof(PlayerTouchingMe)] = typeof(PlayerTouchingMe),
        [nameof(CanSeePlayer)] = typeof(CanSeePlayer),
        [nameof(CanHearPlayer)] = typeof(CanHearPlayer),
        [nameof(CanHearOtherPlayer)] = typeof(CanHearOtherPlayer),
    };

    public static void Install(Plugin plugin)
    {
        var onAwake = typeof(AiArrays).GetMethod(nameof(OnAwakePostfix), Flags)!;
        var onUpdate = typeof(AiArrays).GetMethod(nameof(OnUpdatePrefix), Flags)!;
        foreach (var task in Tasks.Values)
        {
            plugin.TryPatch(task, "OnAwake", Type.EmptyTypes, postfix: onAwake);
            plugin.TryPatch(task, "OnUpdate", Type.EmptyTypes, prefix: onUpdate);
        }
    }

    private static readonly HashSet<IntPtr> Done = new();

    private static void OnAwakePostfix(Il2CppSystem.Object __instance) => Handle(__instance, "OnAwake");

    private static void OnUpdatePrefix(Il2CppSystem.Object __instance) => Handle(__instance, "OnUpdate");

    private static void Handle(Il2CppSystem.Object instance, string from)
    {
        try
        {
            if (instance == null || !Done.Add(instance.Pointer)) return;

            var name = instance.GetIl2CppType().Name;
            if (!Tasks.TryGetValue(name, out var type)) return;
            var typed = Activator.CreateInstance(type, instance.Pointer)!;

            var grown = Grow(typed, out var arrays);
            if (Reported.Add(name))
            {
                Plugin.Logger.LogInfo($"[ia] {name} ({from}) : {arrays} tableau(x) trouve(s), {grown} agrandi(s) de {VanillaSize} a {TargetSize}");
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[ia] tableaux non agrandis ({e.GetType().Name}: {e.Message})");
        }
    }

    public static void Reset()
    {
        Done.Clear();
        Reported.Clear();
    }

    private static int Grow(object instance, out int arrays)
    {
        var count = 0;
        arrays = 0;
        foreach (var property in instance.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            var type = property.PropertyType;
            if (!property.CanRead || !property.CanWrite || !type.IsGenericType) continue;

            var definition = type.GetGenericTypeDefinition();
            if (definition != typeof(Il2CppReferenceArray<>) && definition != typeof(Il2CppStructArray<>)) continue;

            var old = property.GetValue(instance);
            if (old == null) continue;
            arrays++;

            var length = type.GetProperty("Length")!;
            if ((int)length.GetValue(old)! != VanillaSize) continue;

            var bigger = Activator.CreateInstance(type, (long)TargetSize)!;
            var item = type.GetProperty("Item")!;
            for (var i = 0; i < VanillaSize; i++)
            {
                var index = new object[] { i };
                item.SetValue(bigger, item.GetValue(old, index), index);
            }

            property.SetValue(instance, bigger);
            count++;
        }

        return count;
    }
}
