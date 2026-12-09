using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Ionic.Zlib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Extensions;
using Jotunn.Managers;
using Jotunn.Utils;
using ReforgedPotential.Compatibility;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using UnityEngine;
using static AudioMan;
using static ClutterSystem;
using static InventoryGui;
using static ItemDrop;
using static ItemDrop.ItemData;
using static Version;
using Logger = Jotunn.Logger;

namespace ReforgedPotential
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [SynchronizationMode(AdminOnlyStrictness.IfOnServer)]
    public partial class ReforgedPotential : BaseUnityPlugin
    {
        public const string PluginGUID = "akuichi.ReforgedPotential";
        public const string PluginName = "Reforged Potential";
        public const string PluginVersion = "2.0.13";


        private readonly Harmony harmony = new Harmony(PluginGUID);

        #region Config Entries
        internal static ConfigEntry<bool> EnableServerSync;

        internal static ConfigEntry<bool> EnableBossProgression;
        internal static ConfigEntry<int> BaseUpgradeLimit;

        internal static ConfigEntry<int> Boss1MaxUpgradeLevel;
        internal static ConfigEntry<int> Boss2MaxUpgradeLevel;
        internal static ConfigEntry<int> Boss3MaxUpgradeLevel;
        internal static ConfigEntry<int> Boss4MaxUpgradeLevel;
        internal static ConfigEntry<int> Boss5MaxUpgradeLevel;
        internal static ConfigEntry<int> Boss6MaxUpgradeLevel;
        internal static ConfigEntry<int> Boss7MaxUpgradeLevel;
        internal static ConfigEntry<int> Boss8MaxUpgradeLevel;

        internal static ConfigEntry<int> Boss1MaxUpgradeLevelForShields;
        internal static ConfigEntry<int> Boss2MaxUpgradeLevelForShields;
        internal static ConfigEntry<int> Boss3MaxUpgradeLevelForShields;
        internal static ConfigEntry<int> Boss4MaxUpgradeLevelForShields;
        internal static ConfigEntry<int> Boss5MaxUpgradeLevelForShields;
        internal static ConfigEntry<int> Boss6MaxUpgradeLevelForShields;
        internal static ConfigEntry<int> Boss7MaxUpgradeLevelForShields;
        internal static ConfigEntry<int> Boss8MaxUpgradeLevelForShields;

        internal static ConfigEntry<bool> AllowExtraUpgradeLimitOnCurrentTier;

        internal static Dictionary<int, int> bossUpgradeValues;
        internal static Dictionary<int, int> bossUpgradeValuesForShields;

        internal static Dictionary<int, string> bossNames = new Dictionary<int, string>()
        {
            { -1, "No More Further Boss" },
            { 0, "No Boss Defeated" },
            { 1, "Eikthyr" },
            { 2, "Elder" },
            { 3, "Bonemass" },
            { 4, "Moder" },
            { 5, "Yagluth" },
            { 6, "Queen" },
            { 7, "Fader" },
            { 8, "Kall Fimbulbringer" }
        };

        internal static ConfigEntry<bool> EnableIdolProgression;

        internal static ConfigEntry<bool> EnableRecipes;

        internal static ConfigEntry<string> Recipe_Upgrader0Armor;
        internal static ConfigEntry<string> Recipe_Upgrader0Weapon;
        internal static ConfigEntry<string> Recipe_Upgrader1Armor;
        internal static ConfigEntry<string> Recipe_Upgrader1Weapon;
        internal static ConfigEntry<string> Recipe_Upgrader2Armor;
        internal static ConfigEntry<string> Recipe_Upgrader2Weapon;
        internal static ConfigEntry<string> Recipe_Upgrader3Armor;
        internal static ConfigEntry<string> Recipe_Upgrader3Weapon;
        internal static ConfigEntry<string> Recipe_Upgrader4Armor;
        internal static ConfigEntry<string> Recipe_Upgrader4Weapon;
        internal static ConfigEntry<string> Recipe_Upgrader5Armor;
        internal static ConfigEntry<string> Recipe_Upgrader5Weapon;
        internal static ConfigEntry<string> Recipe_Upgrader6Armor;
        internal static ConfigEntry<string> Recipe_Upgrader6Weapon;
        internal static ConfigEntry<string> Recipe_Upgrader7Armor;
        internal static ConfigEntry<string> Recipe_Upgrader7Weapon;

        internal static ConfigEntry<string> Station_Global;

        internal static ConfigEntry<float> UpgradeChance;
        internal static ConfigEntry<float> BreakChance;
        internal static ConfigEntry<bool> UseCustomChances;
        internal static ConfigEntry<string> CustomChanceConfiguration;
        internal static ConfigEntry<bool> ConsumeIdolsOnlyOnFailure;
        internal static ConfigEntry<bool> RefundIdolsOnSuccess;
        internal static ConfigEntry<int> CostStart;
        internal static ConfigEntry<int> CostIncreaseInterval;
        internal static ConfigEntry<int> CostIncreasePerInterval;
        internal static ConfigEntry<int> CostScalingLevelStart;
        internal static ConfigEntry<float> UpgradeBaseDuration;
        internal static ConfigEntry<float> UpgradeDurationIncreasePerLevel;
        internal static ConfigEntry<bool> RefundIdolsOnBreak;
        internal static ConfigEntry<int> RefundIdolsOnBreakStartingLevel;
        internal static ConfigEntry<float> RefundIdolsPercentageOnBreak;
        internal static ConfigEntry<bool> EnableLevelCap;
        internal static ConfigEntry<int> LevelCap;
        internal static ConfigEntry<bool> RequireFullUpgrade;

        internal static ConfigEntry<bool> EnableGlobalUpgradeNotifications;
        internal static ConfigEntry<string> SuccessMessage;
        internal static ConfigEntry<string> FailedMessage;

        internal static ConfigEntry<bool> PatchVanillaUpgraderRecipes;
        internal static ConfigEntry<bool> PatchVanillaCapes;

        internal static ConfigEntry<bool> EnableDebugLogging;

        internal static CustomRPC RPC_Reforged;

        #endregion

        private void Awake()
        {
            RPC_Reforged = NetworkManager.Instance.AddRPC("RPC_Reforged", RPC_ReforgedServerReceive, RPC_ReforgedClientReceive);
            LoadConfig();
            CreateConfigWatcher();

            SynchronizationManager.OnConfigurationSynchronized += (obj, attr) =>
            {
                LoadConfig();
                SyncRecipes();

                if (attr.InitialSynchronization)
                {
                    Jotunn.Logger.LogMessage("Initial Config sync event received");
                }
                else
                {
                    Jotunn.Logger.LogMessage("Config synced from server");
                }
            };
            PrefabManager.OnVanillaPrefabsAvailable += AddConfigurableRecipes;
            harmony.PatchAll();
        }

        private void Start()
        {
            EpicLootCompatibility.Init();
        }

        #region RPC Handlers
        private IEnumerator RPC_ReforgedServerReceive(long sender, ZPackage package)
        {
            RPC_Reforged.SendPackage(ZNet.instance.m_peers, new ZPackage(package.GetArray()));
            string message = package.ReadString();
            if (message != "")
            {
                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"[SERVER] Adding message to chat: {message}");
                ChatHelpers.ResetChatHideTimer();
                Chat.instance.AddString("Forge of Potential", message, Talker.Type.Shout);
            }
            yield return null;
        }

        private IEnumerator RPC_ReforgedClientReceive(long sender, ZPackage package)
        {
            Jotunn.Logger.LogMessage($"Received blob, processing");
            string message = package.ReadString();
            if (message != "")
            {
                ChatHelpers.ResetChatHideTimer();
                Chat.instance.AddString("Forge of Potential", message, Talker.Type.Shout);
            }
            yield return null;
        }

        public static void BroadcastUpgradeResult(string playerName, string itemName, int level, bool success)
        {
            if (!EnableGlobalUpgradeNotifications.Value) return;

            string template = success
                ? SuccessMessage.Value
                : FailedMessage.Value;

            string message = template
                .Replace("{PlayerName}", playerName)
                .Replace("{ItemName}", itemName)
                .Replace("{Level}", level.ToString());
            ZPackage package = new ZPackage();
            package.Write(message);
            if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"Broadcasting upgrade result: {message}");
            RPC_Reforged.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), package);
        }

        // Reflection helper to set Chat.instance.m_hideTimer = 0
        public static class ChatHelpers
        {
            public static void ResetChatHideTimer()
            {
                Chat.instance.m_hideTimer = 0f;
            }
        }

        #endregion

        #region Config
        private void CreateConfigWatcher()
        {
            // Create config file watcher
            ConfigFileWatcher configFileWatcher = new(Config, reloadDelay: 1000);  // set delay before a subsequent reload can trigger in ms

            // Subscribe to the event that fires whenever the config is reloaded.
            configFileWatcher.OnConfigFileReloaded += () =>
            {
                LoadConfig();
            };
        }
        private void LoadConfig()
        {            
            Config.SaveOnConfigSet = true;
            EnableServerSync = Config.BindConfig("Server Only", "Enable Server Sync", true, "If true, config values are synchronized from server to clients.", synced: true);
            var isAdminOnly = EnableServerSync.Value;
            //-------------
            #region Global Notifications
            EnableGlobalUpgradeNotifications = Config.BindConfig("Global Notifications", "Enable Global Upgrade Notifications", false,
                "Broadcast a message to all online players when someone attempts an upgrade.", isAdminOnly, 3);

            SuccessMessage = Config.BindConfig("Global Notifications", "Success Message", "{PlayerName} successfully upgraded {ItemName} to level {Level}.",
                "Message shown on successful upgrade. Supports {PlayerName}, {ItemName}, {Level}.", isAdminOnly, 2);

            FailedMessage = Config.BindConfig("Global Notifications", "Failed Message", "{PlayerName} tried to upgrade {ItemName} to level {Level}, but failed.",
                "Message shown on failed upgrade. Supports {PlayerName}, {ItemName}, {Level}.", isAdminOnly, 1);
            #endregion
            //----------------
            #region Upgrade Settings
            AcceptableValueRange<float> floatRange = new AcceptableValueRange<float>(0, 1);
            UpgradeChance = Config.BindConfig("Upgrade Settings", "Upgrade Chance", 1f,
                "Chance for an upgrade to succeed.", isAdminOnly, 23, floatRange);
            BreakChance = Config.BindConfig("Upgrade Settings", "Break Chance", 0f,
                "When an upgrade fails, this is the chance for it to break (Ex. 1 = Item will always break on upgrade failure, 0 = Item will just degrade 1 level on upgrade failure)",
                isAdminOnly, 22, floatRange);
            UseCustomChances = Config.BindConfig("Upgrade Settings", "Use Custom Chances", false,
                "If true, you can map out custom values for upgrade/break chances per level. If false, the default upgrade chances will be used.",
                isAdminOnly, 21);
            CustomChanceConfiguration = Config.BindConfig(
                "Upgrade Settings",
                "Custom Chance Configuration",
                "lvl: 1,upgrade: 1,break: 0;lvl: 2,upgrade: 0.95,break: 0;lvl: 3,upgrade: 0.9,break: 0;lvl: 4,upgrade: 0.85,break: 0.9;lvl: 5,upgrade: 0.8,break: 0.8;lvl: 6,upgrade: 0.75,break: 0.6;lvl: 7,upgrade: 0.7,break: 0.6;lvl: 8,upgrade: 0.6,break: 0.5;lvl: 9,upgrade: 0.5,break: 0.5;lvl: 10,upgrade: 0.4,break: 0.5",
                "Chance values used when Use Custom Chances is true, format: lvl: 1,upgrade: 1,break: 0;lvl: 2,upgrade: 0.9,break: 0.9 etc..",
                isAdminOnly,
                20);
            ConsumeIdolsOnlyOnFailure = Config.BindConfig("Upgrade Settings", "Consume Idols Only On Failure", false,
                "If true, idols are just consumed and the item doesn't lose a level (Breaking still removes the item)", isAdminOnly, 19);
            RefundIdolsOnSuccess = Config.BindConfig("Upgrade Settings", "Refund Idols On Success", false,
                "If true, the used idols for upgrading are returned when the upgrade succeeds", isAdminOnly, 18);
            AcceptableValueRange<int> intRange = new AcceptableValueRange<int>(0, 1000);

            CostStart = Config.BindConfig("Upgrade Settings", "Cost Start", 1,
                "Base idol cost for upgrades. (Game Default is 1)", isAdminOnly, 17, intRange);

            CostIncreasePerInterval = Config.BindConfig("Upgrade Settings", "Cost Increase Per Interval", 1,
                "Additional ingredient cost each time the cost scaling interval is reached starting at CostScalingLevelStart. (Starting at level X, the upgrade cost increases by this amount every Y levels. For example, with an increase of 1 every 2 levels starting at level 6: levels 1–5 cost 1, levels 6–7 cost 2, levels 8–9 cost 3, and so on.)",
                isAdminOnly, 16, intRange);

            CostIncreaseInterval = Config.BindConfig("Upgrade Settings", "Cost Increase Interval", 1,
                "Number of levels between each cost increase. Set to 0 to disable cost scaling.", isAdminOnly, 15, intRange);

            CostScalingLevelStart = Config.BindConfig("Upgrade Settings", "Cost Scaling Level Start", 1,
                "Level after at which cost scaling starts.", isAdminOnly, 14, intRange);

            floatRange = new AcceptableValueRange<float>(0, 100);
            UpgradeBaseDuration = Config.BindConfig("Upgrade Settings", "Upgrade Crafting Time Base Duration", 2f,
                "Base crafting duration for upgrading. This is the base time it takes to upgrade an equipment (Game Default is 8)", isAdminOnly, 13, floatRange);

            UpgradeDurationIncreasePerLevel = Config.BindConfig("Upgrade Settings", "Upgrade Crafting Time Duration Increase Per Level", 1f,
                "Additional crafting duration per item level. This is the additional time added per item level to the total crafting time. (Game Default is 1)",
                isAdminOnly, 12, floatRange);

            RefundIdolsOnBreak = Config.BindConfig("Upgrade Settings", "Refund Idols On Break", false,
                "If true, a percentage of the idols used are refunded when an equipment breaks", isAdminOnly, 11);

            RefundIdolsOnBreakStartingLevel = Config.BindConfig("Upgrade Settings", "Refund Idols On Break Starting Level", 5,
                "Calculation of the refunded idols starts at this level. (Ex. at value 5: Levels 1-4 are not included for the idol refund calculations)",
                isAdminOnly, 10, intRange);

            floatRange = new AcceptableValueRange<float>(0, 1);
            RefundIdolsPercentageOnBreak = Config.BindConfig("Upgrade Settings", "Refund Idols Percentage On Break", 0.3f,
                "Percentage of idols refunded when an equipment breaks.", isAdminOnly, 9, floatRange);

            EnableLevelCap = Config.BindConfig("Upgrade Settings", "Enable Level Cap", false,
                "If true, a level cap is enforced for all equipment upgrades (This takes precedence over boss upgrade limits)", isAdminOnly, 8);
            LevelCap = Config.BindConfig("Upgrade Settings", "Level Cap", 10,
                "The maximum level that an equipment can be upgraded to if Enable Level Cap is set to true.", isAdminOnly, 7);
            RequireFullUpgrade = Config.BindConfig("Upgrade Settings", "Require Full Upgrade", false,
                "If true, the item must be fully upgraded before it can utilize the Forge of Potential.",
                isAdminOnly, 6);

            #endregion
            //--------------
            #region Boss Progression
            EnableBossProgression = Config.BindConfig("Boss Progression", "Enable Boss Progression", true,
                "If true, upgrades are limited by boss progression. Defeat bosses to unlock higher upgrade levels.", isAdminOnly, 20);
            BaseUpgradeLimit = Config.BindConfig("Boss Progression", "Base Upgrade Limit", 5,
                "Base upgrade limit for all items before any additional calculations are made", isAdminOnly, 19);
            Boss1MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 1 Max Upgrade Level", 4,
                "Additional max upgrade level unlocked for wooden tier after defeating Eikthyr.", isAdminOnly, 18);
            Boss2MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 2 Max Upgrade Level", 4,
                "Additional max upgrade level unlocked for bronze tier and below after defeating Elder.", isAdminOnly, 17);
            Boss3MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 3 Max Upgrade Level", 4,
                "Additional max upgrade level unlocked for iron tier and below after defeating Bonemass.", isAdminOnly, 16);
            Boss4MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 4 Max Upgrade Level", 4,
                "Additional max upgrade level unlocked for silver tier and below after defeating Moder.", isAdminOnly, 15);
            Boss5MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 5 Max Upgrade Level", 4,
                "Additional max upgrade level unlocked for black metal tier and below after defeating Yagluth.", isAdminOnly, 14);
            Boss6MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 6 Max Upgrade Level", 4,
                "Additional max upgrade level unlocked for black marble tier and below after defeating Queen.", isAdminOnly, 13);
            Boss7MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 7 Max Upgrade Level", 4,
                "Additional max upgrade level unlocked for flametal tier and below after defeating Fader.", isAdminOnly, 12);
            Boss8MaxUpgradeLevel = Config.BindConfig("Boss Progression", "Boss 8 Max Upgrade Level", 100,
                "Additional max upgrade level unlocked for bloodgold tier and below after defeating Kall Fimbulbringer.", isAdminOnly, 11);

            Boss1MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 1 Max Upgrade Level For Shields", 3,
                "Additional max upgrade level unlocked for wooden tier shields after defeating Eikthyr.", isAdminOnly, 10);
            Boss2MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 2 Max Upgrade Level For Shields", 3,
                "Additional max upgrade level unlocked for bronze tier and below shields after defeating Elder.", isAdminOnly, 9);
            Boss3MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 3 Max Upgrade Level For Shields", 3,
                "Additional max upgrade level unlocked for iron tier and below shields after defeating Bonemass.", isAdminOnly, 8);
            Boss4MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 4 Max Upgrade Level For Shields", 3,
                "Additional max upgrade level unlocked for silver tier and below shields after defeating Moder.", isAdminOnly, 7);
            Boss5MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 5 Max Upgrade Level For Shields", 3,
                "Additional max upgrade level unlocked for black metal tier and below shields after defeating Yagluth.", isAdminOnly, 6);
            Boss6MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 6 Max Upgrade Level For Shields", 3,
                "Additional max upgrade level unlocked for black marble tier and below shields after defeating Queen.", isAdminOnly, 5);
            Boss7MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 7 Max Upgrade Level For Shields", 3,
                "Additional max upgrade level unlocked for flametal tier and below shields after defeating Fader.", isAdminOnly, 4);
            Boss8MaxUpgradeLevelForShields = Config.BindConfig("Boss Progression", "Boss 8 Max Upgrade Level For Shields", 100,
                "Additional max upgrade level unlocked for bloodgold tier and below shields after defeating Kall Fimbulbringer.", isAdminOnly, 3);



            bossUpgradeValues = new Dictionary<int, int>()
            {
                { 0, 0 }, // No boss defeated
                { 1, Boss1MaxUpgradeLevel.Value },
                { 2, Boss2MaxUpgradeLevel.Value },
                { 3, Boss3MaxUpgradeLevel.Value },
                { 4, Boss4MaxUpgradeLevel.Value },
                { 5, Boss5MaxUpgradeLevel.Value },
                { 6, Boss6MaxUpgradeLevel.Value },
                { 7, Boss7MaxUpgradeLevel.Value },
                { 8, Boss8MaxUpgradeLevel.Value }
            };

            bossUpgradeValuesForShields = new Dictionary<int, int>()
            {
                { 0, 0 }, // No boss defeated
                { 1, Boss1MaxUpgradeLevelForShields.Value },
                { 2, Boss2MaxUpgradeLevelForShields.Value },
                { 3, Boss3MaxUpgradeLevelForShields.Value },
                { 4, Boss4MaxUpgradeLevelForShields.Value },
                { 5, Boss5MaxUpgradeLevelForShields.Value },
                { 6, Boss6MaxUpgradeLevelForShields.Value },
                { 7, Boss7MaxUpgradeLevelForShields.Value },
                { 8, Boss8MaxUpgradeLevelForShields.Value }
            };
            AllowExtraUpgradeLimitOnCurrentTier = Config.BindConfig("Boss Progression", "Allow Extra Upgrade Limit On Current Tier", true,
                "If true, the current boss tier will allow for an extra upgrade limit on the current tier. (Ex. If you have defeated Eikthyr, you can upgrade Bronze tier items one level past the base limit)", isAdminOnly, 1);
            #endregion
            //--------------
            #region Idol Progression
            EnableIdolProgression = Config.BindConfig("Idol Progression", "Enable Idol Progression", true,
                "If true, the required idol to upgrade an equipment will change to match it's current equivalent item tier and level (If boss progression is off, tiers will change every 4 levels)",
                isAdminOnly);
            #endregion
            //--------------
            Station_Global = Config.BindConfig("Crafting Station", "Global Station", "piece_artisanstation",
               "Global crafting station for all configurable upgrader recipes. Use station m_name (e.g. 'piece_workbench').", isAdminOnly);
            //--------------
            #region Recipes
            EnableRecipes = Config.BindConfig("Recipes", "Enable Recipes", true,
                "Enable or disable all idol crafting recipes.", isAdminOnly, 20);
            Recipe_Upgrader0Armor = Config.BindConfig("Recipes", "Wooden Protection Idol",
                "Wood:50,GreydwarfEye:10",
                "Ingredients for Wooden Protection Idol: comma-separated entries 'PrefabName:Amount'.", isAdminOnly, 19);

            Recipe_Upgrader0Weapon = Config.BindConfig("Recipes", "Wooden Battle Idol",
                "Wood:50,GreydwarfEye:10",
                "Ingredients for Wooden Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 18);

            Recipe_Upgrader1Armor = Config.BindConfig("Recipes", "Bronze Protection Idol",
                "Bronze:10,SurtlingCore:1",
                "Ingredients for Bronze Protection Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 17);

            Recipe_Upgrader1Weapon = Config.BindConfig("Recipes", "Bronze Battle Idol",
                "Bronze:10,SurtlingCore:1",
                "Ingredients for Bronze Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 16);

            Recipe_Upgrader2Armor = Config.BindConfig("Recipes", "Iron Protection Idol",
                "Iron:10,ElderBark:5",
                "Ingredients for Iron Protection Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 15);
            Recipe_Upgrader2Weapon = Config.BindConfig("Recipes", "Iron Battle Idol",
                "Iron:10,ElderBark:5",
                "Ingredients for Iron Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 14);

            Recipe_Upgrader3Armor = Config.BindConfig("Recipes", "Silver Protection Idol",
                "Silver:10,FreezeGland:5,Obsidian:5",
                "Ingredients for Silver Protection Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 13);

            Recipe_Upgrader3Weapon = Config.BindConfig("Recipes", "Silver Battle Idol",
                "Silver:10,FreezeGland:5,Obsidian:5",
                "Ingredients for Silver Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 12);

            Recipe_Upgrader4Armor = Config.BindConfig("Recipes", "Black Metal Protection Idol",
                "BlackMetal:10,Needle:2,Tar:5",
                "Ingredients for Black Metal Protection Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 11);

            Recipe_Upgrader4Weapon = Config.BindConfig("Recipes", "Black Metal Battle Idol",
                "BlackMetal:10,Needle:2,Tar:5",
                "Ingredients for Black Metal Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 10);

            Recipe_Upgrader5Armor = Config.BindConfig("Recipes", "Black Marble Protection Idol",
                "BlackMarble:20,BugMeat:10,Carapace:10",
                "Ingredients for Black Marble Protection Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 9);

            Recipe_Upgrader5Weapon = Config.BindConfig("Recipes", "Black Marble Battle Idol",
                "BlackMarble:20,BugMeat:10,Carapace:10",
                "Ingredients for Black Marble Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 8);

            Recipe_Upgrader6Armor = Config.BindConfig("Recipes", "Flametal Protection Idol",
                "FlametalNew:10,CharredBone:15",
                "Ingredients for Flametal Protection Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 7);

            Recipe_Upgrader6Weapon = Config.BindConfig("Recipes", "Flametal Battle Idol",
                "FlametalNew:10,CharredBone:15",
                "Ingredients for Flametal Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 6);

            Recipe_Upgrader7Armor = Config.BindConfig("Recipes", "Bloodgold Protection Idol",
                "Gold:10,Coins:40,AncientCoin:10",
                "Ingredients for Bloodgold Protection Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 5);

            Recipe_Upgrader7Weapon = Config.BindConfig("Recipes", "Bloodgold Battle Idol",
                "Gold:10,Coins:40,AncientCoin:10",
                "Ingredients for Bloodgold Battle Idol: comma-separated 'PrefabName:Amount'.", isAdminOnly, 4);
            #endregion

            //--------------
            PatchVanillaUpgraderRecipes = Config.BindConfig("Vanilla Recipe Fixes", "Patch Vanilla Upgrader Recipes", true,
                "If true, some known recipes that uses the wrong upgrader resources will be patched; (Ex. Headdress of the Bear will now ask for Bronze Protection Idol instead of Black Marble Protection Idol)", isAdminOnly, 3);
            PatchVanillaCapes = Config.BindConfig("Vanilla Recipe Fixes", "Patch Vanilla Capes", true,
                "If true, capes that start with 1 armor will now use the Wooden Idol as its base; (Affected: Linen Cape, Lox Cape, Troll Cape, Wolf Cape)", isAdminOnly, 2);
            //--------------
            EnableDebugLogging = Config.BindConfig("Logging", "Enable Debug Logging", false,
                "Show debug logging", false);
            UpgradeHelper.LoadChanceConfiguration(CustomChanceConfiguration.Value);
        }
        #endregion

        [HarmonyPatch(typeof(InventoryGui))]
        static class InventoryGuiPatch
        {
            #region DoCrafting Prefix/Postfix
            [HarmonyPrefix]
            [HarmonyPatch(nameof(InventoryGui.DoCrafting))]
            static bool DoCraftingPrefix(InventoryGui __instance, Player player)
            {
                try
                {
                    CraftingStation currentCraftingStation = player.GetCurrentCraftingStation();
                    bool isUpgraderStation = currentCraftingStation != null && currentCraftingStation.m_upgrader;
                    if (!isUpgraderStation)
                    {
                        return true;
                    }
                    int originalQuality = __instance.m_craftUpgradeItem.m_quality;
                    int craftQuality = originalQuality + 1;
                    int requiredResourceAmount;
                    ItemData singleIngredient;
                    int craftMultiplier = 1;
                    int craftedItemAmount = __instance.m_craftRecipe.GetAmount(craftQuality, out requiredResourceAmount, out singleIngredient, craftMultiplier);
                    string upgradeItemName = __instance.m_craftUpgradeItem.m_shared.m_name;
                    bool hasCraftUpgradeItem = __instance.m_craftUpgradeItem == null || player.GetInventory().ContainsItem(__instance.m_craftUpgradeItem);
                    bool hasRequiredSingleIngredient = !__instance.m_craftRecipe.m_requireOnlyOneIngredient || singleIngredient != null;
                    bool hasNoCraftCost = player.NoCostCheat() || ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost);
                    bool canAddCraftedItem = __instance.m_craftUpgradeItem != null || player.GetInventory().CanAddItem(__instance.m_craftRecipe.m_item.gameObject, 1);
                    var displayName = __instance.m_selectedRecipe.Recipe.m_item.name ?? "Unknown Item";
                    var isShield = __instance.m_craftUpgradeItem.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;
                    if (!canAddCraftedItem)
                    {
                        return false;
                    }
                    int craftedItemVariant = __instance.m_craftVariant;
                    Vector2i craftedItemPosition = new Vector2i(-1, -1);

                    if (__instance.m_craftUpgradeItem != null)
                    {
                        craftedItemPosition = __instance.m_craftUpgradeItem.m_gridPos;
                        craftedItemVariant = __instance.m_craftUpgradeItem.m_variant;

                        player.UnequipItem(__instance.m_craftUpgradeItem);
                        player.GetInventory().RemoveItem(__instance.m_craftUpgradeItem);
                    }

                    long playerId = player.GetPlayerID();
                    string playerName = player.GetPlayerName();

                    bool inventoryContainsCheatedItems = player.GetInventory().ItemCheated(__instance.m_craftRecipe.m_resources);

                    bool craftingStationWasCheated = currentCraftingStation?.GetComponent<ZNetView>().GetZDO().GetBool(ZDOVars.s_cheated) ?? false;

                    bool craftWasCheated = (inventoryContainsCheatedItems || player.NoCostCheat() || craftingStationWasCheated) && !PlayerProfile.s_bypassCheatChecks;
                    var outcome = UpgradeOutcome.Unknown;

                    ItemData craftedItem = null;
                    bool upgradeSucceeded = false;

                    ItemData upgraderResourceItem = null;

                    foreach (Piece.Requirement requirement in __instance.m_craftRecipe.m_resources)
                    {
                        if (requirement.m_upgraderResource)
                        {
                            upgraderResourceItem = requirement.m_resItem.m_itemData;
                            break;
                        }
                    }

                    if (upgraderResourceItem == null)
                    {
                        player.Message(MessageHud.MessageType.Center, "$msg_missingrequirement");
                        ZLog.LogError("No upgrader resource found in inventory");
                        return false;
                    }

                    float upgradeRandomRoll = UnityEngine.Random.Range(0f, 1f);
                    float breakRandomRoll = UnityEngine.Random.Range(0f, 1f);
                    float upgradeChance = UpgradeChance.Value;
                    float breakChance = BreakChance.Value;
                    if (UseCustomChances.Value)
                    {
                        upgradeChance = UpgradeHelper.GetUpgradeChance(originalQuality);
                        breakChance = UpgradeHelper.GetBreakChance(originalQuality);
                    }                        

                    Jotunn.Logger.LogInfo($"DoCraftingPrefix: Upgrade roll: {upgradeRandomRoll * 100}, Break roll: {breakRandomRoll * 100}, Upgrade chance: {upgradeChance * 100}%, Break chance: {breakChance * 100}%");
                    
                    // Success
                    if (upgradeChance >= upgradeRandomRoll)
                    {
                        ZLog.Log($"Upgrader <color=yellow>succeeded</color> on " + $"{__instance.m_craftUpgradeItem.m_shared.m_name} level {craftQuality}!");
                        player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$msg_upgrader_success", __instance.m_craftUpgradeItem.m_shared.m_name, craftQuality.ToString()), 0, null, log: true);

                        craftedItem = player.GetInventory().AddItem(
                            __instance.m_craftRecipe.m_item.gameObject.name,
                            1,
                            craftQuality,
                            craftedItemVariant,
                            playerId,
                            playerName,
                            craftedItemPosition,
                            craftWasCheated);
                        upgradeSucceeded = true;
                        outcome = UpgradeOutcome.Upgraded;
                    }
                    // Break
                    else if (breakChance >= breakRandomRoll)
                    {
                        ZLog.Log($"Upgrader <color=red>BROKE</color> " + $"{displayName} level " + $"{craftQuality - 1} and was destroyed!");

                        player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$msg_upgrader_broke", __instance.m_craftUpgradeItem.m_shared.m_name, (craftQuality - 1).ToString()), 0, null, log: true);

                        outcome = UpgradeOutcome.Destroyed;
                        // Refund resources
                        if (upgraderResourceItem.m_shared
                                .m_breakReturnIngreientsAmount > 0f)
                        {
                            foreach (Piece.Requirement requirement in
                                     __instance.m_craftRecipe.m_resources)
                            {
                                if (requirement.m_recover)
                                {
                                    int returnedResourceAmount = Mathf.CeilToInt((requirement.GetAmount(1) + requirement.GetAmount(craftQuality)) * upgraderResourceItem.m_shared.m_breakReturnIngreientsAmount);
                                    if (returnedResourceAmount > 0)
                                    {
                                        craftedItem = player.GetInventory().AddItem(
                                            requirement.m_resItem.name,
                                            returnedResourceAmount,
                                            requirement.m_resItem.m_itemData.m_quality,
                                            requirement.m_resItem.m_itemData.m_variant,
                                            playerId,
                                            playerName,
                                            new Vector2i(-1, -1),
                                            craftWasCheated);

                                        ZLog.Log($"Upgrader returned " + $"{requirement.m_resItem.m_itemData.m_shared.m_name} " + $"x{returnedResourceAmount} to inventory");
                                    }
                                }
                            }
                        }
                        // Refund idols
                        if (RefundIdolsOnBreak.Value)
                        {
                            var prefabName = __instance.m_selectedRecipe.Recipe.m_item.name;
                            var originalResource = originalRequirements.TryGetValue(prefabName, out var resource) ? resource : null;
                            var totalIdolCost = UpgradeHelper.GetTotalIdolCosts(originalResource, originalQuality, RefundIdolsOnBreakStartingLevel.Value, isShield);
                            foreach (var kvp in totalIdolCost)
                            {
                                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"DoCraftingPostfix: Total idol cost for {displayName} at quality {originalQuality}: {kvp.Key} = {kvp.Value}");
                                if (kvp.Value > 0)
                                {
                                    var itemPrefab = PrefabManager.Instance.GetPrefab(kvp.Key);
                                    if (itemPrefab != null)
                                    {
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"Attempting to refund {RefundIdolsPercentageOnBreak.Value * 100}% of {kvp.Key} x{kvp.Value}");
                                        var refundAmount = Math.Max(1, (int)Math.Ceiling(kvp.Value * RefundIdolsPercentageOnBreak.Value));
                                        if (player.GetInventory().AddItem(itemPrefab, refundAmount))
                                        {
                                            if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"DoCraftingPostfix: Refunded {refundAmount} of {kvp.Key} to player {player.GetPlayerName()}");
                                        }
                                        else
                                        {
                                            Instantiate<GameObject>(itemPrefab, player.transform.position + player.transform.forward * 2f + UnityEngine.Vector3.up, UnityEngine.Quaternion.identity);

                                            if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"DoCraftingPostfix: Could not add {kvp.Key} to player {player.GetPlayerName()}'s inventory, dropped {refundAmount} at player's position.");
                                        }
                                    }
                                    else
                                    {
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogWarning($"DoCraftingPostfix: Could not find item prefab for {kvp.Key} to refund to player {player.GetPlayerName()}");
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Refund idols on break is disabled, skipping..");
                        }
                    }
                    // Failure
                    else
                    {
                        var failureCraftQuality = Mathf.Max(1, craftQuality - 2);
                        ZLog.Log($"Upgrader <color=orange>FAILED</color> " + $"{displayName} level " + $"{craftQuality - 1}, level was reduced!");
                        var failureMessage = "Upgrade failed!";
                        if (ConsumeIdolsOnlyOnFailure.Value)
                        {
                            failureCraftQuality = __instance.m_craftUpgradeItem.m_quality;
                            if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"DoCraftingPostfix: Upgrade failed for {displayName}, level was not reduced due to 'Consume Idols Only On Failure' = True");
                        }
                        else
                        {
                            if (originalQuality == 1)
                            {
                                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"DoCraftingPostfix: Upgrade failed for {displayName}, cannot change below level 1.");
                            }
                            else
                            {
                                failureMessage = $"Upgrade failed, {Localization.instance.Localize(__instance.m_craftUpgradeItem.m_shared.m_name)}'s level was reduced!";
                                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"DoCraftingPostfix: Upgrade failed for {displayName}, item level was reduced.");
                            }
                        }
                        craftedItem = player.GetInventory().AddItem(
                            __instance.m_craftRecipe.m_item.gameObject.name,
                            craftedItemAmount,
                            failureCraftQuality,
                            craftedItemVariant,
                            playerId,
                            playerName,
                            craftedItemPosition,
                            craftWasCheated);
                        player.Message(MessageHud.MessageType.Center, failureMessage, 0, null, log: true);
                        outcome = UpgradeOutcome.Degraded;
                    }

                    if (!hasNoCraftCost)
                    {
                        if (singleIngredient != null)
                        {
                            player.GetInventory().RemoveItem(singleIngredient.m_shared.m_name, requiredResourceAmount, singleIngredient.m_quality);
                        }
                        else
                        {
                            if (RefundIdolsOnSuccess.Value)
                            {
                                if (!upgradeSucceeded)
                                    player.ConsumeResources(__instance.m_craftRecipe.m_resources, craftQuality, -1, craftMultiplier);
                            }
                            else
                            {
                                player.ConsumeResources(__instance.m_craftRecipe.m_resources, craftQuality, -1, craftMultiplier);
                            }
                        }
                    }
                    __instance.UpdateCraftingPanel();

                    if (currentCraftingStation != null)
                    {
                        if (upgradeSucceeded)
                        {
                            currentCraftingStation.m_craftItemDoneEffects.Create(player.transform.position, UnityEngine.Quaternion.identity);
                        }
                        else
                        {
                            currentCraftingStation.m_craftItemDoneFailEffects.Create(player.transform.position, UnityEngine.Quaternion.identity);
                        }
                    }
                    else
                    {
                        __instance.m_craftItemDoneEffects.Create(player.transform.position, UnityEngine.Quaternion.identity);
                    }
                    var itemName = Localization.instance.Localize(upgradeItemName);

                    int targetLevel = craftQuality;

                    if (outcome == UpgradeOutcome.Degraded || outcome == UpgradeOutcome.Upgraded)
                    {
                        EpicLootCompatibility.TryCopyMagicItem(__instance.m_craftUpgradeItem, craftedItem);
                    }
                    bool success = outcome == UpgradeOutcome.Upgraded;
                    BroadcastUpgradeResult(playerName, itemName, targetLevel, success);
                    Gogan.LogEvent("Game", "Crafted", __instance.m_craftRecipe.m_item.m_itemData.m_shared.m_name, craftQuality);
                    return false;

                }
                catch (Exception ex)
                {
                    Jotunn.Logger.LogWarning($"DoCrafting prefix exception: {ex}");
                }
                return true;
            }
            private enum UpgradeOutcome { Upgraded, Degraded, Destroyed, Unknown }
            #endregion
            // Craft speed
            [HarmonyPrefix]
            [HarmonyPatch(nameof(InventoryGui.SetupCrafting))]
            static void SetupCraftingPrefix(ref float ___m_upgraderDuration, ref float ___m_upgraderDurationPerLevel)
            {
                ___m_upgraderDuration = UpgradeBaseDuration.Value;
                ___m_upgraderDurationPerLevel = UpgradeDurationIncreasePerLevel.Value;
            }

            [HarmonyPrefix]
            [HarmonyPatch(nameof(InventoryGui.OnCraftPressed))]
            static bool OnCraftPressedPrefix(InventoryGui __instance)
            {
                try
                {
                    if (EnableBossProgression.Value == false && EnableLevelCap.Value == false) return true;
                    var selectedRecipePair = __instance.m_selectedRecipe;
                    var selectedRecipe = selectedRecipePair.Recipe;
                    var selectedItemData = selectedRecipePair.ItemData;
                    var isShield = selectedItemData != null && selectedItemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;

                    if (selectedRecipe == null) return true;

                    var player = Player.m_localPlayer;
                    var station = player.GetCurrentCraftingStation();
                    bool atUpgrader = station != null && station.m_upgrader;
                    if (!atUpgrader) return true;

                    if (selectedItemData != null)
                    {
                        // Check for innate upgrade limit
                        if (RequireFullUpgrade.Value)
                        {
                            if (selectedItemData.m_shared.m_maxQuality > 0 && selectedItemData.m_quality < selectedItemData.m_shared.m_maxQuality)
                            {
                                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"Player attempted to upgrade {selectedItemData.m_shared.m_name} " + $"from quality {selectedItemData.m_quality} to {selectedItemData.m_quality + 1}. " + $"Max quality is {selectedItemData.m_shared.m_maxQuality}.");
                                player?.Message(MessageHud.MessageType.Center, $"Upgrade this gear to level {selectedItemData.m_shared.m_maxQuality} to unlock its full potential.");
                                return false;
                            }
                            
                        }
                        foreach (var req in selectedRecipe.m_resources ?? Array.Empty<Piece.Requirement>())
                        {
                            if (req == null || req.m_resItem == null) continue;
                            string prefabId = req.m_resItem.name;
                            if (!prefabId.Contains("Upgrader"))
                            {
                                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"Iterating resources needed to upgrade for {selectedItemData.m_shared.m_name} " + $"skipping non upgrader resource: {prefabId}.");
                                continue;
                            }
                            else
                            {
                                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"Iterating resources needed to upgrade for {selectedItemData.m_shared.m_name} " + $"found upgrader resource: {prefabId}.");
                            }

                            int highestBossTier = UpgradeHelper.GetMaxBossTier();
                            originalRequirements.TryGetValue(selectedRecipe.m_item.name, out var originalResource);
                            if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"Original upgrader resource: {originalResource}");
                            int itemTier = UpgradeHelper.GetEquipmentTier(originalResource);
                            if (itemTier < 0)
                            {
                                Jotunn.Logger.LogWarning($"Could not determine equipment tier for upgrader '{originalResource}'.");
                                continue;
                            }
                            int maxUpgradeLevel = UpgradeHelper.GetMaxUpgradeLevel(itemTier, highestBossTier, isShield);
                            if (EnableLevelCap.Value)
                            {
                                Jotunn.Logger.LogInfo($"Level cap is enabled, overriding max upgrade level for {selectedItemData.m_shared.m_name} to {LevelCap.Value}.");
                                maxUpgradeLevel = Math.Max(1, LevelCap.Value);
                            }
                            
                            var itemQuality = selectedItemData.m_quality;

                            if (itemQuality >= maxUpgradeLevel)
                            {
                                int requiredBoss = UpgradeHelper.GetRequiredBossForNextUpgrade(itemTier, itemQuality);
                                string requiredBossName =
                                    requiredBoss != -1 &&
                                    bossNames.TryGetValue(requiredBoss, out string bossName)
                                        ? bossName
                                        : null;

                                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo(
                                    $"Player attempted to upgrade {selectedItemData.m_shared.m_name} " +
                                    $"from quality {itemQuality} to {itemQuality + 1}. " +
                                    $"Item tier={itemTier}, " +
                                    $"highest boss tier={highestBossTier}, " +
                                    $"max allowed={maxUpgradeLevel}, " +
                                    $"required boss={requiredBossName ?? "none"}.");

                                player?.Message(MessageHud.MessageType.Center, requiredBossName != null ? $"Defeat {requiredBossName} to upgrade this gear any further." : "Max upgrade level reached!");
                                return false;
                            }
                            return true;
                        }
                        return false;
                    }
                    else
                    {
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    Jotunn.Logger.LogWarning($"OnCraftPressed prefix exception: {ex}");
                }
                return true;
            }
            static Dictionary<string, string> originalRequirements = new Dictionary<string, string>();
            static int currentEquivalentTier;

            [HarmonyPostfix]
            [HarmonyPatch(nameof(InventoryGui.UpdateRecipe))]
            static void UpdateRecipePostfix(InventoryGui __instance, Player player)
            {
                if (__instance == null || player == null)
                {
                    return;
                }

                CraftingStation currentCraftingStation = player.GetCurrentCraftingStation();
                bool isUpgraderStation = currentCraftingStation != null && currentCraftingStation.m_upgrader;
                if (!isUpgraderStation)
                {
                    return;
                }

                if (__instance.m_selectedRecipe.Recipe == null ||  __instance.m_recipeDecription == null || __instance.m_selectedRecipe.ItemData == null)
                {
                    return;
                }
                int originalQuality = __instance.m_selectedRecipe.ItemData.m_quality;
                var upgradeChance = UpgradeChance.Value * 100;
                var breakChance = BreakChance.Value * 100;

                if (UseCustomChances.Value)
                {
                    upgradeChance = UpgradeHelper.GetUpgradeChance(originalQuality) * 100;
                    breakChance = UpgradeHelper.GetBreakChance(originalQuality) * 100;
                }
                string descriptionText = $"Upgrade Chance: <color=orange>{upgradeChance}%</color>\nBreak Chance: <color=orange>{breakChance}%</color>\n";

                if (ConsumeIdolsOnlyOnFailure.Value)
                {
                    descriptionText += "<color=orange>No levels will be lost on failure</color>\n";
                }

                if (RefundIdolsOnSuccess.Value)
                {
                    descriptionText += "<color=orange>Idols will be refunded on success</color>\n";
                }

                if (RefundIdolsOnBreak.Value)
                {
                    descriptionText += $"<color=orange>Idols will be refunded when breaking</color>\n";
                    descriptionText += $"Idol refund minimum level: <color=orange>{RefundIdolsOnBreakStartingLevel.Value}</color>\n";
                    descriptionText += $"Idol refund amount: <color=orange>{RefundIdolsPercentageOnBreak.Value * 100}%</color>\n";
                }
                __instance.m_recipeDecription.text = $"{descriptionText}\n" + __instance.m_recipeDecription.text;
            }


            #region SetRecipe
            [HarmonyPostfix]
            [HarmonyPatch(nameof(InventoryGui.SetRecipe))]
            static void SetRecipePostfix(InventoryGui __instance)
            {
                var LogPrefix = "SetRecipePostfix: ";
                try
                {
                    var player = Player.m_localPlayer;
                    var station = player.GetCurrentCraftingStation();
                    bool atUpgrader = station != null && station.m_upgrader;
                    if (!atUpgrader) return;

                    var selectedRecipePair = __instance.m_selectedRecipe;
                    var selectedRecipe = selectedRecipePair.Recipe;
                    var selectedItemData = selectedRecipePair.ItemData;
                    var isShield = selectedItemData != null && selectedItemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;
                    if (!originalRequirements.ContainsKey(selectedRecipe.m_item.name))
                    {
                        foreach (var req in selectedRecipe.m_resources ?? Array.Empty<Piece.Requirement>())
                        {
                            if (req.m_upgraderResource)
                            {
                                var originalRequirement = req.m_resItem.name;
                                originalRequirements.Add(selectedRecipe.m_item.name, originalRequirement);
                                break;
                            }
                        }
                        originalRequirements.TryGetValue(selectedRecipe.m_item.name, out var originalResource);
                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"{LogPrefix}Storing original upgrader resource for {selectedItemData.m_shared.m_name} as {originalResource}");
                    }
                    if (selectedRecipe == null || selectedItemData == null)
                    {
                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"{LogPrefix}No selected recipe or item data found.");
                        return;
                    }
                    else
                    {
                        for (int i = 0; selectedRecipe.m_resources.Length > i; i++)
                        {
                            if (selectedRecipe.m_resources[i].m_upgraderResource)
                            {
                                if (originalRequirements.TryGetValue(selectedRecipe.m_item.name, out var resource))
                                {
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"{LogPrefix}Found upgrader resource for {selectedItemData.m_shared.m_name}: {resource}");
                                    var selectedResource = selectedRecipe.m_resources[i];
                                    int qualityLevel = selectedItemData.m_quality;
                                    int baseTier = UpgradeHelper.GetEquipmentTier(resource);
                                    int equivTier;
                                    int candidateQuality;
                                    int configuredMaxBoss = bossUpgradeValues != null && bossUpgradeValues.Count > 0 ? bossUpgradeValues.Keys.Max() : 8;

                                    if (baseTier < 0)
                                    {
                                        Jotunn.Logger.LogWarning($"{LogPrefix}Could not determine equipment tier for resource '{resource}'.");
                                        continue;
                                    }

                                    UpgradeHelper.GetEquivalentUpgradeValues(baseTier, qualityLevel, configuredMaxBoss, isShield, out equivTier, out candidateQuality);

                                    currentEquivalentTier = equivTier;

                                    int cost = UpgradeHelper.GetUpgradeCost(candidateQuality);

                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo(
                                        $"{LogPrefix}Resource={resource}, " +
                                        $"baseTier={baseTier}, " +
                                        $"quality={qualityLevel}, " +
                                        $"equivalentTier={equivTier}, " +
                                        $"candidateQuality={candidateQuality}, " +
                                        $"cost={cost}.");
                                    selectedItemData.m_shared.m_breakReturnIngreientsAmount = 1;
                                    // Apply resource prefab & amount:
                                    ItemDrop itemDrop = null;

                                    if (!EnableIdolProgression.Value)
                                    {
                                        var prefab = PrefabManager.Instance.GetPrefab(resource);

                                        if (prefab != null && prefab.TryGetComponent(out itemDrop))
                                        {
                                            if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"{LogPrefix}Keeping original resource {itemDrop.name} and setting amount to {cost}.");
                                        }
                                        else
                                        {
                                            Jotunn.Logger.LogError($"{LogPrefix}Could not find prefab for original resource '{resource}'.");
                                        }
                                    }
                                    else
                                    {
                                        var resourceName = selectedResource.m_resItem.name;

                                        string prefabName = resourceName.Contains("Weapon")
                                            ? $"Upgrader{equivTier}Weapon"
                                            : resourceName.Contains("Armor")
                                                ? $"Upgrader{equivTier}Armor"
                                                : null;

                                        if (prefabName == null)
                                        {
                                            Jotunn.Logger.LogError($"{LogPrefix}Selected resource is neither weapon nor armor. Setting cost to {cost}.");
                                        }
                                        else
                                        {
                                            var prefab = PrefabManager.Instance.GetPrefab(prefabName);

                                            if (prefab != null && prefab.TryGetComponent(out itemDrop))
                                            {
                                                if (EnableDebugLogging.Value)
                                                    Jotunn.Logger.LogInfo(
                                                        $"{LogPrefix}Found prefab for {prefabName}. Setting resource to {itemDrop.name} with amount {cost}.");
                                            }
                                            else
                                            {
                                                Jotunn.Logger.LogError(
                                                    $"{LogPrefix}Could not find prefab '{prefabName}'.");
                                            }
                                        }
                                    }

                                    if (itemDrop != null)
                                    {
                                        selectedResource.m_resItem = itemDrop;
                                        selectedResource.m_amount = cost;
                                    }
                                }
                            }
                        }

                    }
                }
                catch (Exception ex)
                {
                    Jotunn.Logger.LogWarning($"{LogPrefix} exception: {ex}");
                }
                return;
            }
            #endregion
        }
        private void AddConfigurableRecipes()
        {
            try
            {
                var targets = new (string Prefab, ConfigEntry<string> Config)[]
                {
                        ("Upgrader0Armor", Recipe_Upgrader0Armor),
                        ("Upgrader0Weapon", Recipe_Upgrader0Weapon),
                        ("Upgrader1Armor", Recipe_Upgrader1Armor),
                        ("Upgrader1Weapon", Recipe_Upgrader1Weapon),
                        ("Upgrader2Armor", Recipe_Upgrader2Armor),
                        ("Upgrader2Weapon", Recipe_Upgrader2Weapon),
                        ("Upgrader3Armor", Recipe_Upgrader3Armor),
                        ("Upgrader3Weapon", Recipe_Upgrader3Weapon),
                        ("Upgrader4Armor", Recipe_Upgrader4Armor),
                        ("Upgrader4Weapon", Recipe_Upgrader4Weapon),
                        ("Upgrader5Armor", Recipe_Upgrader5Armor),
                        ("Upgrader5Weapon", Recipe_Upgrader5Weapon),
                        ("Upgrader6Armor", Recipe_Upgrader6Armor),
                        ("Upgrader6Weapon", Recipe_Upgrader6Weapon),
                        ("Upgrader7Armor", Recipe_Upgrader7Armor),
                        ("Upgrader7Weapon", Recipe_Upgrader7Weapon)
                };

                int added = 0;
                foreach (var (prefabName, cfgEntry) in targets)
                {
                    string cfgValue = cfgEntry?.Value?.Trim();
                    if (string.IsNullOrEmpty(cfgValue))
                    {
                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"AddConfigurableRecipes: '{prefabName}' configuration is empty, skipping.");
                        continue;
                    }

                    var craftingStationId = string.IsNullOrEmpty(Station_Global.Value.Trim().Trim('$')) ? null : Station_Global.Value.Trim().Trim('$');
                    var recipeConfig = new RecipeConfig
                    {
                        Name = $"RFG_{prefabName}",
                        Item = prefabName,
                        CraftingStation = craftingStationId,
                        Enabled = EnableRecipes.Value,
                        MinStationLevel = 1
                    };

                    bool anyRequirement = false;
                    var tokens = cfgValue.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var raw in tokens)
                    {
                        var token = raw.Trim();
                        if (string.IsNullOrEmpty(token)) continue;

                        var parts = token.Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length != 2)
                        {
                            Jotunn.Logger.LogWarning($"AddConfigurableRecipes: invalid token '{token}' for '{prefabName}'. Use 'PrefabName:Amount'.");
                            continue;
                        }

                        string reqName = parts[0].Trim();
                        if (!int.TryParse(parts[1].Trim(), out int reqAmount) || reqAmount <= 0)
                        {
                            Jotunn.Logger.LogWarning($"AddConfigurableRecipes: invalid amount in token '{token}' for '{prefabName}'. Must be positive integer.");
                            continue;
                        }

                        recipeConfig.AddRequirement(reqName, reqAmount);
                        anyRequirement = true;
                    }

                    if (!anyRequirement)
                    {
                        Jotunn.Logger.LogWarning($"AddConfigurableRecipes: no valid ingredients for '{prefabName}' from '{cfgValue}'; skipping.");
                        continue;
                    }

                    // Register recipe via Jotunn's ItemManager using a CustomRecipe
                    ItemManager.Instance.AddRecipe(new CustomRecipe(recipeConfig));
                    added++;
                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"AddConfigurableRecipes: added recipe for '{prefabName}' (requirements: {cfgValue}).");
                }

                if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"AddConfigurableRecipes: finished. Added {added} configurable recipe(s).");
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError($"AddConfigurableRecipes exception: {ex}");
            }
        }

        [HarmonyPatch(typeof(ObjectDB))]
        static class ObjectDBPatch
        {
            [HarmonyPostfix]
            [HarmonyPatch(nameof(ObjectDB.Awake))]
            static void AwakePostfix(ObjectDB __instance)
            {
                if (PatchVanillaUpgraderRecipes.Value)
                {
                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patching vanilla upgrader recipes...");
                    var recipes = __instance.m_recipes;
                    if (recipes == null)
                    {
                        Jotunn.Logger.LogWarning("ObjectDB recipes are not initialized.");
                        return;
                    }
                    foreach (var recipe in recipes)
                    {
                        if (recipe.name == "Recipe_HelmetBerserker")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader1Armor").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_HelmetBerserker");
                                }
                            }
                        }

                        if (recipe.name == "Recipe_HelmetGold")
                        {
                            var resources = recipe.m_resources.ToList();

                            var upgraderPrefab = PrefabManager.Instance.GetPrefab("Upgrader7Armor");
                            var upgraderItem = upgraderPrefab?.GetComponent<ItemDrop>();

                            resources.Add(new Piece.Requirement
                            {
                                m_resItem = upgraderItem,
                                m_amount = 1,
                                m_upgraderResource = true,
                                m_amountPerLevel = 0
                            });

                            recipe.m_resources = resources.ToArray();

                            if (EnableDebugLogging.Value)
                            {
                                Jotunn.Logger.LogInfo("Patched Recipe_HelmetGold");
                            }
                        }

                        if (recipe.name == "Recipe_AxeJotunBane")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader5Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_AxeJotunBane");
                                }
                            }
                        }

                        //Splitnir
                        if (recipe.name == "Recipe_SpearSplitner")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader6Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_SpearSplitner");
                                }
                            }
                        }

                        //Splitnir the Bleeding
                        if (recipe.name == "Recipe_SpearSplitner_Blood")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader6Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_SpearSplitner_Blood");
                                }
                            }
                        }

                        //Splitnir the Storming
                        if (recipe.name == "Recipe_SpearSplitner_Lightning")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader6Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_SpearSplitner_Lightning");
                                }
                            }
                        }

                        //Splitnir the Primal
                        if (recipe.name == "Recipe_SpearSplitner_Nature")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader6Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_SpearSplitner_Nature");
                                }
                            }
                        }

                        //Abyssal Razor
                        if (recipe.name == "Recipe_KnifeChitin")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader2Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_KnifeChitin");
                                }
                            }
                        }

                        //Skoll and Hati
                        if (recipe.name == "Recipe_KnifeSkollAndHati")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader5Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_KnifeSkollAndHati");
                                }
                            }
                        }

                        //Nord Knucklechains
                        if (recipe.name == "Recipe_FistweaponGold")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader7Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_FistweaponGold");
                                }
                            }
                        }

                        //Early Axes
                        if (recipe.name == "Recipe_AxeEarly")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader1Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_AxeEarly");
                                }
                            }
                        }

                        //Draugr Fang
                        if (recipe.name == "Recipe_BowDraugrFang")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader3Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_BowDraugrFang");
                                }
                            }
                        }

                        //Iron Axe
                        if (recipe.name == "Recipe_AxeIron")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader2Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_AxeIron");
                                }
                            }
                        }

                        // Cultivator
                        if (recipe.name == "Recipe_Cultivator")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader1Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_Cultivator");
                                }
                            }
                        }

                        // Scyhe
                        if (recipe.name == "Recipe_Scythe")
                        {
                            var resources = recipe.m_resources;
                            foreach (var req in resources)
                            {
                                if (req.m_upgraderResource)
                                {
                                    req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader4Weapon").GetComponent<ItemDrop>();
                                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_Scythe");
                                }
                            }
                        }

                        // --- capes
                        if (PatchVanillaCapes.Value)
                        {
                            if (recipe.name == "Recipe_CapeLinen")
                            {
                                var resources = recipe.m_resources;
                                foreach (var req in resources)
                                {
                                    if (req.m_upgraderResource)
                                    {
                                        req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader0Armor").GetComponent<ItemDrop>();
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_CapeLinen");
                                    }
                                }
                            }

                            if (recipe.name == "Recipe_CapeLox")
                            {
                                var resources = recipe.m_resources;
                                foreach (var req in resources)
                                {
                                    if (req.m_upgraderResource)
                                    {
                                        req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader0Armor").GetComponent<ItemDrop>();
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_CapeLox");
                                    }
                                }
                            }

                            if (recipe.name == "Recipe_CapeTrollHide")
                            {
                                var resources = recipe.m_resources;
                                foreach (var req in resources)
                                {
                                    if (req.m_upgraderResource)
                                    {
                                        req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader0Armor").GetComponent<ItemDrop>();
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_CapeTrollHide");
                                    }
                                }
                            }

                            if (recipe.name == "Recipe_CapeWolf")
                            {
                                var resources = recipe.m_resources;
                                foreach (var req in resources)
                                {
                                    if (req.m_upgraderResource)
                                    {
                                        req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader0Armor").GetComponent<ItemDrop>();
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_CapeWolf");
                                    }
                                }
                            }

                            if (recipe.name == "Recipe_CapeFeather")
                            {
                                var resources = recipe.m_resources;
                                foreach (var req in resources)
                                {
                                    if (req.m_upgraderResource)
                                    {
                                        req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader0Armor").GetComponent<ItemDrop>();
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_CapeFeather");
                                    }
                                }
                            }

                            if (recipe.name == "Recipe_CapeAsksvin")
                            {
                                var resources = recipe.m_resources;
                                foreach (var req in resources)
                                {
                                    if (req.m_upgraderResource)
                                    {
                                        req.m_resItem = PrefabManager.Instance.GetPrefab("Upgrader0Armor").GetComponent<ItemDrop>();
                                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo("Patched Recipe_CapeAsksvin");
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private void SyncRecipes()
        {
            try
            {
                var targets = new (string Prefab, ConfigEntry<string> Config)[]
                {
                        ("Upgrader0Armor", Recipe_Upgrader0Armor),
                        ("Upgrader0Weapon", Recipe_Upgrader0Weapon),
                        ("Upgrader1Armor", Recipe_Upgrader1Armor),
                        ("Upgrader1Weapon", Recipe_Upgrader1Weapon),
                        ("Upgrader2Armor", Recipe_Upgrader2Armor),
                        ("Upgrader2Weapon", Recipe_Upgrader2Weapon),
                        ("Upgrader3Armor", Recipe_Upgrader3Armor),
                        ("Upgrader3Weapon", Recipe_Upgrader3Weapon),
                        ("Upgrader4Armor", Recipe_Upgrader4Armor),
                        ("Upgrader4Weapon", Recipe_Upgrader4Weapon),
                        ("Upgrader5Armor", Recipe_Upgrader5Armor),
                        ("Upgrader5Weapon", Recipe_Upgrader5Weapon),
                        ("Upgrader6Armor", Recipe_Upgrader6Armor),
                        ("Upgrader6Weapon", Recipe_Upgrader6Weapon),
                        ("Upgrader7Armor", Recipe_Upgrader7Armor),
                        ("Upgrader7Weapon", Recipe_Upgrader7Weapon)
                };
                var craftingStationId = string.IsNullOrEmpty(Station_Global.Value.Trim().Trim('$')) ? "" : Station_Global.Value.Trim().Trim('$');
                var craftingStationPrefab = PrefabManager.Instance.GetPrefab(craftingStationId);
                var craftingStation = craftingStationPrefab?.GetComponent<CraftingStation>();
                foreach (var (prefabName, cfgEntry) in targets)
                {
                    string cfgValue = cfgEntry?.Value?.Trim();
                    if (string.IsNullOrEmpty(cfgValue))
                    {
                        if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"SyncRecipes: '{prefabName}' configuration is empty, skipping.");
                        continue;
                    }

                    var recipe = ItemManager.Instance.GetRecipe($"RFG_{prefabName}").Recipe;
                    recipe.m_item = PrefabManager.Instance.GetPrefab(prefabName).GetComponent<ItemDrop>();
                    recipe.m_craftingStation = craftingStation;
                    recipe.m_enabled = EnableRecipes.Value;

                    var requirements = new List<Piece.Requirement>();
                    bool anyRequirement = false;
                    var tokens = cfgValue.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var raw in tokens)
                    {
                        var token = raw.Trim();
                        if (string.IsNullOrEmpty(token)) continue;

                        var parts = token.Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length != 2)
                        {
                            Jotunn.Logger.LogWarning($"SyncRecipes: invalid token '{token}' for '{prefabName}'. Use 'PrefabName:Amount'.");
                            continue;
                        }

                        string reqName = parts[0].Trim();
                        if (!int.TryParse(parts[1].Trim(), out int reqAmount) || reqAmount <= 0)
                        {
                            Jotunn.Logger.LogWarning($"SyncRecipes: invalid amount in token '{token}' for '{prefabName}'. Must be positive integer.");
                            continue;
                        }

                        requirements.Add(new Piece.Requirement { m_resItem = PrefabManager.Instance.GetPrefab(reqName)?.GetComponent<ItemDrop>(), m_amount = reqAmount });
                        anyRequirement = true;
                    }

                    if (!anyRequirement)
                    {
                        Jotunn.Logger.LogWarning($"SyncRecipes: no valid ingredients for '{prefabName}' from '{cfgValue}'; skipping.");
                        continue;
                    }

                    recipe.m_resources = requirements.ToArray();
                    if (EnableDebugLogging.Value) Jotunn.Logger.LogInfo($"SyncRecipes: updated recipe for '{prefabName}' (requirements: {cfgValue}).");
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError($"SyncRecipes exception: {ex}");
            }
        }
    }
}