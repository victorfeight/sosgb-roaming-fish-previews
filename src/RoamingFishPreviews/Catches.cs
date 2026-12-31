using System;
using System.IO;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using BokuMono;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace RoamingFishPreviews;

public sealed partial class Plugin
{
    private const string InspectedAssembly = "C37E8F793CB1E67999C068704AD1D1C832F8D62EF04A4F8839E26F1261B93CAC";
    private static readonly RevealPolicy Policy = new();
    [ThreadStatic] private static CatchScope current;
    [ThreadStatic] private static int depth;
    private static ConfigEntry<RevealMode> _revealMode;
    private static ConfigEntry<bool> _englishText;
    private static bool _revealReady;

    private void ConfigureCatches(Harmony harmony)
    {
        _revealMode = Config.Bind("Catch", "Mode", RevealMode.EveryCatch,
            "EveryCatch, Records (including smallest this session), or Vanilla. Restart after editing.");
        _englishText = Config.Bind("Catch", "EnglishText", true,
            "English captions for extra reveals. Disable for the original localized catch line.");
        var scale = Config.Bind("Catch", "ScaleBySizeAndRarity", true,
            "Scale the catch in flight using its rolled length and rarity.");
        var plugins = IL2CPPChainloader.Instance.Plugins;
        if (scale.Value && !plugins.ContainsKey("com.vic.sosgb.readablefishshadows"))
        {
            try { harmony.PatchAll(typeof(CatchFlight)); }
            catch (Exception e) { Log.LogWarning($"Catch scaling inactive. {e.Message}"); }
        }

        bool reveals = _revealMode.Value != RevealMode.Vanilla &&
            !plugins.ContainsKey("com.vic.sosgb.catchreveals");
        bool guards = Config.Bind("Compatibility", "GuardGameCleanup", true,
            "Avoid invalid kinematic velocity and rod layer calls and late buoy release on the inspected build. Restart after editing.").Value;
        if (!reveals && !guards)
            return;
        try
        {
            // The two history lookups have different purposes. Only support
            // the exact game build whose ordering has been checked.
            using var file = File.OpenRead(Path.Combine(Paths.GameRootPath, "GameAssembly.dll"));
            using var sha = SHA256.Create();
            if (Convert.ToHexString(sha.ComputeHash(file)) != InspectedAssembly)
            {
                Log.LogWarning("Unrecognized game build. Cleanup fixes and extra catch reveals will stay inactive.");
                return;
            }
            if (guards)
            {
                try
                {
                    harmony.PatchAll(typeof(Compatibility));
                    Log.LogInfo("Game cleanup guards enabled.");
                }
                catch (Exception e) { Log.LogWarning($"Cleanup guard setup incomplete. {e.Message}"); }
            }
            if (!reveals)
                return;
            harmony.PatchAll(typeof(CatchReveals));
            _revealReady = true;
            Log.LogInfo($"Catch reveals enabled ({_revealMode.Value}).");
        }
        catch (Exception e)
        {
            Log.LogWarning($"Build check or catch reveal setup failed. {e.Message}");
        }
    }

    private static class CatchFlight
    {
        internal static IntPtr ScaledShadow;

        [HarmonyPatch(typeof(FishShadow), nameof(FishShadow.SetTarget))]
        [HarmonyPostfix]
        private static void Scale(FishShadow __instance)
        {
            if (!_enabled.Value || ScaledShadow == __instance.Pointer) return;
            try
            {
                var manager = FishManager.Instance;
                var fish = manager?.decideFish;
                if (fish == null || manager.shadowObject != __instance || !RevealPolicy.IsFish(fish.ItemId))
                    return;
                var master = _reservedMaster ?? MasterDataManager.Instance.FishingMaster.GetData(fish.HabitatId);
                if (master == null || master.ItemId != fish.ItemId) return;
                float factor = RevealPolicy.FlightScale(fish.Size, master.MinSize, master.AverageSize,
                    master.MaxSize, (int)master.Rarity);
                __instance.transform.localScale *= factor;
                ScaledShadow = __instance.Pointer;
            }
            catch (Exception e) { _log.LogWarning($"Kept native catch scale. {e.Message}"); }
        }
    }

