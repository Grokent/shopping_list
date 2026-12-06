using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Game.UI;
using Game.UI.Windows.Elements.ChoseFacilityElements;
using Game.UI.Windows.Elements.SpaceCraftConstructElements;
using Game.UI.Windows.Windows;
using HarmonyLib;
using Manager;
using ScriptableObjectScripts;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SolarExpanse.ShoppingList
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "jason.solarexpanse.shoppinglist";
        public const string PluginName = "Shopping List";
        public const string PluginVersion = "1.0.0";

        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> Verbose;
        internal static ConfigEntry<float> PanelOpacity;

        private void Awake()
        {
            Log = Logger;

            Enabled = Config.Bind(
                "General", "Enabled", true,
                "Enable Ctrl+click shopping-list shortcuts.");
            Verbose = Config.Bind(
                "Debug", "Verbose", false,
                "Log each added or removed resource cost.");

            PanelOpacity = Config.Bind(
                "Display", "PanelOpacity", 0.28f,
                new ConfigDescription(
                    "Opacity of the shopping-list background (0 = let the game gradient " +
                    "show through, 1 = solid panel).",
                    new AcceptableValueRange<float>(0f, 1f)));

            if (!Enabled.Value)
            {
                Log.LogInfo(PluginName + " loaded but disabled in the config.");
                return;
            }

            try
            {
                ShoppingListRuntime.Ensure();
            }
            catch (Exception e)
            {
                Log.LogError("Failed to create the shopping list runtime: " + e);
            }

            var harmony = new Harmony(PluginGuid);
            var applied = 0;

            var facilityRow = AccessTools.Method(
                typeof(UIRowFacility), "OnPointerDown");
            if (facilityRow != null)
            {
                harmony.Patch(
                    facilityRow,
                    prefix: new HarmonyMethod(
                        typeof(RowPointerPatches),
                        nameof(RowPointerPatches.FacilityPrefix)));
                applied++;
            }
            else
            {
                Log.LogWarning("UIRowFacility.OnPointerDown not found.");
            }

            var spacecraftRow = AccessTools.Method(
                typeof(UISpacecraftConstructRow), "OnPointerDown");
            if (spacecraftRow != null)
            {
                harmony.Patch(
                    spacecraftRow,
                    prefix: new HarmonyMethod(
                        typeof(RowPointerPatches),
                        nameof(RowPointerPatches.SpacecraftPrefix)));
                applied++;
            }
            else
            {
                Log.LogWarning("UISpacecraftConstructRow.OnPointerDown not found.");
            }

            Log.LogInfo(PluginName + " " + PluginVersion + " loaded; " + applied +
                        " click patch(es) applied.");
        }
    }

    internal static class RowPointerPatches
    {
        internal static bool FacilityPrefix(UIRowFacility __instance, PointerEventData data)
        {
            if (!Plugin.Enabled.Value || !IsControlDown() ||
                __instance == null || data == null)
                return true;

            var item = Prices.Facility(__instance);
            return Handle(__instance.Toggle, item, data);
        }

        internal static bool SpacecraftPrefix(
            UISpacecraftConstructRow __instance,
            PointerEventData data)
        {
            if (!Plugin.Enabled.Value || !IsControlDown() ||
                __instance == null || data == null)
                return true;

            var item = Prices.Spacecraft(__instance);
            return Handle(__instance.Toggle, item, data);
        }

        private static bool Handle(
            UnityEngine.UI.Toggle toggle,
            PricedItem item,
            PointerEventData data)
        {
            if (item == null || item.Price == null)
                return true;

            if (data.button == PointerEventData.InputButton.Left)
            {
                ShoppingListRuntime.Ensure().Add(item.Key, item.Price);
                SuppressToggle(toggle);
                return false;
            }

            if (data.button == PointerEventData.InputButton.Right)
            {
                ShoppingListRuntime.Ensure().Remove(item.Key);
                return false;
            }

            return true;
        }

        private static bool IsControlDown()
        {
            return Input.GetKey(KeyCode.LeftControl) ||
                   Input.GetKey(KeyCode.RightControl);
        }

        private static void SuppressToggle(UnityEngine.UI.Toggle toggle)
        {
            if (toggle == null || !toggle.interactable)
                return;

            toggle.interactable = false;
            ShoppingListRuntime.Ensure().StartCoroutine(
                RestoreToggle(toggle));
        }

        private static System.Collections.IEnumerator RestoreToggle(
            UnityEngine.UI.Toggle toggle)
        {
            // Let the pointer-up click pass while the toggle is disabled, so
            // Ctrl+Left adds to the list without also selecting the build row.
            while (Input.GetMouseButton(0))
                yield return null;
            yield return null;

            if (toggle != null)
                toggle.interactable = true;
        }
    }

    internal sealed class PricedItem
    {
        internal string Key;
        internal ResourcePrice Price;
    }

    internal static class Prices
    {
        internal static PricedItem Facility(UIRowFacility row)
        {
            try
            {
                var descriptor = row.curentRowFacilityData != null
                    ? row.curentRowFacilityData.FacilityDescriptor
                    : row.facilityDescriptor;
                if (descriptor == null || descriptor.Price == null)
                    return null;

                var player = MonoBehaviourSingleton<GameManager>.Instance.Player;
                var window = SerializedMonoBehaviourSingleton<UIManager>.Instance
                    .GetWindow<ChoseFacilityWindow>();
                var objectInfo = window != null ? window.ObjectInfoCurrent : null;
                var data = objectInfo != null
                    ? objectInfo.GetObjectInfoData(player)
                    : null;

                var price = descriptor.Price *
                            player.BonusController.GetBonus(
                                EBonus.BuildCost, descriptor, data);
                price.CeilToInt();
                return new PricedItem
                {
                    Key = descriptor.ID,
                    Price = price
                };
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Facility price failed: " + e.Message);
                return null;
            }
        }

        internal static PricedItem Spacecraft(UISpacecraftConstructRow row)
        {
            try
            {
                var data = row.SpacecraftConstructRowData;
                if (data == null || data.Price == null)
                    return null;

                var player = MonoBehaviourSingleton<GameManager>.Instance.Player;
                var price = data.Price *
                            player.BonusController.GetBonus(
                                EBonus.BuildCost, data.ProductionItem);
                price.CeilToInt();
                return new PricedItem
                {
                    Key = data.ProductionItem != null
                        ? data.ProductionItem.ID
                        : null,
                    Price = price
                };
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Spacecraft price failed: " + e.Message);
                return null;
            }
        }
    }
}
