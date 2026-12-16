using System.Runtime.CompilerServices;
using BusyCampfire.BusyCampfireCode.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace BusyCampfire.BusyCampfireCode.Patches;

/// <summary>
/// Arranges rest-site options according to the player's local UI layout preference:
/// - TwoRowCentered: keeps <= 5 options in vanilla single row; splits 6+ into two centered rows.
/// - CampfireArc: arranges options in an upper arch framing the campfire (double concentric arc for 10+).
/// - AutoScaleSingleRow: preserves the single row and scales down when more than 5 options exist.
/// </summary>
[HarmonyPatch(typeof(NRestSiteRoom), "UpdateRestSiteOptions")]
internal static class RestSiteLayoutPatch
{
    private const int FullSizeOptionCount = 5;
    private const float SingleRowMinimumScale = 0.58f;
    private const float MinButtonScale = 0.58f;
    private const float DefaultButtonWidth = 200f;
    private const float DefaultButtonHeight = 190f;
    private const float VanillaLowDescriptionY = 885f;

    private static readonly ConditionalWeakTable<NRestSiteRoom, RoomLayoutState> RoomStates = new();

    [HarmonyPostfix]
    private static void FitOptionsToScreen(NRestSiteRoom __instance, Control ____choicesContainer)
    {
        if (!GodotObject.IsInstanceValid(__instance) || !GodotObject.IsInstanceValid(____choicesContainer))
            return;

        RoomLayoutState state = EnsureState(__instance, ____choicesContainer);
        ScheduleLayout(__instance, ____choicesContainer, state, requeueContainerSort: false);
    }

