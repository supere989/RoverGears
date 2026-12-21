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
    private static readonly ChipAsset OriginalIcon = new ChipAsset("RoverChip");
    private static readonly ChipAsset UpgradeIcon = new ChipAsset("RoverChip2");
    private static GroupDataItem liveDefinition, liveUpgradeDefinition;
    private static GroupItem originalChip, upgradedChip, nativeSpeed4;
    private static bool validCompensation;
    private static bool? previousGlobalUnlock;
    private static int registrations, registrationIssues, equipmentLinks, equipmentUpdates, unlockChecks;
    internal static float Compensation { get; private set; } = 1f;

    private sealed class ChipAsset
    {
        private readonly string resource;
        private Task<byte[]> load;
        internal Sprite Icon { get; private set; }

        internal ChipAsset(string resource) => this.resource = resource;

        internal void Start() => load = Task.Run(() => ReadIcon(resource));

        internal void Finish()
        {
            if (load == null || !load.IsCompleted) return;
            var result = load;
            load = null;
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(IconSide, IconSide, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.LoadRawTextureData(result.GetAwaiter().GetResult());
                texture.Apply(false, true);
                Icon = Sprite.Create(texture, new Rect(0, 0, IconSide, IconSide), new Vector2(0.5f, 0.5f));
                if (!Icon) throw new InvalidOperationException("Rover chip icon sprite could not be created.");
                log?.LogInfo($"Rover transmission icon ready. Asset={resource}");
            }
            catch (Exception error)
            {
                if (texture) UnityEngine.Object.Destroy(texture);
                log?.LogWarning($"Rover chip uses the native equipment icon. Asset={resource}. {error.Message}");
            }
        }
    }

    private sealed class EquipmentBinding
    {
        internal VehicleEquipment Component;
        internal Inventory Inventory;
        internal TransmissionPolicy.Equipment Fitted;
    }

    internal static void Initialize(ManualLogSource logger)
    {
        log = logger;
        OriginalIcon.Start();
        UpgradeIcon.Start();
    }

    private static byte[] ReadIcon(string resource)
    {
        using var stream = typeof(TransmissionChip).Assembly.GetManifestResourceStream(resource);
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
        OriginalIcon.Finish();
        UpgradeIcon.Finish();
    }

    internal static TransmissionPolicy.Equipment Fitted(VehicleController vehicle)
    {
        if (!vehicle || !Equipment.TryGetValue(vehicle, out var entry) || !entry.Component)
            return TransmissionPolicy.Equipment.None;
        var fitted = entry.Fitted;
        if (originalChip == null) fitted &= ~TransmissionPolicy.Equipment.Transmission;
        if (upgradedChip == null) fitted &= ~TransmissionPolicy.Equipment.Upgrade;
        return fitted;
    }

    internal static int GearCount(VehicleController vehicle, bool required) =>
        TransmissionPolicy.GearCount(required, Fitted(vehicle), validCompensation);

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
            fitted |= TransmissionPolicy.Classify(item?.GetGroup()?.GetId());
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
            var authorized = __instance.GetInventory()?.GetAuthorizedGroups();
            if (originalChip != null) authorized?.Remove(originalChip);
            if (upgradedChip != null) authorized?.Remove(upgradedChip);
        }
    }

    [HarmonyPatch(typeof(StaticDataHandler), nameof(StaticDataHandler.LoadStaticData))]
    private static class RegisterChip
    {
        private sealed class Load
        {
            internal List<GroupData> Original;
            internal GroupDataItem OriginalChip;
            internal GroupDataItem UpgradedChip;
        }

        private static void Prefix(ref List<GroupData> ___groupsData, out Load __state)
        {
            __state = null;
            originalChip = upgradedChip = nativeSpeed4 = null;
            validCompensation = false;
            Compensation = 1f;
            previousGlobalUnlock = null;
            GroupDataItem chip = null;
            GroupDataItem upgrade = null;
            try
            {
                if (___groupsData == null) throw new InvalidOperationException("Missing native group list.");
                CheckHash(___groupsData, TransmissionPolicy.ChipId);
                if (Enum.IsDefined(typeof(DataConfig.EquipableType), TransmissionType) ||
                    ___groupsData.OfType<GroupDataItem>().Any(item => item && item.equipableType == TransmissionType))
                    throw new InvalidOperationException("Rover transmission equipment type is already used.");

                var donor = FindItem(___groupsData, TemplateId);
                var rover = ___groupsData.FirstOrDefault(group => group && group.id == RoverId);
                var nativeGroups = ___groupsData;
                var ingredients = TransmissionPolicy.IngredientIds.Select(id => FindItem(nativeGroups, id)).ToList();
                if (!donor || !donor.associatedGameObject || !rover || ingredients.Any(item => !item))
                    throw new InvalidOperationException("Missing native rover equipment or recipe data.");

                chip = CreateChip(donor, rover, TransmissionPolicy.ChipId, ingredients);

                var expanded = new List<GroupData>(___groupsData);
                // The native prefab lookup keeps the last group with each prefab.
                // Keep original entries, including the donor, after the chip.
                int before = expanded.FindIndex(group => group && group.associatedGameObject == donor.associatedGameObject);
                expanded.Insert(before, chip);
                try
                {
                    CheckHash(expanded, TransmissionPolicy.UpgradeId);
                    var speed4 = FindItem(___groupsData, TransmissionPolicy.Speed4Id);
                    if (!speed4 || speed4.equipableType != donor.equipableType)
                        throw new InvalidOperationException("Native T4 Speed Increase data is unavailable.");
                    var upgradeIngredients = TransmissionPolicy.UpgradeIngredientIds
                        .Select(id => id == TransmissionPolicy.ChipId ? chip : FindItem(nativeGroups, id)).ToList();
                    if (upgradeIngredients.Any(item => !item))
                        throw new InvalidOperationException("Missing a five-speed transmission recipe ingredient.");
                    upgrade = CreateChip(donor, speed4, TransmissionPolicy.UpgradeId, upgradeIngredients);
                    expanded.Insert(before + 1, upgrade);
                }
                catch (Exception error)
                {
                    if (upgrade) UnityEngine.Object.Destroy(upgrade);
                    upgrade = null;
                    ReportRegistrationIssue(error.Message);
                }
                __state = new Load { Original = ___groupsData, OriginalChip = chip, UpgradedChip = upgrade };
                ___groupsData = expanded;
            }
            catch (Exception error)
            {
                if (chip) UnityEngine.Object.Destroy(chip);
                ReportRegistrationIssue(error.Message);
            }
        }

        private static GroupDataItem FindItem(List<GroupData> groupsData, string id) =>
            groupsData.OfType<GroupDataItem>().FirstOrDefault(item => item && item.id == id);

        private static void CheckHash(List<GroupData> groupsData, string id)
        {
            int hash = id.GetStableHashCode();
            if (hash == 0 || groupsData.Any(group => group && group.id?.GetStableHashCode() == hash))
                throw new InvalidOperationException($"Transmission item ID or hash is already used. ID={id}");
        }

        private static GroupDataItem CreateChip(GroupDataItem donor, GroupData unlockSource, string id,
            List<GroupDataItem> ingredients)
        {
            var chip = UnityEngine.Object.Instantiate(donor);
            chip.name = chip.id = id;
            chip.itemCategory = DataConfig.ItemCategory.Equipment;
            chip.itemSubCategory = DataConfig.ItemSubCategory.VehicleEquipment;
            chip.equipableType = TransmissionType;
            chip.value = 0;
            chip.recipeIngredients = ingredients;
            chip.craftableInList = new List<DataConfig.CraftableIn> { DataConfig.CraftableIn.CraftVehicleT1 };
            chip.unlockingWorldUnit = unlockSource.unlockingWorldUnit;
            chip.unlockingValue = unlockSource.unlockingValue;
            chip.terraformStageUnlock = unlockSource.terraformStageUnlock;
            chip.unlockInPlanets = unlockSource.unlockInPlanets == null
                ? new List<PlanetData>() : new List<PlanetData>(unlockSource.unlockInPlanets);
            chip.planetUsageType = unlockSource.planetUsageType;
            chip.hideInCrafter = false;
            chip.craftedInWorld = false;
            chip.cantBeRecycled = false;
            chip.tradeValue = 0;
            chip.unlocksGroup = null;
            chip.lootRecipeOnDeconstruct = false;
            return chip;
        }

        private static void Postfix(Load __state)
        {
            if (__state == null) return;
            if (liveDefinition && liveDefinition != __state.OriginalChip) UnityEngine.Object.Destroy(liveDefinition);
            if (liveUpgradeDefinition && liveUpgradeDefinition != __state.UpgradedChip)
                UnityEngine.Object.Destroy(liveUpgradeDefinition);
            liveDefinition = __state.OriginalChip;
            liveUpgradeDefinition = __state.UpgradedChip;
            originalChip = ResolveChip(liveDefinition, false);
            upgradedChip = ResolveChip(liveUpgradeDefinition, true);
            if (upgradedChip == null) return;
            var speed3 = GroupsHandler.GetGroupViaId(TransmissionPolicy.Speed3Id) as GroupItem;
            nativeSpeed4 = GroupsHandler.GetGroupViaId(TransmissionPolicy.Speed4Id) as GroupItem;
            float ratio = 1f;
            validCompensation = speed3 != null && nativeSpeed4 != null &&
                TransmissionPolicy.TryCompensation(speed3.GetGroupValue(), nativeSpeed4.GetGroupValue(), out ratio);
            if (!validCompensation)
            {
                ReportRegistrationIssue("Invalid T3/T4 speed bonuses. Four-speed mode is available.");
                return;
            }
            Compensation = ratio;
            log?.LogInfo($"Rover transmission five-speed limits ready. T3={speed3.GetGroupValue()}% " +
                $"T4={nativeSpeed4.GetGroupValue()}% compensation={Compensation:0.####}");
        }

        private static GroupItem ResolveChip(GroupDataItem definition, bool upgrade)
        {
            if (!definition) return null;
            if (GroupsHandler.GetGroupViaId(definition.id) is not GroupItem item ||
                !ReferenceEquals(item.GetGroupData(), definition) ||
                !ReferenceEquals(GroupsHandler.GetGroupFromHash(item.stableHashCode), item) ||
                item.GetEquipableType() != TransmissionType ||
                item.GetItemSubCategory() != DataConfig.ItemSubCategory.VehicleEquipment ||
                !item.CanBeCraftedIn(DataConfig.CraftableIn.CraftVehicleT1) ||
                !TransmissionPolicy.IsRecipe(item.GetRecipe()?.GetIngredientsGroupInRecipe()
                    .Select(group => group?.GetId()).ToArray(), upgrade))
            {
                ReportRegistrationIssue($"Native registration did not report the expected item and recipe. ID={definition.id}");
                return null;
            }
            registrations++;
            log?.LogInfo($"Rover transmission chip registered at the vehicle station. ID={definition.id} " +
                $"registrations={registrations} issues={registrationIssues}");
            return item;
        }

        private static Exception Finalizer(ref List<GroupData> ___groupsData, Load __state, Exception __exception)
        {
            if (__state != null)
            {
                ___groupsData = __state.Original;
                if (__exception != null)
                {
                    originalChip = upgradedChip = nativeSpeed4 = null;
                    validCompensation = false;
                    Compensation = 1f;
                    ReportRegistrationIssue("Native group load threw " + __exception.GetType().Name + ".");
                }
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(UnlockedGroupsHandler), nameof(UnlockedGroupsHandler.IsGloballyUnlocked), new[] { typeof(Group) })]
    private static class InheritSpeedUnlock
    {
        private static void Postfix(UnlockedGroupsHandler __instance, Group __0, ref bool __result)
        {
            if (upgradedChip == null || nativeSpeed4 == null || !ReferenceEquals(__0, upgradedChip)) return;
            __result |= __instance.IsGloballyUnlocked(nativeSpeed4);
            unlockChecks++;
            if (previousGlobalUnlock == __result) return;
            previousGlobalUnlock = __result;
            log?.LogInfo($"Rover transmission T2 blueprint available={__result} unlock checks={unlockChecks}");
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
            if (originalChip != null && __0 == "GROUP_NAME_" + TransmissionPolicy.ChipId)
                __result = TransmissionPolicy.ChipName;
            else if (originalChip != null && __0 == "GROUP_DESC_" + TransmissionPolicy.ChipId)
                __result = TransmissionPolicy.ChipDescription;
            else if (upgradedChip != null && __0 == "GROUP_NAME_" + TransmissionPolicy.UpgradeId)
                __result = TransmissionPolicy.UpgradeName;
            else if (upgradedChip != null && __0 == "GROUP_DESC_" + TransmissionPolicy.UpgradeId)
                __result = TransmissionPolicy.UpgradeDescription;
            else return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Group), nameof(Group.GetImage))]
    private static class ShowChipIcon
    {
        private static void Postfix(Group __instance, ref Sprite __result)
        {
            if (originalChip != null && ReferenceEquals(__instance, originalChip) && OriginalIcon.Icon)
                __result = OriginalIcon.Icon;
            else if (upgradedChip != null && ReferenceEquals(__instance, upgradedChip) && UpgradeIcon.Icon)
                __result = UpgradeIcon.Icon;
        }
    }

    private static void ReportRegistrationIssue(string detail)
    {
        registrationIssues++;
        if (registrationIssues <= 3) log?.LogError($"Rover transmission chip registration issue {registrationIssues}. {detail}");
    }
}
