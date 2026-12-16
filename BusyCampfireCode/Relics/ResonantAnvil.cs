using BaseLib.Abstracts;
using BaseLib.Utils;
using BusyCampfire.BusyCampfireCode.RestSite;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Runs;
using Godot;

namespace BusyCampfire.BusyCampfireCode.Relics;

[Pool(typeof(ForgingHammerPool))]
public sealed class ResonantAnvil : CustomRelicModel
{
    public const string IconAssetPath = "res://BusyCampfire/images/relics/resonant_anvil.png";

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override string PackedIconPath => IconAssetPath;
    protected override string PackedIconOutlinePath => PackedIconPath;
    protected override string BigIconPath => PackedIconPath;

    // Strictly multiplayer-only so it never dilutes the single-player relic pool.
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (!MainFile.IsInitialized || !MainFile.RuntimeMode.GameplayChangesAllowed)
            return false;

        if (player != Owner || player.RunState.Players.Count <= 1)
            return false;

        if (options.Any(option => option is CoSmithRestSiteOption))
            return false;

        options.Add(new CoSmithRestSiteOption(player));
        return true;
    }

    public override List<(string, string)>? Localization => LocManager.Instance.Language switch
    {
        "zhs" => new RelicLoc(
            "共鸣铁砧",
            "仅多人模式出现。在[gold]营火[/gold]可选择一名队友，从其牌组中挑选一张牌为其[gold]升级[/gold]。",
            "一锤落下，火星在两人的锋刃上同时绽放。"),
        _ => new RelicLoc(
            "Resonant Anvil",
            "Multiplayer only. At [gold]Rest Sites[/gold], choose a teammate and [gold]Upgrade[/gold] a card of your choice from their deck.",
            "One strike falls, and sparks bloom along both blades.")
    };
}

[HarmonyPatch(typeof(RestSiteOption), "get_Icon")]
internal static class CoSmithOptionIconPatch
{
    private static bool Prefix(RestSiteOption __instance, ref Texture2D __result)
    {
        if (__instance is not CoSmithRestSiteOption)
            return true;

        __result = PreloadManager.Cache.GetTexture2D(ResonantAnvil.IconAssetPath);
        return false;
    }
}