    internal static void RefreshCurrentRoom()
    {
        NRestSiteRoom? room = NRestSiteRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room) || !room.IsInsideTree())
            return;

        Control? container = Traverse.Create(room).Field("_choicesContainer").GetValue<Control>();
        if (container == null || !GodotObject.IsInstanceValid(container))
            return;

        RoomLayoutState state = EnsureState(room, container);
        ScheduleLayout(room, container, state, requeueContainerSort: true);
    }

    private static RoomLayoutState EnsureState(NRestSiteRoom room, Control container)
    {
        RoomLayoutState state = RoomStates.GetOrCreateValue(room);
        if (!state.CapturedBaseline)
        {
            Control? description = GetDescription(room);
            if (description != null && GodotObject.IsInstanceValid(description))
            {
                state.VanillaDescriptionY = description.Position.Y;
                state.VanillaDescriptionGlobalY = description.GlobalPosition.Y;
                state.LastAppliedDescriptionY = description.Position.Y;
                state.CapturedBaseline = true;
            }
        }

        if (!state.SignalsConnected)
        {
            state.SignalsConnected = true;
            container.ClipContents = false;

            if (container is Container godotContainer)
            {
                godotContainer.Connect(
                    Container.SignalName.SortChildren,
                    Callable.From(() => OnContainerSorted(room, container, state)));
            }

            container.Connect(
                Control.SignalName.Resized,
                Callable.From(() => ScheduleLayout(room, container, state, requeueContainerSort: false)));
        }

        return state;
    }

    private static void OnContainerSorted(NRestSiteRoom room, Control container, RoomLayoutState state)
    {
        if (state.IsApplying || !GodotObject.IsInstanceValid(room) || !GodotObject.IsInstanceValid(container))
            return;

        if (!BusyCampfireConfig.EnableMod)
            return;

        List<NRestSiteButton> buttons = GetActiveButtons(container);
        if (buttons.Count == 0)
            return;

        RestSiteLayoutMode mode = BusyCampfireConfig.RestSiteLayoutMode;
        if (mode == RestSiteLayoutMode.CampfireArc ||
            (mode == RestSiteLayoutMode.TwoRowCentered && buttons.Count > FullSizeOptionCount))
        {
            ApplyLayout(room, container, state, updateDescriptionPosition: false);
        }
    }

    private static void ScheduleLayout(
        NRestSiteRoom room,
        Control container,
        RoomLayoutState state,
        bool requeueContainerSort)
    {
        int version = ++state.LayoutVersion;
        TaskHelper.RunSafely(ApplyAfterContainerLayout(room, container, state, version, requeueContainerSort));
    }

    private static async Task ApplyAfterContainerLayout(
        NRestSiteRoom room,
        Control container,
        RoomLayoutState state,
        int version,
        bool requeueContainerSort)
    {
        if (!GodotObject.IsInstanceValid(room) || !room.IsInsideTree())
            return;

        if (requeueContainerSort && container is Container godotContainer)
        {
            ResetToVanillaVisuals(container);
            godotContainer.QueueSort();
        }

        // BoxContainer calculates its final size and removes queued-for-deletion children
        // on the following process frame.
        await room.ToSignal(room.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (state.LayoutVersion != version ||
            !GodotObject.IsInstanceValid(room) ||
            !GodotObject.IsInstanceValid(container) ||
            !room.IsInsideTree())
        {
            return;
        }

        ApplyLayout(room, container, state, updateDescriptionPosition: true);
    }

    private static void ApplyLayout(
        NRestSiteRoom room,
        Control container,
        RoomLayoutState state,
        bool updateDescriptionPosition)
    {
        if (state.IsApplying)
            return;

        state.IsApplying = true;
        try
        {
            container.ClipContents = false;
            List<NRestSiteButton> buttons = GetActiveButtons(container);
            if (buttons.Count == 0)
            {
                container.Scale = Vector2.One;
                if (updateDescriptionPosition)
                    RestoreDescriptionPosition(room, state);
                return;
            }

            if (!BusyCampfireConfig.EnableMod)
            {
                ApplyVanillaSingleRow(room, container, buttons, state, updateDescriptionPosition);
                return;
            }

            switch (BusyCampfireConfig.RestSiteLayoutMode)
            {
                case RestSiteLayoutMode.AutoScaleSingleRow:
                    ApplyAutoScaleSingleRow(room, container, buttons, state, updateDescriptionPosition);
                    break;
                case RestSiteLayoutMode.CampfireArc:
                    ApplyCampfireArc(room, container, buttons, state, updateDescriptionPosition);
                    break;
                case RestSiteLayoutMode.TwoRowCentered:
                default:
                    if (buttons.Count <= FullSizeOptionCount)
                        ApplyVanillaSingleRow(room, container, buttons, state, updateDescriptionPosition);
                    else
                        ApplyTwoRowCentered(room, container, buttons, state, updateDescriptionPosition);
                    break;
            }
        }
        finally
        {
            state.IsApplying = false;
        }
    }

    private static void ApplyVanillaSingleRow(
        NRestSiteRoom room,
        Control container,
        List<NRestSiteButton> buttons,
        RoomLayoutState state,
        bool updateDescriptionPosition)
    {
        container.PivotOffset = container.Size * 0.5f;
        container.Scale = Vector2.One;

        foreach (NRestSiteButton button in buttons)
        {
            button.PivotOffset = button.Size * 0.5f;
            button.Scale = Vector2.One;
            button.Rotation = 0f;
        }

        ApplyLinearFocusNeighbors(buttons);
        if (updateDescriptionPosition)
            RestoreDescriptionPosition(room, state);
    }

    private static void ApplyAutoScaleSingleRow(
        NRestSiteRoom room,
        Control container,
        List<NRestSiteButton> buttons,
        RoomLayoutState state,
        bool updateDescriptionPosition)
    {
        foreach (NRestSiteButton button in buttons)
        {
            button.PivotOffset = button.Size * 0.5f;
            button.Scale = Vector2.One;
            button.Rotation = 0f;
        }

        float scale = buttons.Count <= FullSizeOptionCount
            ? 1f
            : Math.Max(SingleRowMinimumScale, (float)FullSizeOptionCount / buttons.Count);

        container.PivotOffset = container.Size * 0.5f;
        container.Scale = Vector2.One * scale;

        ApplyLinearFocusNeighbors(buttons);
        if (updateDescriptionPosition)
            RestoreDescriptionPosition(room, state);
    }

    private static void ApplyTwoRowCentered(
        NRestSiteRoom room,
        Control container,
        List<NRestSiteButton> buttons,
        RoomLayoutState state,
        bool updateDescriptionPosition)
    {
        container.PivotOffset = container.Size * 0.5f;
        container.Scale = Vector2.One;

        int count = buttons.Count;
        int topCount = (count + 1) / 2;
        int bottomCount = count - topCount;
        int maxCols = Math.Max(topCount, bottomCount);

        Vector2 btnSize = MeasureButtonSize(buttons);
        Vector2 vpSize = room.GetViewportRect().Size;
        float minGlobalTopY = GetMinGlobalTopY(room, vpSize);

        float buttonScale = maxCols <= FullSizeOptionCount
            ? 0.88f
            : Math.Max(MinButtonScale, 0.88f * ((float)FullSizeOptionCount / maxCols));

        float maxRowWidth = vpSize.X * 0.86f;
        float desiredStepX = btnSize.X * buttonScale * 1.12f;
        float naturalRowWidth = maxCols > 1
            ? (maxCols - 1) * desiredStepX + btnSize.X * buttonScale
            : btnSize.X * buttonScale;

        if (naturalRowWidth > maxRowWidth && naturalRowWidth > 0f)
        {
            float fitFactor = maxRowWidth / naturalRowWidth;
            buttonScale = Math.Max(MinButtonScale, buttonScale * fitFactor);
            desiredStepX = btnSize.X * buttonScale * 1.10f;
        }

        float scaledH = btnSize.Y * buttonScale;
        float stepY = scaledH * 1.08f;

        float centerX = container.Size.X * 0.5f;
        float baseCenterY = container.Size.Y * 0.5f;
        float minLocalTopCenterY = (minGlobalTopY - container.GlobalPosition.Y) + scaledH * 0.5f;
        float topCenterY = Math.Max(minLocalTopCenterY, baseCenterY - stepY * 0.36f);
        float bottomCenterY = topCenterY + stepY;

        List<NRestSiteButton> topRow = buttons.GetRange(0, topCount);
        List<NRestSiteButton> bottomRow = buttons.GetRange(topCount, bottomCount);

        PlaceHorizontalRow(topRow, centerX, topCenterY, desiredStepX, buttonScale);
        PlaceHorizontalRow(bottomRow, centerX, bottomCenterY, desiredStepX, buttonScale);
        ApplyTwoRowFocusNeighbors(topRow, bottomRow);

        if (updateDescriptionPosition)
        {
            float lowestGlobalBottomY = container.GlobalPosition.Y + bottomCenterY + scaledH * 0.5f;
            AdjustDescriptionPosition(room, state, lowestGlobalBottomY + 22f, vpSize);
        }
    }

    private static void ApplyCampfireArc(
        NRestSiteRoom room,
        Control container,
        List<NRestSiteButton> buttons,
        RoomLayoutState state,
        bool updateDescriptionPosition)
    {
        container.PivotOffset = container.Size * 0.5f;
        container.Scale = Vector2.One;

        int count = buttons.Count;
        if (count == 1)
        {
            ApplyVanillaSingleRow(room, container, buttons, state, updateDescriptionPosition);
            return;
        }

        Vector2 btnSize = MeasureButtonSize(buttons);
        Vector2 vpSize = room.GetViewportRect().Size;
        float minGlobalTopY = GetMinGlobalTopY(room, vpSize);
        float centerX = container.Size.X * 0.5f;
        float baseCenterY = container.Size.Y * 0.5f;

        // Visually center core options (Heal / Smith / Mend) at the apex of the arch and
        // flank them symmetrically with relic options without altering Options indices.
        List<NRestSiteButton> visualOrder = OrderForCampfireArc(buttons);

        if (count <= 9)
        {
            float buttonScale = count switch
            {
                <= 5 => 0.96f,
                6 => 0.90f,
                7 => 0.85f,
                8 => 0.80f,
                _ => 0.76f
            };

            float spanDeg = count switch
            {
                2 => 34f,
                3 => 62f,
                4 => 86f,
                5 => 108f,
                6 => 126f,
                7 => 140f,
                8 => 150f,
                _ => 158f
            };

            float spanRad = Mathf.DegToRad(spanDeg);
            float halfSpan = spanRad * 0.5f;
            float stepAngle = spanRad / (count - 1);

            float maxHalfWidth = Math.Max(140f, vpSize.X * 0.43f - btnSize.X * buttonScale * 0.5f);
            float sinHalfSpan = Math.Max(0.25f, MathF.Sin(halfSpan));
            float maxRadiusX = maxHalfWidth / sinHalfSpan;

            float minChord = btnSize.X * buttonScale * 1.12f;
            float neededRadiusX = minChord / Math.Max(0.15f, 2f * MathF.Sin(stepAngle * 0.5f));
            float radiusX = Math.Clamp(neededRadiusX, btnSize.X * buttonScale * 1.25f, maxRadiusX);

            if (neededRadiusX > maxRadiusX && neededRadiusX > 0f)
            {
                buttonScale = Math.Max(MinButtonScale, buttonScale * (maxRadiusX / neededRadiusX));
                maxHalfWidth = Math.Max(140f, vpSize.X * 0.43f - btnSize.X * buttonScale * 0.5f);
                radiusX = maxHalfWidth / sinHalfSpan;
            }

            float scaledH = btnSize.Y * buttonScale;
            float maxArcDrop = vpSize.Y * 0.22f;
            float radiusY = Math.Min(radiusX * 0.44f, maxArcDrop / Math.Max(0.15f, 1f - MathF.Cos(halfSpan)));
            float drop = radiusY * (1f - MathF.Cos(halfSpan));

            float minApexLocalY = (minGlobalTopY - container.GlobalPosition.Y) + scaledH * 0.5f;
            float apexLocalY = Math.Max(minApexLocalY, baseCenterY - drop * 0.38f);

            PlaceArcRow(visualOrder, centerX, apexLocalY, radiusX, radiusY, spanRad, buttonScale);
            ApplyLinearFocusNeighbors(visualOrder);

            if (updateDescriptionPosition)
            {
                // Single arc leaves the center below the apex open for the description text,
                // while ensuring clearance below the apex button.
                float apexGlobalBottomY = container.GlobalPosition.Y + apexLocalY + scaledH * 0.5f;
                float desiredDescGlobalY = Math.Max(state.VanillaDescriptionGlobalY, apexGlobalBottomY + 26f);
                AdjustDescriptionPosition(room, state, desiredDescGlobalY, vpSize);
            }
            return;
        }

        // 10+ options: split into two concentric upper arcs so every button remains readable,
        // keeping core options centered on the outer (top) arch.
        int outerCount = (count + 1) / 2;
        int innerCount = count - outerCount;
        float dualScale = Math.Clamp(0.76f * (5f / outerCount), MinButtonScale, 0.76f);
        float scaledHeight = btnSize.Y * dualScale;

        float outerSpanRad = Mathf.DegToRad(Math.Min(156f, 118f + outerCount * 6f));
        float innerSpanRad = Mathf.DegToRad(Math.Min(132f, 92f + innerCount * 6f));

        float outerMaxHalfW = Math.Max(180f, vpSize.X * 0.44f - btnSize.X * dualScale * 0.5f);
        float outerRadiusX = outerMaxHalfW / Math.Max(0.3f, MathF.Sin(outerSpanRad * 0.5f));
        float outerRadiusY = Math.Min(outerRadiusX * 0.40f, vpSize.Y * 0.22f);

        float innerRadiusX = outerRadiusX * 0.72f;
        float innerRadiusY = outerRadiusY * 0.74f;

        float minOuterApexLocalY = (minGlobalTopY - container.GlobalPosition.Y) + scaledHeight * 0.5f;
        float outerApexLocalY = Math.Max(minOuterApexLocalY, baseCenterY - scaledHeight * 0.55f);
        float innerApexLocalY = outerApexLocalY + scaledHeight * 1.10f;

        (List<NRestSiteButton> outerRow, List<NRestSiteButton> innerRow) =
            SplitForDualCampfireArc(buttons, outerCount, innerCount);

        PlaceArcRow(outerRow, centerX, outerApexLocalY, outerRadiusX, outerRadiusY, outerSpanRad, dualScale);
        PlaceArcRow(innerRow, centerX, innerApexLocalY, innerRadiusX, innerRadiusY, innerSpanRad, dualScale);
        ApplyTwoRowFocusNeighbors(outerRow, innerRow);

        if (updateDescriptionPosition)
        {
            float innerApexGlobalBottomY = container.GlobalPosition.Y + innerApexLocalY + scaledHeight * 0.5f;
            AdjustDescriptionPosition(room, state, innerApexGlobalBottomY + 26f, vpSize);
        }
    }

    private static List<NRestSiteButton> OrderForCampfireArc(List<NRestSiteButton> buttons)
    {
        List<NRestSiteButton> core = [];
        List<NRestSiteButton> extras = [];
        foreach (NRestSiteButton button in buttons)
        {
            if (IsCoreRestSiteOption(button.Option))
                core.Add(button);
            else
                extras.Add(button);
        }

        if (core.Count == 0 || extras.Count == 0)
            return buttons;

        int leftCount = extras.Count / 2;
        List<NRestSiteButton> ordered = new(buttons.Count);
        ordered.AddRange(extras.GetRange(0, leftCount));
        ordered.AddRange(core);
        ordered.AddRange(extras.GetRange(leftCount, extras.Count - leftCount));
        return ordered;
    }

    private static (List<NRestSiteButton> Outer, List<NRestSiteButton> Inner) SplitForDualCampfireArc(
        List<NRestSiteButton> buttons,
        int outerCount,
        int innerCount)
    {
        List<NRestSiteButton> core = [];
        List<NRestSiteButton> extras = [];
        foreach (NRestSiteButton button in buttons)
        {
            if (IsCoreRestSiteOption(button.Option))
                core.Add(button);
            else
                extras.Add(button);
        }

        int outerExtrasCount = Math.Max(0, outerCount - core.Count);
        List<NRestSiteButton> outerExtras = extras.Take(outerExtrasCount).ToList();
        List<NRestSiteButton> innerRow = extras.Skip(outerExtrasCount).Take(innerCount).ToList();

        int leftCount = outerExtras.Count / 2;
        List<NRestSiteButton> outerRow = new(outerCount);
        outerRow.AddRange(outerExtras.GetRange(0, leftCount));
        outerRow.AddRange(core);
        outerRow.AddRange(outerExtras.GetRange(leftCount, outerExtras.Count - leftCount));
        return (outerRow, innerRow);
    }

    private static bool IsCoreRestSiteOption(RestSiteOption option) =>
        option is HealRestSiteOption or SmithRestSiteOption or MendRestSiteOption;

    private static void PlaceHorizontalRow(
        List<NRestSiteButton> row,
        float centerX,
        float centerY,
        float stepX,
        float scale)
    {
        int count = row.Count;
        for (int index = 0; index < count; index++)
        {
            NRestSiteButton button = row[index];
            float cx = centerX + (index - (count - 1) * 0.5f) * stepX;
            PlaceButtonCentered(button, cx, centerY, scale);
        }
    }

    private static void PlaceArcRow(
        List<NRestSiteButton> row,
        float centerX,
        float apexY,
        float radiusX,
        float radiusY,
        float spanRad,
        float scale)
    {
        int count = row.Count;
        for (int index = 0; index < count; index++)
        {
            float t = count == 1 ? 0.5f : (float)index / (count - 1);
            float theta = (t - 0.5f) * spanRad;
            float cx = centerX + radiusX * MathF.Sin(theta);
            float cy = apexY + radiusY * (1f - MathF.Cos(theta));
            PlaceButtonCentered(row[index], cx, cy, scale);
        }
    }

    private static void PlaceButtonCentered(NRestSiteButton button, float centerX, float centerY, float scale)
    {
        Vector2 size = button.Size;
        button.PivotOffset = size * 0.5f;
        button.Scale = Vector2.One * scale;
        button.Rotation = 0f;
        button.Position = new Vector2(centerX - size.X * 0.5f, centerY - size.Y * 0.5f);
    }

    private static void ApplyLinearFocusNeighbors(List<NRestSiteButton> buttons)
    {
        int count = buttons.Count;
        for (int i = 0; i < count; i++)
        {
            NRestSiteButton current = buttons[i];
            current.FocusNeighborLeft = buttons[(i - 1 + count) % count].GetPath();
            current.FocusNeighborRight = buttons[(i + 1) % count].GetPath();
            current.FocusNeighborTop = current.GetPath();
            current.FocusNeighborBottom = current.GetPath();
        }
    }

    private static void ApplyTwoRowFocusNeighbors(List<NRestSiteButton> topRow, List<NRestSiteButton> bottomRow)
    {
        if (bottomRow.Count == 0)
        {
            ApplyLinearFocusNeighbors(topRow);
            return;
        }

        for (int i = 0; i < topRow.Count; i++)
        {
            NRestSiteButton current = topRow[i];
            current.FocusNeighborLeft = topRow[(i - 1 + topRow.Count) % topRow.Count].GetPath();
            current.FocusNeighborRight = topRow[(i + 1) % topRow.Count].GetPath();
            current.FocusNeighborTop = current.GetPath();
            current.FocusNeighborBottom = bottomRow[MapColumnIndex(i, topRow.Count, bottomRow.Count)].GetPath();
        }

        for (int i = 0; i < bottomRow.Count; i++)
        {
            NRestSiteButton current = bottomRow[i];
            current.FocusNeighborLeft = bottomRow[(i - 1 + bottomRow.Count) % bottomRow.Count].GetPath();
            current.FocusNeighborRight = bottomRow[(i + 1) % bottomRow.Count].GetPath();
            current.FocusNeighborTop = topRow[MapColumnIndex(i, bottomRow.Count, topRow.Count)].GetPath();
            current.FocusNeighborBottom = current.GetPath();
        }
    }

    private static int MapColumnIndex(int index, int sourceCount, int targetCount)
    {
        if (targetCount <= 1 || sourceCount <= 1)
            return 0;

        float ratio = (float)index / (sourceCount - 1);
        return Math.Clamp((int)MathF.Round(ratio * (targetCount - 1)), 0, targetCount - 1);
    }

    private static void AdjustDescriptionPosition(
        NRestSiteRoom room,
        RoomLayoutState state,
        float desiredGlobalY,
        Vector2 vpSize)
    {
        if (!state.CapturedBaseline)
            return;

        Control? description = GetDescription(room);
        if (description == null || !GodotObject.IsInstanceValid(description))
            return;

        float clampedGlobalY = Math.Clamp(
            Math.Max(state.VanillaDescriptionGlobalY, desiredGlobalY),
            state.VanillaDescriptionGlobalY,
            Math.Min(VanillaLowDescriptionY - 30f, vpSize.Y - 120f));

        float targetLocalY = state.VanillaDescriptionY + (clampedGlobalY - state.VanillaDescriptionGlobalY);
        ApplyDescriptionLocalY(room, description, state, targetLocalY);
    }

    private static void RestoreDescriptionPosition(NRestSiteRoom room, RoomLayoutState state)
    {
        if (!state.CapturedBaseline)
            return;

        Control? description = GetDescription(room);
        if (description == null || !GodotObject.IsInstanceValid(description))
            return;

        ApplyDescriptionLocalY(room, description, state, state.VanillaDescriptionY);
    }

    private static void ApplyDescriptionLocalY(
        NRestSiteRoom room,
        Control description,
        RoomLayoutState state,
        float targetLocalY)
    {
        if (MathF.Abs(state.LastAppliedDescriptionY - targetLocalY) < 0.5f &&
            MathF.Abs(description.Position.Y - targetLocalY) < 0.5f)
        {
            return;
        }

        // Keep NRestSiteRoom._originalDescriptionYPos in sync so Mend's
        // AnimateDescriptionDown/Up returns to the adjusted layout baseline.
        Traverse.Create(room).Field("_originalDescriptionYPos").SetValue(targetLocalY);
        description.Position = new Vector2(description.Position.X, targetLocalY);
        state.LastAppliedDescriptionY = targetLocalY;
    }

    private static void ResetToVanillaVisuals(Control container)
    {
        container.Scale = Vector2.One;
        foreach (NRestSiteButton button in GetActiveButtons(container))
        {
            button.Scale = Vector2.One;
            button.Rotation = 0f;
            button.PivotOffset = button.Size * 0.5f;
        }
    }

    private static List<NRestSiteButton> GetActiveButtons(Control container) =>
        container.GetChildren()
            .OfType<NRestSiteButton>()
            .Where(button => GodotObject.IsInstanceValid(button) && !button.IsQueuedForDeletion())
            .ToList();

    private static Vector2 MeasureButtonSize(List<NRestSiteButton> buttons)
    {
        Vector2 size = buttons[0].Size;
        return new Vector2(
            size.X > 10f ? size.X : DefaultButtonWidth,
            size.Y > 10f ? size.Y : DefaultButtonHeight);
    }

    private static float GetMinGlobalTopY(NRestSiteRoom room, Vector2 vpSize)
    {
        Control? header = Traverse.Create(room).Property("Header").GetValue<Control>();
        if (header != null && GodotObject.IsInstanceValid(header))
        {
            Rect2 headerRect = header.GetGlobalRect();
            if (headerRect.Size.Y > 0f)
                return headerRect.End.Y + 14f;
        }

        return vpSize.Y * 0.14f;
    }

    private static Control? GetDescription(NRestSiteRoom room) =>
        Traverse.Create(room).Property("Description").GetValue<Control>();

    private sealed class RoomLayoutState
    {
        public bool SignalsConnected;
        public bool CapturedBaseline;
        public bool IsApplying;
        public int LayoutVersion;
        public float VanillaDescriptionY;
        public float VanillaDescriptionGlobalY;
        public float LastAppliedDescriptionY;
    }
}
