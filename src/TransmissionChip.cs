using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BepInEx.Logging;
using EVP;
using HarmonyLib;
using SpaceCraft;
using UnityEngine;

internal static class TransmissionChip
{
    private const string TemplateId = "VehicleSpeed1";
    private const string RoverId = "VehicleTruck";
    private const int IconSide = 128;
    private const int IconBytes = IconSide * IconSide * 4;
    private static readonly DataConfig.EquipableType TransmissionType = (DataConfig.EquipableType)TransmissionPolicy.EquipmentTypeId;
    private static readonly ConditionalWeakTable<VehicleController, EquipmentBinding> Equipment = new();
    private static ManualLogSource log;
    private static GroupDataItem liveDefinition;
    private static Task<byte[]> iconLoad;
    private static Texture2D iconTexture;
    private static Sprite icon;
    private static bool registered;
    private static int registrations, registrationIssues, equipmentLinks, equipmentUpdates;

    private sealed class EquipmentBinding
    {
        internal VehicleEquipment Component;
        internal Inventory Inventory;
        internal TransmissionPolicy.Equipment Fitted;
    }

    internal static void Initialize(ManualLogSource logger)
    {
        log = logger;
        iconLoad = Task.Run(ReadIcon);
    }

    private static byte[] ReadIcon()
    {
        using var stream = typeof(TransmissionChip).Assembly.GetManifestResourceStream("RoverChip");
        if (stream == null || stream.Length != IconBytes)
            throw new InvalidOperationException("Rover chip icon resource is missing or has the wrong size.");
        var pixels = new byte[IconBytes];
        for (int offset = 0; offset < pixels.Length;)
        {
            int count = stream.Read(pixels, offset, pixels.Length - offset);
            if (count == 0) throw new InvalidOperationException("Rover chip icon resource ended early.");
            offset += count;
        }
        return pixels;
    }

    internal static void UpdateIcon()
    {
        if (iconLoad == null || !iconLoad.IsCompleted) return;
        var result = iconLoad;
        iconLoad = null;
        try
        {
            iconTexture = new Texture2D(IconSide, IconSide, TextureFormat.RGBA32, false);
            iconTexture.wrapMode = TextureWrapMode.Clamp;
            iconTexture.LoadRawTextureData(result.GetAwaiter().GetResult());
            iconTexture.Apply(false, true);
            icon = Sprite.Create(iconTexture, new Rect(0, 0, IconSide, IconSide), new Vector2(0.5f, 0.5f));
            if (!icon) throw new InvalidOperationException("Rover chip icon sprite could not be created.");
            log?.LogInfo("Rover transmission chip icon ready.");
        }
        catch (Exception error)
        {
            if (iconTexture) UnityEngine.Object.Destroy(iconTexture);
            iconTexture = null;
            log?.LogWarning("Rover chip uses the native equipment icon. " + error.Message);
        }
    }

    internal static TransmissionPolicy.Equipment Fitted(VehicleController vehicle)
    {
        return registered && vehicle && Equipment.TryGetValue(vehicle, out var entry) && entry.Component
            ? entry.Fitted : TransmissionPolicy.Equipment.None;
    }

    private static void RefreshEquipment(VehicleEquipment component, Inventory inventory, bool initial)
    {
        if (!component) return;
        var vehicle = component.GetComponentInParent<VehicleController>(true);
        if (!vehicle) return;
        if (inventory == null)
        {
            Equipment.Remove(vehicle);
            return;
        }
        if (!Equipment.TryGetValue(vehicle, out var entry))
        {
            entry = new EquipmentBinding();
            Equipment.Add(vehicle, entry);
        }
        if (initial || entry.Component != component || !ReferenceEquals(entry.Inventory, inventory))
        {
            entry.Component = component;
            entry.Inventory = inventory;
            equipmentLinks++;
        }
        var fitted = TransmissionPolicy.Equipment.None;
        foreach (var item in inventory.GetInsideWorldObjects())
        {
            fitted |= TransmissionPolicy.Classify(item?.GetGroup()?.GetId());
            if (fitted == TransmissionPolicy.Equipment.Ready) break;
        }
        if (fitted == entry.Fitted) return;
        entry.Fitted = fitted;
        equipmentUpdates++;
        log?.LogInfo($"Rover transmission equipment={fitted} links={equipmentLinks} changes={equipmentUpdates}");
    }