    private static class CatchReveals
    {
        [HarmonyPatch(typeof(FishManager), nameof(FishManager.FishingWinResult))]
        [HarmonyPrefix]
        private static void Start(FishManager __instance)
        {
            if (!_revealReady) return;
            if (++depth != 1)
            {
                current = null;
                return;
            }
            current = null;
            try
            {
                var fish = __instance.decideFish;
                var save = __instance.saveData;
                if (_enabled.Value && _revealMode.Value != RevealMode.Vanilla && fish != null && save != null &&
                    RevealPolicy.IsFish(fish.ItemId) && fish.Size > 0)
                    current = new CatchScope(fish.ItemId, fish.Size, __instance.Pointer, save.Pointer);
            }
            catch (Exception e) { _log.LogWarning(e.Message); }
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.FishingWinResult))]
        [HarmonyFinalizer]
        private static void Finish()
        {
            current = null;
            if (depth > 0) depth--;
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.GetFishHistoryData))]
        [HarmonyPostfix]
        private static void Observe(FishManager __instance, uint __0, FishManager.FishHistoryData __result)
        {
            var scope = current;
            if (scope == null || scope.Manager != __instance.Pointer || scope.Id != __0) return;
            try
            {
                if (__result != null && __result.Id != __0) return;
                scope.Observe(__0, Policy.Classify(__0, scope.Size, __result?.MaxSize), _revealMode.Value);
            }
            catch (Exception e) { current = null; _log.LogWarning(e.Message); }
        }

        // On this build only, the first lookup after GetFishHistoryData selects
        // whether to raise the item. The second lookup belongs to SetFishingHistory.
        [HarmonyPatch(typeof(FishManager.SaveData), nameof(FishManager.SaveData.IsExistHistory))]
        [HarmonyPostfix]
        private static void Presentation(FishManager.SaveData __instance, uint __0, ref bool __result)
        {
            if (current?.TakeDecision(__instance.Pointer, __0, __result) == true)
                __result = false;
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.SetFishingHistory))]
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Disarm() => current?.BeforeWrite();

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.SetFishingHistory))]
        [HarmonyPostfix]
        private static void Record(FishManager __instance, BokuMono.Data.FishingMasterData __0, float __1)
        {
            var scope = current;
            if (scope == null) return;
            try
            {
                if (__0 == null || !scope.Commit(__instance.Pointer, __0.ItemId, __1)) return;
                Policy.Record(scope.Id, scope.Size);
                if (_verboseTrace.Value)
                    _log.LogInfo($"Fish {scope.Id} {scope.Size} cm {scope.Kind} extra={scope.ExtraReveal}");
            }
            catch (Exception e) { current = null; _log.LogWarning(e.Message); }
        }

        [HarmonyPatch(typeof(PlayerRaise), "GetMessageTextData")]
        [HarmonyPostfix]
        private static void Caption(PlayerRaise.RaiseType __0, uint __1, int __3,
            Il2CppReferenceArray<MessageTextData> __result)
        {
            if (current?.MatchesMessage(__1, __3) != true || __0 != PlayerRaise.RaiseType.Fish ||
                !_englishText.Value) return;
            try
            {
                // Leave native firsts, record pages and unrelated messages alone.
                if (__result == null || __result.Length != 1) return;
                var line = __result[0];
                if (line == null || line.MessageId != 59901011 || line.Args == null ||
                    line.Args.Length != 2) return;
                string name = line.Args[0];
                if (string.IsNullOrWhiteSpace(name)) return;
                // Stock one-argument localized format. Never edit a shared table.
                var table = LocalizeTextTableType.OptionPageText;
                if (LanguageManager.Instance.GetLocalizeText(table, 6000, true) != "<color=0>{#}</color>") return;
                string text = RevealPolicy.Caption(name, __3, current.Kind);
                var replacement = new MessageTextData
                {
                    TalkMessageType = line.TalkMessageType,
                    MessageId = 6000,
                    TableType = table,
                    Args = new string[] { text }
                };
                __result[0] = replacement;
                if (_verboseTrace.Value) _log.LogInfo($"Repeat caption for {__1}.");
            }
            catch (Exception e) { _log.LogWarning($"Kept native caption. {e.Message}"); }
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.FromSaveData))]
        [HarmonyPrefix]
        private static void Reset()
        {
            current = null;
            Policy.Reset();
        }
    }
}
