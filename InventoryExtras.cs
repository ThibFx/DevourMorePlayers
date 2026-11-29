using System;
using System.Collections.Generic;
using System.Reflection;
using Horror;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Steamworks;
using UnityEngine;

namespace DevourMorePlayers;

internal static class InventoryExtras
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const float Timeout = 20f;
    private const int MaxItems = 1024;

    private sealed class Check
    {
        public uint Connection;
        public SteamInventoryResult_t Handle;
        public CSteamID Owner;
        public float Started;
    }

    private static readonly List<Check> Running = new();
    private static readonly Dictionary<uint, HashSet<int>> Owned = new();

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(Menu), nameof(Menu.ValidateSerializedResult), null, prefix: Hook(nameof(ValidatePrefix)));
        plugin.TryPatch(typeof(SteamInventoryValidator), nameof(SteamInventoryValidator.PlayerHasItem), null, prefix: Hook(nameof(HasItemPrefix)));
        plugin.TryPatch(typeof(SteamInventoryValidator), nameof(SteamInventoryValidator.IsPlayerPending), null, prefix: Hook(nameof(PendingPrefix)));
        plugin.TryPatch(typeof(SteamInventoryValidator), nameof(SteamInventoryValidator.Disconnected), null, prefix: Hook(nameof(DisconnectedPrefix)));
    }

    private static MethodInfo Hook(string name) => typeof(InventoryExtras).GetMethod(name, Flags)!;

    private static SteamInventoryValidator? _validator;

    private static bool WithoutSlot(SteamInventoryValidator validator, uint connection)
    {
        try { return validator.GetPlayerIndex(connection) < 0; }
        catch (Exception) { return false; }
    }

    private static void ValidatePrefix(uint connectionId, bool containsResult, Il2CppStructArray<byte> serializedResult)
    {
        try
        {
            if (_validator == null) _validator = UnityEngine.Object.FindObjectOfType<SteamInventoryValidator>();
            if (_validator == null || !WithoutSlot(_validator, connectionId)) return;

            Owned.Remove(connectionId);
            Running.RemoveAll(c => c.Connection == connectionId);

            if (!containsResult || serializedResult == null || serializedResult.Length == 0)
            {
                Owned[connectionId] = new HashSet<int>();
                return;
            }

            var owner = SessionHelpers.singleton.GetClientSession(connectionId).steamId;
            var handle = new SteamInventoryResult_t();
            if (!SteamInventory.DeserializeResult(out handle, serializedResult, (uint)serializedResult.Length, false))
            {
                Owned[connectionId] = new HashSet<int>();
                return;
            }

            Running.Add(new Check { Connection = connectionId, Handle = handle, Owner = owner, Started = Time.unscaledTime });
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[inventaire] verification non lancee ({e.GetType().Name}: {e.Message})");
        }
    }

    public static void Tick()
    {
        for (var i = Running.Count - 1; i >= 0; i--)
        {
            var check = Running[i];
            try
            {
                var status = SteamInventory.GetResultStatus(check.Handle);
                if (status == EResult.k_EResultPending && Time.unscaledTime - check.Started < Timeout) continue;

                var items = new HashSet<int>();
                if (status == EResult.k_EResultOK && SteamInventory.CheckResultSteamID(check.Handle, check.Owner))
                {
                    var buffer = new Il2CppStructArray<SteamItemDetails_t>(MaxItems);
                    var size = (uint)MaxItems;
                    if (SteamInventory.GetResultItems(check.Handle, buffer, ref size))
                    {
                        for (var k = 0; k < size && k < MaxItems; k++) items.Add(buffer[k].m_iDefinition.m_SteamItemDef);
                    }
                }

                Owned[check.Connection] = items;
                Plugin.Logger.LogInfo($"[inventaire] joueur sans place verifie par Steam : {items.Count} objet(s)");
            }
            catch (Exception e)
            {
                Owned[check.Connection] = new HashSet<int>();
                Plugin.Logger.LogError($"[inventaire] verification interrompue ({e.GetType().Name}: {e.Message})");
            }

            try { SteamInventory.DestroyResult(check.Handle); }
            catch (Exception) { }
            Running.RemoveAt(i);
        }
    }

    private static bool HasItemPrefix(SteamInventoryValidator __instance, uint connectionId, int steamItemDefID, ref bool __result)
    {
        if (!WithoutSlot(__instance, connectionId)) return true;
        __result = Owned.TryGetValue(connectionId, out var items) && items.Contains(steamItemDefID);
        return false;
    }

    private static bool PendingPrefix(SteamInventoryValidator __instance, uint connectionId, ref bool __result)
    {
        if (!WithoutSlot(__instance, connectionId)) return true;
        __result = Running.Exists(c => c.Connection == connectionId);
        return false;
    }

    private static void DisconnectedPrefix(uint connectionId)
    {
        Owned.Remove(connectionId);
    }
}