    [HarmonyPatch(typeof(VehicleEquipment), "CheckInventory")]
    private static class ObserveEquipment
    {
        private static void Postfix(VehicleEquipment __instance, Inventory ____equipment)
        {
            RefreshEquipment(__instance, ____equipment, true);
        }
    }

    [HarmonyPatch(typeof(VehicleEquipment), "OnInventoryModified", new[] { typeof(WorldObject), typeof(bool), typeof(bool) })]
    private static class ObserveChipChanges
    {
        private static void Postfix(VehicleEquipment __instance, Inventory ____equipment, WorldObject __0, bool __2)
        {
            if (!__2 && TransmissionPolicy.Classify(__0?.GetGroup()?.GetId()) != TransmissionPolicy.Equipment.None)
                RefreshEquipment(__instance, ____equipment, false);
        }
    }

    [HarmonyPatch(typeof(VehicleEquipment), "OnDestroy")]
    private static class ForgetEquipment
    {
        private static void Postfix(VehicleEquipment __instance)
        {
            var vehicle = __instance.GetComponentInParent<VehicleController>(true);
            if (vehicle && Equipment.TryGetValue(vehicle, out var entry) && entry.Component == __instance)
                Equipment.Remove(vehicle);
        }
    }

    [HarmonyPatch(typeof(PlayerEquipment), nameof(PlayerEquipment.InitEquipment))]
    private static class ExcludeFromSuitEquipment
    {
        private static void Postfix(PlayerEquipment __instance)
        {
            var chip = GroupsHandler.GetGroupViaId(TransmissionPolicy.ChipId);
            if (chip != null && ReferenceEquals(chip.GetGroupData(), liveDefinition))
                __instance.GetInventory()?.GetAuthorizedGroups()?.Remove(chip);
        }
    }

    [HarmonyPatch(typeof(StaticDataHandler), nameof(StaticDataHandler.LoadStaticData))]
    private static class RegisterChip
    {
        private sealed class Load
        {
            internal List<GroupData> Original;
            internal GroupDataItem Chip;
        }

        private static void Prefix(ref List<GroupData> ___groupsData, out Load __state)
        {
            __state = null;
            registered = false;
            GroupDataItem chip = null;
            try
            {
                if (___groupsData == null) throw new InvalidOperationException("Missing native group list.");
                int hash = TransmissionPolicy.ChipId.GetStableHashCode();
                if (hash == 0 || Enum.IsDefined(typeof(DataConfig.EquipableType), TransmissionType) || ___groupsData.Any(group =>
                    group && (group.id?.GetStableHashCode() == hash ||
                    group is GroupDataItem item && item.equipableType == TransmissionType)))
                    throw new InvalidOperationException("Rover chip ID, hash, or equipment type is already used.");

                var donor = ___groupsData.OfType<GroupDataItem>().FirstOrDefault(item => item && item.id == TemplateId);
                var rover = ___groupsData.FirstOrDefault(group => group && group.id == RoverId);
                var ingredients = new List<GroupDataItem>();
                foreach (string id in TransmissionPolicy.IngredientIds)
                    ingredients.Add(___groupsData.OfType<GroupDataItem>().FirstOrDefault(item => item && item.id == id));
                if (!donor || !donor.associatedGameObject || !rover || ingredients.Any(item => !item))
                    throw new InvalidOperationException("Missing native rover equipment or recipe data.");

                chip = UnityEngine.Object.Instantiate(donor);
                chip.name = chip.id = TransmissionPolicy.ChipId;
                chip.itemCategory = DataConfig.ItemCategory.Equipment;
                chip.itemSubCategory = DataConfig.ItemSubCategory.VehicleEquipment;
                chip.equipableType = TransmissionType;
                chip.value = 0;
                chip.recipeIngredients = ingredients;
                chip.craftableInList = new List<DataConfig.CraftableIn> { DataConfig.CraftableIn.CraftVehicleT1 };
                chip.unlockingWorldUnit = rover.unlockingWorldUnit;
                chip.unlockingValue = rover.unlockingValue;
                chip.terraformStageUnlock = rover.terraformStageUnlock;
                chip.unlockInPlanets = rover.unlockInPlanets == null ? new List<PlanetData>() : new List<PlanetData>(rover.unlockInPlanets);
                chip.planetUsageType = rover.planetUsageType;
                chip.hideInCrafter = false;
                chip.craftedInWorld = false;
                chip.cantBeRecycled = false;
                chip.tradeValue = 0;
                chip.unlocksGroup = null;
                chip.lootRecipeOnDeconstruct = false;

                var expanded = new List<GroupData>(___groupsData);
                // The native prefab lookup keeps the last group with each prefab.
                // Keep original entries, including the donor, after the chip.
                int before = expanded.FindIndex(group => group && group.associatedGameObject == donor.associatedGameObject);
                expanded.Insert(before, chip);
                __state = new Load { Original = ___groupsData, Chip = chip };
                ___groupsData = expanded;
            }
            catch (Exception error)
            {
                if (chip) UnityEngine.Object.Destroy(chip);
                ReportRegistrationIssue(error.Message);
            }
        }

