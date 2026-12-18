using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace StationRefund;

/*
    Gives back an item put into a station that had just filled up.

    For cooking stations (cooking station, iron cooking station, oven), fermenters and fireplaces (campfires,
    hearths, torches, sconces) the player's game checks its own copy of the station, takes the item out of the
    bag and only then sends the request to the game that owns the station:

    - CookingStation.CookItem: GetFreeSlot, RemoveOneItem, RPC_AddItem(itemName, cheated);
    - Fermenter.AddItem: GetStatus() == Empty, RemoveOneItem, RPC_AddItem(nameHash, cheated);
    - Fireplace.Interact / UseItem: fuel below m_maxFuel, RemoveItem, RPC_AddFuel.

    The owner checks again and, when the station is full by then, does nothing: the item is gone. The player's
    copy lags the owner's by a network round trip, so pressing the use key quickly while a station fills, or two
    players filling it at once, loses items. A player never loses anything at a station their own game owns:
    their requests are handled at once.

    The handlers run in whichever game owns the station -- a dedicated server, or a player's game -- so this mod
    works wherever it is installed and that game owns the station; the player who adds the item needs nothing.
    The item is dropped in front of the station. A request names the item but does not prove that anything was
    used up, so an item is given back only if the station could have taken it, the request came from another
    game, the station filled up less than WindowSeconds ago and fewer than MaxPerFill items were given back for
    that filling.

    Valheim Serverside Simulations (MVP.Valheim_Serverside_Simulations) may carry the same fix as
    [Fixes] StationRefund. Where it has patched these handlers and that setting is on, this mod leaves the
    station to it, so an item is never given back twice.
*/
[BepInPlugin(PluginId, PluginName, PluginVersion)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginId = "swiftfingers.valheim.stationrefund";
    public const string PluginName = "StationRefund";
    public const string PluginVersion = "1.0.0";

    internal static ManualLogSource Log = null!;
    internal static ConfigEntry<bool> Enabled = null!;
    internal static ConfigEntry<float> WindowSeconds = null!;
    internal static ConfigEntry<int> MaxPerFill = null!;
    internal static ConfigEntry<bool> ShowRefundMessages = null!;
    private Harmony? _harmony;

    private void Awake()
    {
        Log = Logger;
        Enabled = Config.Bind("General", "Enabled", true,
            "Give back an item put into a cooking station, oven, fermenter or fireplace that had just filled up, when this game owns the station.");
        WindowSeconds = Config.Bind("General", "WindowSeconds", 5f,
            new ConfigDescription("How long after a station fills up a late item is still given back.", new AcceptableValueRange<float>(0.5f, 30f)));
        MaxPerFill = Config.Bind("General", "MaxPerFill", 5,
            new ConfigDescription("The most items given back for one station each time it fills up.", new AcceptableValueRange<int>(1, 50)));
        ShowRefundMessages = Config.Bind("Debug", "ShowRefundMessages", false,
            "Show a top-left message only to the player whose item this game drops in front of a full station.");
        _harmony = Harmony.CreateAndPatchAll(typeof(Patches), PluginId);
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    private void OnDestroy() => _harmony?.UnpatchSelf();
}

internal static class Deconflict
{
    private const string ServersideFeature = "Valheim_Serverside.Features.StationRefund";
    private static readonly Dictionary<MethodBase, bool> s_patched = new();
    private static ConfigEntry<bool>? s_setting;
    private static bool s_settingLooked;

    // True when Valheim Serverside Simulations gives the item back for this handler itself.
    public static bool ServersideHandles(MethodBase handler)
    {
        if (!s_patched.TryGetValue(handler, out bool patched))
        {
            var all = Harmony.GetPatchInfo(handler);
            patched = all != null && all.Prefixes.Any(p => p.PatchMethod.DeclaringType?.FullName?.StartsWith(ServersideFeature, StringComparison.Ordinal) == true);
            s_patched[handler] = patched;
            if (patched)
            {
                Plugin.Log.LogInfo($"Valheim Serverside Simulations has its own StationRefund on {handler.DeclaringType?.Name}.{handler.Name}; it is left to that while its setting is on.");
            }
        }
        if (!patched)
        {
            return false;
        }
        if (!s_settingLooked)
        {
            s_settingLooked = true;
            Type? cfg = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("PluginConfiguration.Configuration", false))
                .FirstOrDefault(t => t != null);
            s_setting = cfg?.GetField("fixStationRefund", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as ConfigEntry<bool>;
        }
        // Patched but the setting cannot be read: assume it is on rather than risk giving back twice.
        return s_setting == null || s_setting.Value;
    }
}

internal static class Patches
{
    private sealed class Fill
    {
        public float Time;
        public int Refunds;
    }

    // When each station (by its ZDO) last filled up in this game, and how much has been given back since.
    private static readonly Dictionary<ZDOID, Fill> s_filled = new();

    private static readonly MethodBase CookAdd = AccessTools.Method(typeof(CookingStation), "RPC_AddItem");
    private static readonly MethodBase FermAdd = AccessTools.Method(typeof(Fermenter), "RPC_AddItem");
    private static readonly MethodBase FireAdd = AccessTools.Method(typeof(Fireplace), "RPC_AddFuel");

    private static bool Active(ZNetView nview, long sender, MethodBase handler)
    {
        return Plugin.Enabled.Value && ZNet.instance && nview && nview.IsValid() && nview.IsOwner()
            && sender != 0L && sender != ZDOMan.GetSessionID() && !Deconflict.ServersideHandles(handler);
    }

    private static void Filled(ZNetView nview)
    {
        float now = Time.time;
        if (s_filled.Count > 512)
        {
            foreach (ZDOID id in s_filled.Where(e => now - e.Value.Time > Plugin.WindowSeconds.Value).Select(e => e.Key).ToList())
            {
                s_filled.Remove(id);
            }
        }
        s_filled[nview.GetZDO().m_uid] = new Fill { Time = now };
    }

    private static bool MayRefund(ZNetView nview)
    {
        if (!s_filled.TryGetValue(nview.GetZDO().m_uid, out Fill fill)
            || Time.time - fill.Time > Plugin.WindowSeconds.Value || fill.Refunds >= Plugin.MaxPerFill.Value)
        {
            return false;
        }
        fill.Refunds++;
        return true;
    }

    private static void Drop(Component station, long sender, GameObject prefab, bool cheated, Vector3 position, Vector3 forward, float force)
    {
        GameObject go = UnityEngine.Object.Instantiate(prefab, position, Quaternion.Euler(0f, UnityEngine.Random.Range(0, 360), 0f));
        ItemDrop drop = go.GetComponent<ItemDrop>();
        if (drop)
        {
            ItemDrop.OnCreateNew(drop, cheated);
        }
        Rigidbody body = go.GetComponent<Rigidbody>();
        if (body)
        {
            body.linearVelocity = forward * force;
        }
        Plugin.Log.LogInfo($"{prefab.name} from {sender} found {Utils.GetPrefabName(station.gameObject)} at {station.transform.position} full; dropped it in front of it.");
        if (Plugin.ShowRefundMessages.Value && sender != ZRoutedRpc.Everybody)
        {
            string stationName = station switch
            {
                CookingStation cooker => cooker.m_name,
                Fermenter fermenter => fermenter.m_name,
                Fireplace fire => fire.m_name,
                _ => Utils.GetPrefabName(station.gameObject)
            };
            // Leave localization keys intact for the recipient's MessageHud.
            string itemName = drop ? drop.m_itemData.m_shared.m_name : prefab.name;
            string text = $"StationRefund saved {itemName} from the {stationName}";
            const MessageHud.MessageType type = MessageHud.MessageType.TopLeft;
            if (sender == ZDOMan.GetSessionID())
            {
                if (MessageHud.instance)
                {
                    MessageHud.instance.ShowMessage(type, text);
                }
            }
            else
            {
                ZRoutedRpc.instance?.InvokeRoutedRPC(sender, "ShowMessage", (int)type, text);
            }
        }
    }

    // Where the player is. A dedicated server knows each connection's reference position; a player's game hosting
    // or owning the station finds the sender's character in the player list.
    private static Vector3 UserPoint(long sender, Component station)
    {
        ZNetPeer peer = ZNet.instance.GetPeer(sender);
        if (peer != null)
        {
            return peer.GetRefPos();
        }
        foreach (ZNet.PlayerInfo player in ZNet.instance.GetPlayerList())
        {
            if (player.m_characterID.UserID == sender && player.m_publicPosition)
            {
                return player.m_position;
            }
        }
        foreach (Player player in Player.GetAllPlayers())
        {
            if (player && player.GetZDOID().UserID == sender)
            {
                return player.transform.position;
            }
        }
        return station.transform.position + station.transform.forward;
    }

    private static Vector3 Towards(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
    }

    private static void Warn(Exception e) => Plugin.Log.LogWarning(e);

    [HarmonyPatch(typeof(CookingStation), "RPC_AddItem")]
    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static void CookPrefix(CookingStation __instance, long sender, string itemName, object[] __args, out bool __state)
    {
        __state = false;
        try
        {
            if (!Active(__instance.m_nview, sender, CookAdd) || string.IsNullOrEmpty(itemName) || !__instance.IsItemAllowed(itemName))
            {
                return;
            }
            if (__instance.GetFreeSlot() != -1)
            {
                __state = true;
                return;
            }
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(itemName) : null!;
            if (!prefab || __instance.m_slots == null || __instance.m_slots.Length == 0 || !MayRefund(__instance.m_nview))
            {
                return;
            }
            // Where SpawnItem puts the cooked food of the last slot.
            Vector3 position;
            Vector3 forward;
            if (__instance.m_spawnPoint)
            {
                position = __instance.m_spawnPoint.position;
                forward = __instance.m_spawnPoint.forward;
            }
            else
            {
                Vector3 slot = __instance.m_slots[__instance.m_slots.Length - 1].position;
                forward = Towards(slot, UserPoint(sender, __instance));
                position = slot + forward * 0.5f;
            }
            bool cheated = __args.Length > 2 && __args[2] is bool b && b;
            Drop(__instance, sender, prefab, cheated, position, forward, __instance.m_spawnForce);
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    [HarmonyPatch(typeof(CookingStation), "RPC_AddItem")]
    [HarmonyPostfix]
    private static void CookPostfix(CookingStation __instance, bool __state)
    {
        try
        {
            if (__state && __instance.GetFreeSlot() == -1)
            {
                Filled(__instance.m_nview);
            }
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    [HarmonyPatch(typeof(Fermenter), "RPC_AddItem")]
    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static void FermPrefix(Fermenter __instance, long sender, int nameHash, object[] __args, out bool __state)
    {
        __state = false;
        try
        {
            if (!Active(__instance.m_nview, sender, FermAdd) || !__instance.IsItemAllowed(nameHash))
            {
                return;
            }
            if (__instance.GetStatus() == Fermenter.Status.Empty)
            {
                __state = true;
                return;
            }
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(nameHash) : null!;
            if (!prefab || !MayRefund(__instance.m_nview))
            {
                return;
            }
            Transform output = __instance.m_outputPoint ? __instance.m_outputPoint : __instance.transform;
            Vector3 forward = Towards(output.position, UserPoint(sender, __instance));
            bool cheated = __args.Length > 2 && __args[2] is bool b && b;
            Drop(__instance, sender, prefab, cheated, output.position + forward * 0.3f, forward, 1f);
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    [HarmonyPatch(typeof(Fermenter), "RPC_AddItem")]
    [HarmonyPostfix]
    private static void FermPostfix(Fermenter __instance, bool __state)
    {
        try
        {
            if (__state && __instance.GetStatus() != Fermenter.Status.Empty)
            {
                Filled(__instance.m_nview);
            }
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    private static bool Full(Fireplace fire) =>
        Mathf.CeilToInt(fire.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel)) >= fire.m_maxFuel;

    [HarmonyPatch(typeof(Fireplace), "RPC_AddFuel")]
    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static void FirePrefix(Fireplace __instance, long sender, out bool __state)
    {
        __state = false;
        try
        {
            if (!Active(__instance.m_nview, sender, FireAdd) || !__instance.m_canRefill || __instance.m_infiniteFuel || !__instance.m_fuelItem)
            {
                return;
            }
            if (!Full(__instance))
            {
                __state = true;
                return;
            }
            if (!MayRefund(__instance.m_nview))
            {
                return;
            }
            Vector3 forward = Towards(__instance.transform.position, UserPoint(sender, __instance));
            Drop(__instance, sender, __instance.m_fuelItem.gameObject, false, __instance.transform.position + forward + Vector3.up * 0.5f, forward, 1f);
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    [HarmonyPatch(typeof(Fireplace), "RPC_AddFuel")]
    [HarmonyPostfix]
    private static void FirePostfix(Fireplace __instance, bool __state)
    {
        try
        {
            if (__state && Full(__instance))
            {
                Filled(__instance.m_nview);
            }
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }
}
