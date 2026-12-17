# Maintaining this fork

This fork targets .NET 10 LTS and aligns the used protocol models with the official Android client **5.4.2**. Legacy response members are retained so old logs and data remain readable. MiningQuest, web-store, EventPortal, UnionMission, EmberCollection, GachaRecycle and ShardReversion definitions provide protocol coverage; they do not enable automatic spending or event entry. UnionMission is the guild points/ranking event 「団結ミッション」 ([official anniversary news](https://boi.jp/news/261015o.html)).

## Build and verify

Install the .NET 10 SDK selected by `global.json`, then run:

```sh
dotnet build MementoMori.WebUI/MementoMori.WebUI.csproj -c Release
dotnet run --project tests/RegressionChecks/RegressionChecks.csproj -c Release
dotnet build MementoMori.AssetDownloader/MementoMori.AssetDownloader.csproj -c Release
docker build -f MementoMori.WebUI/Dockerfile -t mementomori-webui:local .
```

The regression executable runs offline. It checks account selection, logout/deletion races, login preferences and backoff, request cancellation and version retry limits, wire-format compatibility, master integrity, configuration permissions, and chat routing/delivery/cancellation.

GitHub Actions runs these checks on pushes and pull requests. Pushes to `master` publish the rolling Docker image `ghcr.io/<owner>/<repository>:dev`. Pushing a `v*` release tag runs the full release pipeline: multi-arch Docker images (semver tags + `:latest`, with `VERSION` passed into `Dockerfile`), self-contained single-file desktop archives (`win-x64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`, each bundled with launcher/updater scripts and verified for static-asset manifest + `--version`), the signed Android APK (`io.github.lyaurora.mementomorihelper`, skipped with a warning if `KEYSTORE_BASE64_ENCODED` / `KEYSTORE_PASSWORD` secrets are unset), and a single aggregated GitHub Release with `SHA256SUMS.txt` and auto-generated notes. `publish-android.yml` also allows manual Android APK builds on demand. Note that desktop single-file publishing must use `IncludeNativeLibrariesForSelfExtract=true` (not `IncludeAllContentForSelfExtract=true`) so `AppContext.BaseDirectory` stays next to `MementoMori.WebUI.staticwebassets.endpoints.json` and `wwwroot/`.

## Game updates

There are three separate versions:

- `AuthOption.AppVersion` is refreshed from the official download page. A request rejected for requiring an update is retried once with that version.
- Master files are refreshed on startup and hourly. Changed files are staged, hash-checked and deserialized before replacement. Tables without a local file read as empty; failed reloads retain the previous data and ID index. Existing text data remains available if a replacement fails. Non-English `TextResourceTable` loads fill missing or blank entries from `TextResourceEnUsMB` when available, and reload when `TextResourceEnUsMB` updates.
- C# protocol definitions and business rules require a reviewed source update. Downloading Master files does not update these definitions.

For a client update, compare the official client's properties, MessagePack keys and enum numeric values with `MementoMori.Ortega`, then trace affected calls in `MementoMori/Funcs`. Preserve explicit numeric keys and update serialization constructors and copy methods. Do not import unused client UI code or assume a new enum implements a new game feature. The step-by-step workflow and its scripts (fetch, dump, enum/class diff, apply) are in [tools/protocol-sync/README.md](../tools/protocol-sync/README.md).

When MagicOnion sender/receiver interfaces change, regenerate the existing proxy with its matching tool version:

```sh
dotnet tool install MagicOnion.Generator --version 5.1.8 --tool-path /tmp/mementomori-moc
DOTNET_ROLL_FORWARD=Major /tmp/mementomori-moc/dotnet-moc \
  -i MementoMori.Ortega/MementoMori.Ortega.csproj \
  -o MementoMori.Ortega/Share/MagicOnionShare/Interfaces/Sender/OrtegaSenderClient.cs
```

The 4.22.0 sync includes shop language and banner fields, user/notice/gacha responses, battle effect details, guild recruitment, new real-time callbacks, and additional Master models. GvG notifications without UI consumers are accepted without activating new behavior.

The 5.0.0 sync adds guild-note attachments at `ChatInfo` key 17, the note-sharing timestamp map and its sparse updates, guild event response fields, related permissions/error codes, Japanese character/music search keywords, and the GuildNote/UnionMission HTTP models. Existing hub methods and numeric keys are unchanged, so the generated MagicOnion proxy is retained. `UnionMissionClassMB` and `UnionMissionEventMB` have models/tables ready for future Master publication; their current absence does not prevent other tables from loading.

## Chat

The left-menu **聊天** page supports World, Guild, SvS, Block and private conversations. `Block` is the cross-world guild-battle channel, not the blocked-player list. The page shares one MagicOnion connection per account, starts it only after interactive rendering, and releases it when the last chat component is disposed (browser disconnects use Blazor's circuit retention). Logout/world changes cancel pending work and clear cached messages. Transport failures retry after 5, 10, 20, 40, then 60 seconds; rejected authentication requires reconnecting or logging in again.

All 16 `chat/*` HTTP request/response pairs were checked against the official 5.0.0 metadata, together with the three guild-survey list/detail/vote APIs. The UI exposes private contacts/history (including older messages), friend/guild/world player selection, guild announcements, reactions and reaction details, complete guild-survey results and voting, shared battle-log download/forwarding, and font settings. Registering an announcement requires the game's guild-rank permission and one's own ordinary guild message. Veterans (老成员／资深成员), leaders, sub-leaders and commanders have this permission; ordinary members do not. Veterans can remove their own announcements; deleting other players' announcements requires the stronger deletion permission. Shared playlists, guild recruitment and guild notes render their attached information. Game permissions, mute restrictions and rate limits still apply.

**显示设置** adjusts web text from 12–24 px and message stickers from 24–96 px in 1 px steps. Defaults are 16/48 px; preferences stay in the browser's local storage. The separate game-font control preserves the existing balloon/background settings and uses the game's four supported sizes. Chat scripts use fingerprinted asset URLs so an image update cannot leave an old module in the browser cache.

The browser remembers the last chat channel separately for each account, including after navigation or reload. On a fresh browser connection the conversation appears after preferences load, without briefly showing World first; within the same browser session, cached preferences render the selected channel immediately. It does not restore a private recipient or store message content. The sticker button sits immediately left of **发送**. Its fixed-size panel sits beside wide conversations and below the composer in narrow ones, keeping the input usable while switching categories or inserting multiple stickers.

The picker contains the official 41 stickers, including character stickers 1013/1014, with character stickers enabled by owned `ItemType.ChatEmoticon` items. Clicking inserts a token and shows a preview; it does not send immediately. The atlas, all sprite coordinates and four reaction icons come from the 5.0.0 client and are updated together. Messages and announcements share the same reaction component, including live updates for pinned messages outside the recent-history window. Only existing reactions display counters; the add-reaction menu offers four types. Selecting one's current reaction sends `ChatReactionType.None` to cancel it. The retained `CanReact` wire field and `switchChatReactionOption` contract are legacy: the 4.22.0 client no longer uses that flag to gate ordinary reactions, so the UI does not expose that switch. System messages resolve nested text-resource keys, and message content is HTML-escaped.

Reaction pickers are instantiated only when opened. Closed messages do not register hidden popovers or perform their JavaScript setup on every guild-channel visit. Initial channel and appearance reads run together; subsequent navigation uses circuit-local state rather than waiting for browser storage again.

In the Guild channel, **公告、投票与笔记** opens the existing panel with a **笔记** tab. It supports viewing, creating, editing, deleting, ordering, sharing and reacting to guild notes, with the game's limits of 10 notes, 20 title characters and 2,000 body characters. Leaders, sub-leaders, commanders and veterans can create/share; sorting and deleting another author's note require one of the first three roles. Veterans may delete their own notes. Editing is author-only, as in the 5.0 client. Deletion asks for confirmation. Sorting/deletion sends the original and desired ID lists so the server can reject concurrent changes. Failed edits retain the draft; switching accounts, logging out or leaving the guild clears note state. These actions are manual and server permissions/rejections remain authoritative.

Player avatars reuse the configured asset service. Negative avatar IDs encode special icons: clear the sign bit, resolve `SpecialIconItemMB`, and use its character/icon resource path. Unknown or unavailable images fall back to a name initial. Frames and message bubbles use the WebUI theme. System notices, date separators, announcement cards and vote results have distinct, compact layouts; all panels can be collapsed again.

Chat images are bundled locally. To update them from another official client, install `UnityPy` and `Pillow` in an isolated Python environment and run `python tools/update-chat-emoticons.py <game-version>`. This reads only the APK catalog and required bundles, validates CRCs, and regenerates the atlas/rectangles/reaction images. Review the resulting art and remove superseded versioned image files when committing an update.

Public messages wait for the server's matching echo or error. Private messages use `chat/sendPrivateMessage`; a successful HTTP response confirms delivery even if the following history refresh fails. Sends are not automatically replayed after disconnects/timeouts. The composer retains failed drafts, uses the game's 80-character limit, and submits with the send button or Ctrl+Enter. Private notifications refresh the contact list and only read conversations currently open in a chat page. There is no periodic chat-history polling.

Each conversation keeps at most 200 messages in memory. Server history and reconnect events are deduplicated by sender/timestamp, blocked players are filtered, and reaction cancellation is applied. Message text is HTML-escaped. Nothing stores chat content in files or logs. Chat shopping and playlist management remain separate game features.

With Playwright available, `node tests/check-chat-ui.cjs http://127.0.0.1:5290` verifies controls using a logged-in guild account. It opens existing private conversations (marking those messages read), checks channel/appearance persistence, sticker placement and previews, and opens the reaction picker. It never sends chat, submits votes or changes announcements. Offline regression checks cover the send/reaction request paths and cancellation without contacting the game.

## WebUI appearance

The shared UI uses warm paper tones with an orange accent. On wide screens, Home places quick actions, execution output and notices in three columns; categories in inventory, equipment and shops remain directly visible and wrap when space is limited. Quantity dialogs accept typed counts as well as the slider, validate the allowed range, and keep failed actions retryable. Switching accounts or leaving the originating page cancels pending purchase, item-use and draw confirmations.

The app-bar **外观模式** menu offers **跟随系统**, **浅色** and **深色**. New browsers follow the system automatically; changes to the system preference apply immediately while that mode is selected. Explicit light/dark choices override the system and persist in browser storage. The shared MudBlazor palette controls page backgrounds, navigation, cards, menus, chat and native inputs; dark mode uses distinct background/surface levels and readable text and action colors. Both palettes are rendered during prerender, with the dark palette scoped to the document's theme attribute. The small fingerprinted `theme.js` script chooses the palette in the document head, so initial rendering and system changes do not wait for a Blazor connection.

Enhanced navigation reapplies the current browser theme after Blazor patches the document, including sidebar clicks before the interactive connection is ready.

The UI uses MudBlazor 9.14. `Program.cs` sets `PopoverOptions.ModalOverlay` and `OverflowBehavior.FlipOnOpen` globally to keep the 7.15 popover behavior (a click outside only closes the menu), and `site.css` targets the v9 DOM, so re-check those selectors and the dropdowns when upgrading MudBlazor.

README screenshots (`images/intro*.png`) come from a test account. Before capturing, mask player IDs, comments, transfer and friend codes, other players' names and avatars, and chat text.

`node tests/check-theme-ui.cjs http://127.0.0.1:5290` checks the palette before Blazor starts, early sidebar navigation, system changes, manual overrides, reload persistence, dark text contrast, mobile controls and storage-denied fallback. It uses Playwright and does not invoke game actions.

## Performance checks

Master tables build an ID index on load and publish the array and index together. Lookups preserve the original first-match behavior and array ordering; an invalid reload leaves the previous snapshot intact. The read-only game master objects are shared by the array and index. To compare indexed lookups with the old array scan using local public master data:

```sh
dotnet run --project tests/RegressionChecks/RegressionChecks.csproj -c Release -- --benchmark-master /path/to/Master
```

Home notices, shop lists and gacha lists load after the page becomes interactive, avoiding duplicate game requests during prerender and hydration. Leaving the page or switching accounts cancels outstanding reads. Shop and gacha data remain freshly requested; game request pacing and purchase/draw behavior are preserved. The unused Markdown package and its global browser assets were removed.

With a logged-in account, `node tests/check-pages-ui.cjs http://127.0.0.1:5290` checks all eight navigation entries, character selection, inventory/shop tabs and draw details. It does not purchase, summon, spend inventory, start jobs or delete logs. Run the chat and theme checks alongside it after deployment. Browser timing and server CPU/GC measurements should be compared using the same account, network latency and cache state; a master-lookup microbenchmark is not a whole-page speedup.

## Runtime behavior

Daily and hourly jobs claim unlocked character-memory rewards (controlled by `AutoJob.AutoReadMemories`, default on), Guild Raid battles (`AutoJob.AutoGuildRaid`, default on), popularity-vote cumulative rewards (when the event icon/banner is present), bulk gear-synchro mission rewards (once unlocked), and optional Book Sort event auto-cleaning (`AutoJob.AutoBookSort`, default off; per-account `PlayerOption.BookSort` controls multi-cell item usage and per-tier bonus floor reward selection or manual pause, and can also be triggered manually from Home). Tower of Infinity sweeps only request remaining daily free attempts (`3 - TodayBattleCount`) and log an error if diamonds drop. Shop loading and auto-buy treat `weeklyTopics/getWeeklyTopicsInfo` as optional so regular tabs still work when unavailable. Fountain rewards fall back to individual claims when the account has not unlocked Claim All, and manual refresh fetches the current task list first. Temple of Illusions (Local Raid) supports per-account timeouts (`JoinWaitMinutes`, `RoomWaitMinutes` to leave unstarted rooms, `MaxTaskMinutes`), optional solo-host fallback (`HostWhenNoRoom`, off by default) with configurable `MaxSoloLosses`, optional lower-quest step-down (`DropToLowerQuest` / `LowerQuestAfterMinutes`), and pinned `QuestLevel`. Pending joins stop when a room is found or the connection closes. The Battle Log page renders native per-unit damage/taken/healed/HP summaries locally (falling back cleanly when skipped enemy tables are absent) and opens the external `BattleLogViewerUrl` replay iframe on demand. The Guild page displays guild stats, sorted members, Guild Tree progress, open Guild Raid bosses with top-5 damage rankings, and Local/Global GvG status with quick action triggers. Clicking a player avatar or name in Chat or Guild opens `PlayerInfoDialog` (backed by `user/getPlayerInfo`, `friend/getFriendStatus`, friend request/reply/remove, `friend/updateBlockList`, and private-chat handoff).

Optional reverse-proxy sub-path hosting is controlled by `PathBase` (e.g. `PathBase=/mm`), which sets ASP.NET Core's path base, dynamic `<base href>`, and `/assets` cache prefix together while keeping `/healthz` reachable directly. The Android MAUI build (`MementoMori.Maui`) applies Android 15 Edge-to-Edge window insets on the outer content container, syncs status/navigation bar appearance with the WebUI theme via `PlatformThemeSync`, and runs `KeepAliveService` (`specialUse` foreground service with a Stop notification action) so scheduled automation survives backgrounding.

Failed automatic login retries after 1, 2, 4, 8, then 15 minutes, capped at 15 minutes. The scheduler checks once per minute; manual login bypasses this delay. Explicit logout stops automatic login for that process lifetime. Re-login does not rewrite the selected automatic-login world.

Settings shows each scheduled task's last start/end time, result and error. This is the latest in-memory result, reset when the process restarts. A failed action can be reported as partial failure while subsequent daily actions continue. Account selection belongs to each browser session; account data and scheduled work remain shared.

Home **执行输出** keeps the newest 100 entries, each with a time and an error flag (`LogEntry`), and provides a header Clear action (`ClearLogs`). When no account is configured yet (`CurrentUserId <= 0`), Home shows an onboarding info banner linking directly to Settings instead of the login-required warning. The network layer no longer writes API errors there: `ApiErrorException` carries the API path, and whoever handles the exception logs one line. Only exceptions that reach the catch-all in `ExecuteQuickAction` or `AutoDungeonBattle` become red lines with the path. Code that catches `ApiErrorException` and should tell the user must therefore log it itself.

The log-in banners on Home, Character, Items, Shop and Gacha are computed from the live `LoginOk`/`Logining` state, and these pages reload their data once a login succeeds, so no refresh is needed.

Each account's device id (`OrtegaUuid`) is stored per account in `appsettings.user.json` so it stays the same across restarts, and the UI language choice persists in `GameConfig.Language`. Growth history is one `GrowthHistory/<UserId>.jsonl` file per account under the configuration directory; reads are cached in memory per account, snapshots are recorded post-merge, and once a file passes 2 MB it retains all `Snapshot` entries within 90 days plus the last 5000 detail lines (the UI dialog paginates 200 items at a time). Startup and hourly refreshes skip the three large unread enemy tables (`AutoBattleEnemyMB`, `BossBattleEnemyMB`, `TowerBattleEnemyMB`) and hourly refreshes only reload changed tables.

The 5.2.0 sync adds `MissionTransitionDestinationType.WebStoreGuidanceGetWebCrystal = 604`, the `eventPortal/getEventPortal` request/response models so limited login bonuses and event missions hosted inside EventPortal / SubEventPortal are discovered automatically, and `LimitedEventType.BountyQuestRewardBonus` 2× detection for Fountain of Prayers refreshes.

The 5.3.0 sync adds `WebStoreDescriptionDialogDisplayType` (`None = 0`, `Link = 1`, `NoLink = 2`) on `ShopBannerInfo` and `ShopProductWebStoreGuidancePanel`. Existing Master tables (149), `ErrorCode` values (1153), numeric-keyed DTOs, chat stickers (41) and MagicOnion hub interfaces are unchanged; client-side age-assurance error codes remain unported. `tools/protocol-sync/fetch.py` also detects the UTF-16 BOM used by official `vars.js`.

The 5.4.1 sync (`global-metadata.dat` SHA-256 `d13b8386642590e23faabfda580c402c3bcccf0f1265c90716612d9cb0d8fc55`, `lib/arm64-v8a/libil2cpp.so` SHA-256 `ec3211765859b6f41c8616254a3832fff5705a9c7cabf172ad51d176bdb0f678`) adds the Star element (`ElementType.Star = 7`, `ElementClassificationType.StarElement = 3`, `RewardMostElementType.Star = 7` with `Even = 8`, `RankUpType.DefaultElement = 3` / `Item = 4`, `GachaSelectListType.StarElementTypePickUp = 6`), EmberCollection (`EmberCollectionMB`, `UserSyncData.EmberCollectionSyncData`, `emberCollection/getInfo`, `emberCollection/receiveReward`, `ShopProductEmberCollection`/`ShopProductEmberPack`), GachaRecycle & ShardReversion (`gacha/exchangeRecyclePoint`, `gacha/buyRecyclePointTradeCount`, `character/shardReversion`, `item/bulkUseItem`, `equipment/exchangeStarMaterial`, `RecyclePointInfo`, `ItemSideResult`, `PresentResultItem`, and auto-reversion / result fields on `DrawRequest`/`DrawResponse`/`OpenTreasureChestRequest`/`GachaResultItem`/`ReceiveItemResponse`), FunctionTicket support (`ItemType.StarMaterial = 53`, `FunctionTicket = 55`, `RecyclePoint = 58`, `QuestQuickExecuteType.Ticket = 2`, `TradeShopTabMB.ManualUpdateItem`, `TicketFrameCount` on box/level-link DTOs), `FeatureRedirectSettingsMB`, `CharacterMB.IsCollaborationCharacter`, `CharacterRankUpMaterialMB.MaterialRankItem`, 18 new `ErrorCode` values, and matching UI compatibility on Character, Items, and Gacha pages (`AutoRankUpCharacter` skips Star-element characters). Existing numeric-keyed DTOs, chat stickers (41), and MagicOnion hub interfaces (41 sender / 38 receiver methods) are unchanged; client-local enums remain unported.

The 5.4.2 sync check (`global-metadata.dat` SHA-256 `a29a23656cebb5369eec15cb07e032ac1068c73300501885c951a91de3769b88`, `lib/arm64-v8a/libil2cpp.so` SHA-256 `89824954b11e5214ca5733fe5684e6cebe951b81213757e92d12831d6b325bb4`) confirms no wire protocol changes over 5.4.1: ported DTOs, `UserSyncData` (80 fields), Master tables (151), `ErrorCode` values (1171), `OrtegaApi` routes (495), chat stickers (41), and MagicOnion hub interfaces (41 sender / 38 receiver methods) are all unchanged; only default `AppVersion` and documentation are updated.

`GET /healthz` reports process readiness after initial Master loading. It does not assert that every account logged in or every game task succeeded; use the account/task status for that.

After deploying, run `python3 tests/check-webui.py http://127.0.0.1:5290` and check a menu or theme toggle in a browser. HTTP 200 for the HTML page alone does not verify Blazor interactivity. Framework scripts use the static-asset manifest and fingerprinted URLs. ASP.NET data-protection keys are persisted under the configuration directory so redeployments retain the cookie encryption keys.

Set `ConfigDirectory` to mount a writable configuration directory, as in the compose example. Saves keep a `.bak` copy and preserve file permissions. `GameConfig.AssetsUrl` and `GameConfig.BattleLogViewerUrl` can be changed in Settings. `AssetsUrl` still defaults to the upstream server, so all images, including the character plate background in the icon CSS, go through the `/assets` disk cache and keep working from local copies when it is down. The public AuthToken comes from the same server and is cached with its game version. If fetching fails after a game update, the older cached token is tried with a warning in the log and execution output; if adding an account then fails, the dialog reports the token problem together with the server's message. Account client keys remain in the private configuration file.

The 5.1.1 sync adds the twelve `unionMission/*` HTTP models (info, ranking, accept/retire/refresh/select, cool-time reset, accept-count purchase and reward claims), panel/ranking DTOs, `UnionMissionMB` plus ranking/repeat/total-point reward masters, `LimitedEventMB.TargetInfoList`, `RequiredCurrencyMB.UnionMission`, and new enum and error-code values. "Complete missions" also claims finished Union Mission panels accepted by the current player and the cumulative point rewards while a `UnionMissionEventMB` period is active; it never accepts, refreshes, resets cool time or buys accept counts.