        private static void Postfix(Load __state)
        {
            if (__state == null) return;
            if (liveDefinition && liveDefinition != __state.Chip) UnityEngine.Object.Destroy(liveDefinition);
            liveDefinition = __state.Chip;
            if (GroupsHandler.GetGroupViaId(TransmissionPolicy.ChipId) is not GroupItem item ||
                !ReferenceEquals(item.GetGroupData(), __state.Chip) ||
                !ReferenceEquals(GroupsHandler.GetGroupFromHash(item.stableHashCode), item) ||
                item.GetEquipableType() != TransmissionType ||
                item.GetItemSubCategory() != DataConfig.ItemSubCategory.VehicleEquipment ||
                !item.CanBeCraftedIn(DataConfig.CraftableIn.CraftVehicleT1) ||
                !TransmissionPolicy.IsRecipe(item.GetRecipe()?.GetIngredientsGroupInRecipe().Select(group => group?.GetId()).ToArray()))
            {
                ReportRegistrationIssue("Native registration did not report the expected rover chip and recipe.");
                return;
            }
            registered = true;
            registrations++;
            log?.LogInfo($"Rover transmission chip registered at the vehicle station. Registrations={registrations}, issues={registrationIssues}.");
        }

        private static Exception Finalizer(ref List<GroupData> ___groupsData, Load __state, Exception __exception)
        {
            if (__state != null)
            {
                ___groupsData = __state.Original;
                if (__exception != null)
                {
                    registered = false;
                    ReportRegistrationIssue("Native group load threw " + __exception.GetType().Name + ".");
                }
            }
            return __exception;
        }
    }

    [HarmonyPatch]
    private static class LabelChip
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Localization), nameof(Localization.GetLocalizedString));
            yield return AccessTools.Method(typeof(Localization), nameof(Localization.GetLocalizedStringWithoutBindingTranslation));
        }

        private static bool Prefix(string __0, ref string __result)
        {
            if (!registered) return true;
            if (__0 == "GROUP_NAME_" + TransmissionPolicy.ChipId) __result = TransmissionPolicy.ChipName;
            else if (__0 == "GROUP_DESC_" + TransmissionPolicy.ChipId) __result = TransmissionPolicy.ChipDescription;
            else return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Group), nameof(Group.GetImage))]
    private static class ShowChipIcon
    {
        private static void Postfix(Group __instance, ref Sprite __result)
        {
            if (registered && icon && TransmissionPolicy.IsChip(__instance.id) && ReferenceEquals(__instance.GetGroupData(), liveDefinition))
                __result = icon;
        }
    }

    private static void ReportRegistrationIssue(string detail)
    {
        registrationIssues++;
        if (registrationIssues <= 3) log?.LogError($"Rover transmission chip registration issue {registrationIssues}. {detail}");
    }
}
