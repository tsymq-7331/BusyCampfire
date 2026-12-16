# 更新日志 / Changelog

## v1.0.5

### 中文

- 新增多人专属罕见遗物 **共鸣铁砧（Resonant Anvil）**：
  - 仅在多人模式进入共享遗物池，可从宝箱、精英掉落、商店与常规遗物奖励中获得；单人模式不会刷出。
  - 在营火新增「共鸣锻造」选项，由遗物主人拉箭头选定队友并在自己屏幕上从该队友牌组中挑选 1 张可升级的牌为其升级（支持取消，全流程走原版联机同步，不打断队友当前界面；为保持平衡不联动锻造锤附魔）。
  - 新增自定义遗物图标并加入 `busycampfire_test` 一键测试指令。
- 同步更新 Mod 程序集版本与 Manifest 版本号至 `1.0.5`，最低游戏版本保持 `0.114.0`。

### English

- Added a new multiplayer-only Uncommon relic, **Resonant Anvil**:
  - Appears in the shared relic pool only in multiplayer runs (obtainable from treasure chests, elites, shops, and standard relic rewards; never appears in single-player).
  - Grants the **Co-Smith** Rest Site option, letting the relic owner target a teammate and pick 1 upgradable card from that teammate's deck on their own screen (cancelable, synced via native `PlayerChoiceSynchronizer`, never interrupts teammates' UI, and intentionally does not trigger Forging Hammer).
  - Includes a custom relic icon and is added to the `busycampfire_test` console command.
- Updated both assembly and manifest versions to `1.0.5` while keeping the minimum game version at `0.114.0`.

## v1.0.4

### 中文

- 针对《杀戮尖塔 2》`v0.115.0` 使用最新游戏程序集（`sts2.dll`）重新编译并完成全量 Harmony Hook、游戏 API 与附魔池兼容性排查。
- 升级营火界面布局优化，在模组设置中新增纯本地视觉选项“营火选项布局”（带中英文悬停说明，支持在营火内实时切换，不影响多人同步）：
  - **双排居中（推荐默认）**：超过 5 个选项自动拆为两排居中并支持上下左右手柄导航；
  - **篝火上方弧形环绕**：核心选项居中于篝火上方拱弧、遗物选项对称排布两侧（10+ 选项自动展开为双层同心弧），避开下方角色与多人治疗选目标区域；
  - **自动缩放单排**：保留原有单排缩放样式。
- 新增多项局内提示与细节打磨：
  - **南瓜蜡烛**遗物说明与“添火”选项悬停时实时显示当前/添火后的能量加成与剩余场次；
  - **多人治疗（Mend）**与**锻造（Smith）**悬停时分别列出当前持有的联动治疗遗物与锻造锤附魔预览；
  - **异鸟宝宝蛋**每营火限次状态改为 `SavedSpireField` 持久化存储，修复 SL 重进可重复孵化及跨局内存引用问题；
  - 对齐**皇家枕头**中英文文案，明确主动治疗队友时为治疗者自己回复 15 点生命。
- 新增 `BusyCampfire/tools/release.ps1` 一键发布脚本、`verify_busycampfire.mjs` 校验脚本及 `.agents` 项目约定文档。
- 同步更新 Mod 程序集版本与 Manifest 版本号至 `1.0.4`，保留最低游戏版本 `0.114.0`。

### English

- Recompiled and audited all Harmony hooks, game APIs, and the vanilla enchantment pool against Slay the Spire 2 `v0.115.0` (`sts2.dll`).
- Upgraded the Rest Site UI layout with a new local visual preference (`Rest Site Option Layout`, with localized hover tips, live switching, and full multiplayer safety):
  - **Two-Row Centered (Recommended default)**: splits 6+ options into two centered rows with full directional controller navigation;
  - **Campfire Upper Arc**: centers core options along an upper arch above the campfire with relic options flanking symmetrically (expanding to dual concentric arcs for 10+ options), keeping characters and multiplayer Mend targeting unobstructed;
  - **Auto-Scale Single Row**: retains the classic single-row auto-scaling behavior.
