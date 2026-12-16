using BusyCampfire.BusyCampfireCode.Diagnostics;
using BusyCampfire.BusyCampfireCode.Relics;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace BusyCampfire.BusyCampfireCode.RestSite;

/// <summary>
/// Multiplayer Rest Site option granted by Resonant Anvil:
/// 1. The relic owner targets a teammate using the vanilla player-targeting UI.
/// 2. The relic owner chooses one upgradable card from that teammate's deck.
/// 3. Both choices synchronize through vanilla PlayerChoiceSynchronizer so every
///    peer upgrades the exact same card without custom network packets.
/// </summary>
public sealed class CoSmithRestSiteOption : RestSiteOption
{
    private LocString? _description;
    private Player? _target;
    private CardModel? _upgradedCard;

    public override string OptionId => "CO_SMITH";

    public override IEnumerable<string> AssetPaths =>
        [ResonantAnvil.IconAssetPath, .. NCardSmithVfx.AssetPaths];

    public override bool IsEnabled =>
        Owner.RunState.Players.Any(player => player != Owner && player.Deck.UpgradableCardCount > 0);

    public override LocString Description
    {
        get
        {
            if (!IsEnabled)
                return new LocString("rest_site_ui", "OPTION_CO_SMITH.descriptionDisabled");

            if (_description == null)
            {
                _description = new LocString("rest_site_ui", "OPTION_CO_SMITH.description");
                _description.Add("TargetPreview", string.Empty);
            }

            return _description;
        }
    }

    public CoSmithRestSiteOption(Player owner)
        : base(owner)
    {
    }

    public override async Task<bool> OnSelect()
    {
        if (!IsEnabled)
            return false;

        // Stage 1: Owner selects which teammate to upgrade a card for.
        Player? target = await SelectTeammateAsync();
        if (target == null)
            return false;

        List<CardModel> upgradableCards = PileType.Deck.GetPile(target).Cards
            .Where(card => card.IsUpgradable)
            .ToList();
        if (upgradableCards.Count == 0)
            return false;

        // Stage 2: Owner picks one upgradable card from the teammate's deck.
        CardModel? chosenCard = await SelectTeammateCardAsync(target, upgradableCards);
        if (chosenCard == null)
            return false;

        // Stage 3: Upgrade the chosen card (intentionally does NOT trigger Forging Hammer).
        _target = target;
        _upgradedCard = chosenCard;

        CardCmd.Upgrade(chosenCard, CardPreviewStyle.None);
        Owner.GetRelic<ResonantAnvil>()?.Flash();

        if (TestMode.IsOff && LocalContext.IsMe(target))
        {
            NRun.Instance?.GlobalUi.CardPreviewContainer
                .AddChildSafely(NCardSmithVfx.Create([chosenCard]));
        }

        CampfireTestLog.Write(
            Owner,
            "ResonantAnvil/共鸣铁砧",
            $"Target={target.NetId}, Card={chosenCard.Id.Entry}");
        return true;
    }

    public override async Task DoLocalPostSelectVfx(CancellationToken ct = default)
    {
        if (_upgradedCard == null)
            return;

        NRun.Instance?.GlobalUi.CardPreviewContainer
            .AddChildSafely(NCardSmithVfx.Create([_upgradedCard]));
        await Cmd.CustomScaledWait(1f, 2f, ignoreCombatEnd: false, ct);
    }

    public override Task DoRemotePostSelectVfx()
    {
        Player visualPlayer = _target ?? Owner;
        NRestSiteCharacter? character = NRestSiteRoom.Instance?.Characters
            .FirstOrDefault(c => c.Player == visualPlayer);
        NCardSmithVfx? vfx = NCardSmithVfx.Create();
        if (vfx != null && character != null)
        {
            character.AddChildSafely(vfx);
            vfx.Position = Vector2.Zero;
        }

        return Task.CompletedTask;
    }

