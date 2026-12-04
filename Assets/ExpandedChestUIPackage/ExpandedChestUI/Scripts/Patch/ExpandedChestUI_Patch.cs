using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using ExpandedChestUI.Component;
using HarmonyLib;
using PugMod;
using Object = UnityEngine.Object;

// ReSharper disable once CheckNamespace
namespace ExpandedChestUI.Patch
{
    [HarmonyPatch]
    internal class ExpandedChestUIPatch
    {
        /*  Taken from Minitte's Inventory Size Patch
        https://mod.io/g/corekeeper/m/inventory-size-patch#description
        */
        [HarmonyPatch(typeof(PlayerController), "DetectUndiscoveredObjectsInInventory")]
        [HarmonyPrefix]
        [SuppressMessage("ReSharper", "InconsistentNaming")]
        private static bool DetectUndiscoveredObjectsInInventory_Prefix(InventoryHandler inventoryHandler,
            PlayerController __instance)
        {
            var field = __instance.GetType()
                .GetMembersChecked()
                .FirstOrDefault(info => info.GetNameChecked().Equals("previousInventoryObjects"));
            if (field == null)
                throw new MissingFieldException(__instance.GetType().GetNameChecked(), "previousInventoryObjects");
            var previousInventoryObjects = (List<ContainedObjectsBuffer>)API.Reflection.GetValue(field, __instance);
            //List<ContainedObjectsBuffer> previousInventoryObjects = __instance.GetValue<List<ContainedObjectsBuffer>>("previousInventoryObjects");

            // Resize previousInventoryObjects so InventoryHandler will fit
            // Prevents array index-out-of-bounds error
            if (inventoryHandler.size <= previousInventoryObjects.Count) return true;
            //ExpandedChestUI.Log.LogInfo($"Old Size {previousInventoryObjects.Count} => New Size: {inventoryHandler.size}");
            while (inventoryHandler.size > previousInventoryObjects.Count)
            {
                previousInventoryObjects.Add(default);
            }

            // run the original function;
            return true;
        }

        [HarmonyPatch(typeof(UIManager), nameof(UIManager.Init))]
        [HarmonyPrefix]
        [SuppressMessage("ReSharper", "InconsistentNaming")]
        private static void SetupChestUIOverride(UIManager __instance)
        {
            var uiTransform = __instance.playerInventoryUI.transform.parent;
            var playerInvUI = __instance.playerInventoryUI;
            var chestInventoryUI = __instance.chestInventoryUI;
            var newInventoryUI = ExpandedChestUIMod.ChestUIObject.GetComponent<ExpandedInventoryUI>();
            if (newInventoryUI == null)
            {
                ExpandedChestUIMod.Log.LogError($"{ExpandedChestUIMod.FriendlyName} failed to find ChestUI");
                return;
            }

            newInventoryUI.itemSlotPrefab.icon.sharedMaterial ??= chestInventoryUI.itemSlotPrefab.icon.sharedMaterial;
            if (newInventoryUI == chestInventoryUI) return;

            var instGameObject = Object.Instantiate(newInventoryUI.gameObject, uiTransform);
            newInventoryUI = instGameObject.GetComponent<ExpandedInventoryUI>();

            __instance.chestInventoryUI = newInventoryUI;

            newInventoryUI.bottomUIElements.Add(playerInvUI);
            newInventoryUI.optionalPutAllButton.bottomUIElements.Add(playerInvUI);
            newInventoryUI.optionalTakeAllButton.bottomUIElements.Add(playerInvUI);

            playerInvUI.topUIElements.Add(newInventoryUI.optionalPutAllButton);
            playerInvUI.topUIElements.Add(newInventoryUI.optionalTakeAllButton);
            playerInvUI.topUIElements.Add(newInventoryUI);

            ExpandedChestUIMod.Log.LogInfo($"{ExpandedChestUIMod.FriendlyName} loaded successfully");
        }

        [HarmonyPatch(typeof(PlayerController), "UpdateInventoryStuff")]
        [HarmonyPrefix]
        [SuppressMessage("ReSharper", "InconsistentNaming")]
        private static bool UpdateInventoryStuff_Prefix(PlayerController __instance)
        {
            if (__instance.activeInventoryHandler == null ||
                __instance.activeInventoryHandler == __instance.playerInventoryHandler ||
                __instance.activeInventoryHandler != Manager.ui.chestInventoryUI.GetInventoryHandler()
                )
                return true;
            bool returnToMethod = false;
            if ((__instance.inputModule.PrefersKeyboardAndMouse() &&
                 __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.HOT_BAR_SWAP_MODIFIER) ||
                 !__instance.inputModule.PrefersKeyboardAndMouse() &&
                 __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.QUICK_MOVE_ITEMS)) &&
                __instance.inputModule.WasButtonPressedDownThisFrame(PlayerInput.InputType.QUICK_STACK))
            {
                ((ExpandedInventoryUI)Manager.ui.chestInventoryUI).TakeAll();
            }
            else if ((__instance.inputModule.PrefersKeyboardAndMouse() &&
                      __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.HOT_BAR_SWAP_MODIFIER) ||
                      !__instance.inputModule.PrefersKeyboardAndMouse() &&
                      __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.QUICK_MOVE_ITEMS)) &&
                     __instance.inputModule.WasButtonPressedDownThisFrame(PlayerInput.InputType.SORT))
            {
                ((ExpandedInventoryUI)Manager.ui.chestInventoryUI).PutAll();
            }
            else if ((__instance.inputModule.PrefersKeyboardAndMouse() &&
                      __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.QUICK_MOVE_ITEMS) ||
                      !__instance.inputModule.PrefersKeyboardAndMouse() &&
                      __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.DROP_SELECTED_ITEM)) &&
                     __instance.inputModule.WasButtonPressedDownThisFrame(PlayerInput.InputType.SORT))
            {
                ((ExpandedInventoryUI)Manager.ui.chestInventoryUI).SplitStack();
            }
            else if ((__instance.inputModule.PrefersKeyboardAndMouse() &&
                      __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.QUICK_MOVE_ITEMS) ||
                      !__instance.inputModule.PrefersKeyboardAndMouse() &&
                      __instance.inputModule.IsButtonCurrentlyDown(PlayerInput.InputType.DROP_SELECTED_ITEM)) &&
                     __instance.inputModule.WasButtonPressedDownThisFrame(PlayerInput.InputType.QUICK_STACK))
            {
                ((ExpandedInventoryUI)Manager.ui.chestInventoryUI).QuickStackToInventory();
            }
            else if (__instance.inputModule.WasButtonPressedDownThisFrame(PlayerInput.InputType.QUICK_STACK))
            {
                ((ExpandedInventoryUI)Manager.ui.chestInventoryUI).QuickStack();
            }
            else if (Manager.ui.currentSelectedUIElement != null && Manager.ui.currentSelectedUIElement.GetComponentInParent(typeof(ExpandedInventoryUI)) && __instance.inputModule.WasButtonPressedDownThisFrame(PlayerInput.InputType.SORT))
            {
                ((ExpandedInventoryUI)Manager.ui.chestInventoryUI).Sort();
            }
            else if (__instance.inputModule.WasButtonPressedDownThisFrame(PlayerInput.InputType.SORT))
            {
                ((InventoryUI)Manager.ui.playerInventoryUI).Sort();
            }
            else
            {
                returnToMethod = true;
            }

            return returnToMethod;
        }
    }
}