- Added in-run clarity and reliability fixes:
  - Live active/next-kindle Energy bonus and remaining combat readout on **Pumpkin Candle** and the **Kindle** Rest Site option;
  - Dynamic hover previews on **Mend** (listing triggered healer relics) and **Smith** (showing **Forging Hammer** enchantment bonus);
  - Persisted per-Rest-Site **Hatch** usage via `SavedSpireField` to prevent save/reload reuse and static `Player` reference retention;
  - Clarified **Regal Pillow** descriptions to match its healer self-heal (+15 HP) on Mend.
- Added `BusyCampfire/tools/release.ps1`, `verify_busycampfire.mjs`, and `.agents` project rules/workflows.
- Updated both the internal assembly version and mod manifest version to `1.0.4` while retaining the minimum game version `0.114.0`.

## v1.0.3

### 中文

- 适配新版异鸟宝宝蛋与 Byrdpip 进化流程：孵化后获得 Byrdpip，并将蛋转化为“异鸟俯冲”。
- 重复孵化会继续补充俯冲牌，同时保留原版“打出 6 张异鸟俯冲后在营火进化”的进度，不再占用或替换进化选项。
- Byrdpip 进化成 Byrdine 后停止重新解锁孵化，避免同时获得雏鸟与成鸟遗物。
- 修正中英文孵化选项中把俯冲牌误写成 Byrdpip 或侍从数量的说明。
- 因使用新版 Byrdine 进化接口，最低游戏版本调整为 `0.114.0`；旧分支玩家请继续使用 `v1.0.2`。

### English

- Updated Hatch behavior for the revised Byrdonis Egg and Byrdpip evolution flow: hatching now grants Byrdpip and transforms Eggs into Byrd Swoop cards.
- Repeated Hatching continues to add Byrd Swoop cards while preserving the native evolution progress after playing Byrd Swoop 6 times.
- Hatching is no longer re-enabled after Byrdpip evolves into Byrdine, preventing the baby and adult bird relics from coexisting.
- Corrected the English and Chinese Hatch descriptions that incorrectly described Byrd Swoop cards as Byrdpip cards or servant counts.
- Raised the minimum game version to `0.114.0` because the update uses the new Byrdine evolution API; players on older branches should continue using `v1.0.2`.

## v1.0.2

### 中文

- 针对《杀戮尖塔 2》Steam beta `v0.114.0` 使用最新游戏程序集重新编译。
- 使用新版本程序集完成构建和资源包生成，现有营火、遗物、设置及多人补丁均可正常编译。
- 保留最低游戏版本 `0.107.0`，继续兼容 Steam 主分支玩家。

### English

- Recompiled against the latest game assemblies for the Slay the Spire 2 Steam beta `v0.114.0`.
- Built and packed the mod successfully with the updated assemblies; the existing Rest Site, relic, settings, and multiplayer patches all compile.
- Kept the minimum game version at `0.107.0` to retain compatibility with players on the Steam main branch.

## v1.0.1

### 中文

- 针对《杀戮尖塔 2》Steam beta `v0.111.0` 使用最新游戏程序集重新编译。
- 验证现有营火、遗物、设置和多人补丁在新版本中仍可正常编译加载。
- 保留最低游戏版本 `0.107.0`，继续兼容 Steam 主分支玩家。

### English

- Recompiled against the latest game assemblies for the Slay the Spire 2 Steam beta `v0.111.0`.
- Verified that the current Rest Site, relic, settings, and multiplayer patches still compile and load against the update.
- Kept the minimum game version at `0.107.0` to retain compatibility with players on the Steam main branch.

## v1.0.0

### 中文

- 发布首个正式稳定版本。
- 新增中英文模组设置；微型帐篷商店权重仅单人可调，多人固定为 3 倍以避免配置不同导致不同步。
- 切肉刀的烹饪仍移除 2 张牌，获得的最大生命由原版 5 点提高到 9 点，并加入一键测试遗物指令。
- 恢复佩尔的增生组织与克隆的原版逻辑，每个营火只能使用一次。
- 移除铲子挖掘后的额外事件、自定义“结束火堆”按钮及相关房间切换补丁，恢复原版挖掘奖励和多人流程。
- 锻造锤仅在正常锻造未附魔牌后添加一个适用的原版正面附魔，并修复重复锻造问题。
- 营火选项过多时自动缩放并保持在屏幕内。
- 完成多人同步、重连、异鸟宝宝蛋和主要营火遗物的实机验证。