    private async Task<Player?> SelectTeammateAsync()
    {
        uint choiceId = RunManager.Instance.PlayerChoiceSynchronizer.ReserveChoiceId(Owner);
        Player? target = null;

        if (LocalContext.IsMe(Owner))
        {
            NRestSiteRoom? room = NRestSiteRoom.Instance;
            if (room == null)
            {
                RunManager.Instance.PlayerChoiceSynchronizer.SyncLocalChoice(
                    Owner, choiceId, PlayerChoiceResult.FromPlayerId(null));
                return null;
            }

            room.AnimateDescriptionDown();
            NRestSiteButton? buttonForOption = room.GetButtonForOption(this);
            Vector2 startPosition = buttonForOption != null
                ? buttonForOption.GlobalPosition + buttonForOption.Size * 0.5f
                : room.GetViewportRect().Size * 0.5f;

            bool usingController = NControllerManager.Instance?.IsUsingDirectionalNavigation ?? false;
            NTargetManager targetManager = NTargetManager.Instance;
            targetManager.StartTargeting(
                TargetType.AnyPlayer,
                startPosition,
                usingController ? TargetMode.Controller : TargetMode.ClickMouseToTarget,
                ShouldCancelTargeting,
                AllowHoveringNode);

            if (usingController)
            {
                List<NRestSiteCharacter> validTargets = room.characterAnims
                    .Where(c => c.Player != Owner && c.Player.Deck.UpgradableCardCount > 0)
                    .ToList();
                for (int i = 0; i < validTargets.Count; i++)
                {
                    Control hitbox = validTargets[i].Hitbox;
                    hitbox.SetFocusMode(Control.FocusModeEnum.All);
                    hitbox.FocusNeighborTop = hitbox.GetPath();
                    hitbox.FocusNeighborBottom = hitbox.GetPath();
                    hitbox.FocusNeighborLeft = validTargets[(i - 1 + validTargets.Count) % validTargets.Count].Hitbox.GetPath();
                    hitbox.FocusNeighborRight = validTargets[(i + 1) % validTargets.Count].Hitbox.GetPath();
                }

                validTargets.FirstOrDefault()?.Hitbox.TryGrabFocus();
            }

            Callable hoveredCallable = Callable.From<Node>(OnNodeHovered);
            Callable unhoveredCallable = Callable.From<Node>(OnNodeUnhovered);
            targetManager.Connect(NTargetManager.SignalName.NodeHovered, hoveredCallable);
            targetManager.Connect(NTargetManager.SignalName.NodeUnhovered, unhoveredCallable);

            try
            {
                target = NodeToPlayer(await targetManager.SelectionFinished());
                if (target != null && (target == Owner || target.Deck.UpgradableCardCount == 0))
                    target = null;

                RunManager.Instance.PlayerChoiceSynchronizer.SyncLocalChoice(
                    Owner, choiceId, PlayerChoiceResult.FromPlayerId(target?.NetId));
            }
            finally
            {
                targetManager.Disconnect(NTargetManager.SignalName.NodeHovered, hoveredCallable);
                targetManager.Disconnect(NTargetManager.SignalName.NodeUnhovered, unhoveredCallable);

                if (usingController)
                {
                    foreach (NRestSiteCharacter characterAnim in room.characterAnims)
                        characterAnim.Hitbox.SetFocusMode(Control.FocusModeEnum.None);
                }
            }
        }
        else
        {
            ulong? remotePlayerId = (await RunManager.Instance.PlayerChoiceSynchronizer
                .WaitForRemoteChoice(Owner, choiceId)).AsPlayerId();
            if (remotePlayerId.HasValue)
                target = Owner.RunState.GetPlayer(remotePlayerId.Value);
        }

        NRestSiteRoom.Instance?.AnimateDescriptionUp();
        SetTargetPreview(null);
        NRestSiteRoom.Instance?.GetButtonForOption(this)?.RefreshTextState();
        return target;
    }

    private async Task<CardModel?> SelectTeammateCardAsync(Player target, List<CardModel> upgradableCards)
    {
        uint choiceId = RunManager.Instance.PlayerChoiceSynchronizer.ReserveChoiceId(Owner);

        if (LocalContext.IsMe(Owner) && RunManager.Instance.NetService.Type != NetGameType.Replay)
        {
            LocString prompt = LocString.GetIfExists("rest_site_ui", "OPTION_CO_SMITH.selectPrompt")
                ?? CardSelectorPrefs.UpgradeSelectionPrompt;
            if (prompt.LocEntryKey == "OPTION_CO_SMITH.selectPrompt")
            {
                prompt.Add("Name", PlatformUtil.GetPlayerName(
                    RunManager.Instance.NetService.Platform, target.NetId));
            }

            CardSelectorPrefs prefs = new(prompt, 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true
            };

            NDeckUpgradeSelectScreen screen =
                NDeckUpgradeSelectScreen.ShowScreen(upgradableCards, prefs, Owner.RunState);
            IEnumerable<CardModel> selection = await screen.CardsSelected();
            CardModel? chosen = selection.FirstOrDefault();
            int? chosenIndex = chosen != null ? upgradableCards.IndexOf(chosen) : null;
            if (chosenIndex < 0)
                chosenIndex = null;

            RunManager.Instance.PlayerChoiceSynchronizer.SyncLocalChoice(
                Owner, choiceId, PlayerChoiceResult.FromIndex(chosenIndex));
            return chosen;
        }

        int? remoteIndex = (await RunManager.Instance.PlayerChoiceSynchronizer
            .WaitForRemoteChoice(Owner, choiceId)).AsIndexOrNull();
        if (remoteIndex.HasValue && remoteIndex.Value >= 0 && remoteIndex.Value < upgradableCards.Count)
            return upgradableCards[remoteIndex.Value];

        return null;
    }

    private void OnNodeHovered(Node node)
    {
        Player? player = NodeToPlayer(node);
        if (player == null || player == Owner)
            return;

        SetTargetPreview(player);
        NRestSiteRoom.Instance?.GetButtonForOption(this)?.RefreshTextState();
    }

    private void OnNodeUnhovered(Node _)
    {
        SetTargetPreview(null);
        NRestSiteRoom.Instance?.GetButtonForOption(this)?.RefreshTextState();
    }

    private void SetTargetPreview(Player? target)
    {
        if (!IsEnabled)
            return;

        if (target == null)
        {
            Description.Add("TargetPreview", string.Empty);
            return;
        }

        LocString? preview = LocString.GetIfExists("rest_site_ui", "OPTION_CO_SMITH.targetPreview");
        if (preview == null)
        {
            Description.Add("TargetPreview", string.Empty);
            return;
        }

        preview.Add("Name", PlatformUtil.GetPlayerName(RunManager.Instance.NetService.Platform, target.NetId));
        preview.Add("Count", target.Deck.UpgradableCardCount);
        Description.Add("TargetPreview", preview);
    }

    private static Player? NodeToPlayer(Node? node) => node switch
    {
        NMultiplayerPlayerState playerState => playerState.Player,
        NRestSiteCharacter restCharacter => restCharacter.Player,
        _ => null
    };

    private static bool ShouldCancelTargeting() =>
        (NOverlayStack.Instance?.ScreenCount ?? 0) > 0 || (NCapstoneContainer.Instance?.InUse ?? false);

    private static bool AllowHoveringNode(Node node)
    {
        Player? player = NodeToPlayer(node);
        return player != null && !LocalContext.IsMe(player) && player.Deck.UpgradableCardCount > 0;
    }
}
