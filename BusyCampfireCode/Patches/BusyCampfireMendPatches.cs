using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using BusyCampfire.BusyCampfireCode.Diagnostics;

namespace BusyCampfire.BusyCampfireCode.Patches;

/// <summary>
/// The vanilla Mend option heals the selected teammate but does not dispatch
/// the healer's own rest rewards. Busy Campfire treats the successful action
/// as the healer resting for relic-trigger purposes while leaving the actual
/// teammate heal amount unchanged.
/// </summary>
internal static class BusyCampfireMendPatches
{
    private static bool Enabled => MainFile.IsInitialized && MainFile.RuntimeMode.GameplayChangesAllowed;

    [HarmonyPatch(typeof(MendRestSiteOption), nameof(MendRestSiteOption.OnSelect))]
    private static class MendOnSelectPatch
    {
        private static void Postfix(MendRestSiteOption __instance, ref Task<bool> __result)
        {
            if (Enabled)
                __result = CompleteAndTriggerOwnerRelics(__instance, __result);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyExtraRestSiteMendText))]
    private static class MendExtraTextPatch
    {
        private static void Postfix(Player player, ref IReadOnlyList<LocString> __result)
        {
            if (!Enabled)
                return;

            List<LocString>? extras = null;

            RegalPillow? pillow = player.GetRelic<RegalPillow>();
            if (pillow != null)
            {
                LocString? line = LocString.GetIfExists("rest_site_ui", "BUSYCAMPFIRE_MEND_EXTRA.regal_pillow");
                if (line != null)
                {
                    line.Add("Heal", pillow.DynamicVars.Heal.BaseValue);
                    (extras ??= [.. __result]).Add(line);
                }
            }

            StoneHumidifier? humidifier = player.GetRelic<StoneHumidifier>();
            if (humidifier != null)
            {
                LocString? line = LocString.GetIfExists("rest_site_ui", "BUSYCAMPFIRE_MEND_EXTRA.stone_humidifier");
                if (line != null)
                {
                    line.Add("MaxHp", humidifier.DynamicVars.MaxHp.BaseValue);
                    (extras ??= [.. __result]).Add(line);
                }
            }

            if (player.GetRelic<TinyMailbox>() != null)
            {
                LocString? line = LocString.GetIfExists("rest_site_ui", "BUSYCAMPFIRE_MEND_EXTRA.tiny_mailbox");
                if (line != null)
                    (extras ??= [.. __result]).Add(line);
            }

            if (player.GetRelic<DreamCatcher>() != null)
            {
                LocString? line = LocString.GetIfExists("rest_site_ui", "BUSYCAMPFIRE_MEND_EXTRA.dream_catcher");
                if (line != null)
                    (extras ??= [.. __result]).Add(line);
            }

            if (extras != null)
                __result = extras;
        }
    }

    private static async Task<bool> CompleteAndTriggerOwnerRelics(
        MendRestSiteOption option,
        Task<bool> originalTask)
    {
        bool succeeded = await originalTask;
        if (!succeeded)
            return false;

        Player owner = Traverse.Create(option).Property("Owner").GetValue<Player>();

        RegalPillow? pillow = owner.GetRelic<RegalPillow>();
        if (pillow != null)
        {
            await CreatureCmd.Heal(owner.Creature, pillow.DynamicVars.Heal.BaseValue);
            await pillow.AfterRestSiteHeal(owner, isMimicked: false);
        }

        StoneHumidifier? humidifier = owner.GetRelic<StoneHumidifier>();
        if (humidifier != null)
            await humidifier.AfterRestSiteHeal(owner, isMimicked: false);

        List<Reward> rewards = [];
        owner.GetRelic<TinyMailbox>()?.TryModifyRestSiteHealRewards(owner, rewards, isMimicked: false);
        owner.GetRelic<DreamCatcher>()?.TryModifyRestSiteHealRewards(owner, rewards, isMimicked: false);

        if (rewards.Count > 0)
            await RewardsCmd.OfferCustom(owner, rewards);

        List<string> triggered = [];
        if (pillow != null) triggered.Add("RegalPillow");
        if (humidifier != null) triggered.Add("StoneHumidifier(+5 Max HP)");
        if (owner.GetRelic<TinyMailbox>() != null) triggered.Add("TinyMailbox");
        if (owner.GetRelic<DreamCatcher>() != null) triggered.Add("DreamCatcher");
        CampfireTestLog.Write(owner, "Mend/治疗队友", $"Triggered=[{string.Join(", ", triggered)}], Rewards={rewards.Count}");

        return true;
    }
}