### English

- Released the first stable version.
- Added English and Simplified Chinese settings. Miniature Tent shop weight is configurable only in single-player and fixed at 3x in multiplayer to prevent configuration-based desyncs.
- Meat Cleaver's Cook still removes 2 cards and now grants 9 Max HP instead of the vanilla 5; Meat Cleaver is also included in the one-command relic test.
- Restored vanilla Pael's Growth and Clone behavior, limited to one use per Rest Site.
- Removed the extra post-Dig event, custom Finish Campfire button, and related room-transition patches, restoring vanilla Dig rewards and multiplayer flow.
- Forging Hammer grants one applicable vanilla positive enchantment only after normally Smithing an unenchanted card, with repeated Smithing fixed.
- Rest Site options automatically scale to remain on screen when many are present.
- Completed real multiplayer synchronization, reconnection, Byrdonis Egg, and core Rest Site relic testing.

## v0.9.7-alpha

### 中文

- 移除铲子挖掘后的额外事件与自定义“结束火堆”流程，恢复原版挖掘奖励和原版多人房间切换，以消除黑屏与同步风险。
- 移除 MultiEnchantmentMod 的特殊兼容层，避免兼容异常破坏原版锻造流程。
- 锻造锤现在只在正常锻造未附魔牌后添加一个原版附魔。
- 修复兼容异常导致锻造选项未被消耗、可以在同一营火无限锻造的问题。

### English

- Removed the extra post-Dig event and custom Finish Campfire flow, restoring vanilla Dig rewards and multiplayer room transitions to eliminate black-screen and desync risks.
- Removed the special MultiEnchantmentMod integration to prevent compatibility failures from breaking vanilla Smithing.
- Forging Hammer now adds one vanilla enchantment only after normally Smithing an unenchanted card.
- Fixed the Smith option remaining available indefinitely after a compatibility exception.

## v0.9.6-alpha

### 中文

- 增加独立的“结束火堆”按钮，打开地图不再自动视为结束营火。
- 铲子额外事件会等待所有玩家结束火堆后再触发。
- 非共享铲子事件会等待所有玩家分别完成，期间禁止进入地图或下一房间。
- 修复全员选择下一房间时连续触发两个房间的问题。
- 修复一名玩家仍在处理事件时，其他玩家前进导致的多人黑屏和状态分歧。
- 移除重复发送的营火结束同步消息。
- 明确铲子额外事件不触发活动星图，活动星图继续遵循原版问号房规则。
- 营火选项超过五个时自动缩放并保持居中。
- 新增 `busycampfire_test` 控制台命令，一次添加全部火堆测试遗物。
- 修正锻造锤的原版附魔数值范围。
- 更新中英文遗物说明和营火选项说明。
- 删除不属于 BusyCampfire 的新塔计划、预计伤害、计时与通用便利功能。

### English

- Added a dedicated “Finish Campfire” button; opening the map no longer automatically finishes the rest site.
- Shovel bonus events now wait until every player has finished the campfire.
- Non-shared Shovel events wait for every player to finish before enabling the map or next-room transition.
- Fixed two rooms being triggered when the party selected the next room together.
- Fixed multiplayer black screens and state divergence when one player moved on while another was still resolving the event.
- Removed the duplicate rest-site completion message.
- Shovel bonus events no longer trigger Planisphere; Planisphere continues to follow vanilla unknown-room rules.
- Rest-site options automatically scale and remain centered when more than five are present.
- Added the `busycampfire_test` console command to grant all campfire testing relics at once.
- Corrected Forging Hammer enchantment amounts to use vanilla values.
- Updated English and Chinese relic and rest-site descriptions.
- Removed unrelated Spire planning, incoming-damage, timer and general quality-of-life features.
