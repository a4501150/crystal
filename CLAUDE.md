# Crystal (Legend of Mir 2) — macOS native port

Goal: run the full Crystal server + client natively on macOS (no Wine/VMs) on
.NET 8 + KNI (`kni-sdl2-gl`). Suprcode/Crystal clone at commit `82ddafd5`.

## Solution layout

- `Shared/` — packets, enums, `ClientData`, `WorldNavData`, `AssetManifestModels`, `Language`.
- `Server/` + `Server.Console/` — .NET 8 server with MySQL 8.4 persistence (`PersistenceActor`, TiDB-compatible InnoDB SQL), `SocialActor`/`EconomyActor`, per-map `MapActorScheduler`, live per-client EN/ZH localization, and `WorldNavGraphBuilder`.
- `Client.Core/` — render-agnostic client net/state/navigation (`WorldNavigator` Dijkstra cross-map router used by `Client.KNI` and `TestClient`).
- `Client.KNI/` — native macOS 2x Retina KNI client (`CMain`/`GameScene`) backed by compiled 2x HD WebP atlases (`AtlasLibrary`), Opus audio (`SoundManager`), native SDL2 IME, single-pass `MirRichTextLine` hyperlinks, `TargetSelectorDialog` + Lock-In, `CrossMapAutoPilot`, and live EN/ZH toggle.
- `AssetCompiler/` — offline 10-core CLI compiling `.Lib` v2/v3 → packed WebP atlases + JSON manifests (+ edge-safe 2x HD scaler) and `.wav` → `.opus` audio.
- `TestClient/` — headless protocol E2E harness built on `Client.Core`.
- `TranslationTool/` + `Wil2Lib/` — localization DB build pipeline and WeMade `.wil` → `.Lib` converter.
- `Tests/Crystal.Tests/` + `Tests/ItemSecurity/` — xUnit unit/actor/persistence/compiler/nav tests + 363-case item security regression suite.

## Data layout

Repo = https://github.com/a4501150/crystal (origin; upstream = Suprcode/Crystal).
ALL shared data lives in `GameData/` (located by walking up from executable dir
via `Settings.GameDataPath`):

- `GameData/Assets/` — source-of-truth art archives (`Data/*.Lib`, `Map/*.map`,
  `Sound/*.wav`, `Skins/` PNG overrides). Keep untouched for `AssetCompiler`.
- `GameData/AssetsCompiled/` — runtime compiled assets: `atlases/<libName>/`
  (`atlas.json` + `page_NNN.webp`, 1,432+ libraries) and `audio/*.opus` (1,607
  files). `MLibrary` and `SoundManager` prefer this tier automatically with
  legacy `.Lib`/`.wav` fallback.
- `GameData/Server/English/` + `GameData/Server/Chinese/` — server templates per
  language (`Envir/` + `Server.MirDB`). `GameData/Server/Configs/` — shared
  `Setup.ini`. `GameData/Maps/` — shared server-side map files.
- `GameData/Text/Client|Server/` — Localization JSONs (`English.json`, `Chinese.json`).
- `GameData/Translations/` — DB localization build inputs (`zh_*.json`, etc.).

Launch dirs are THIN (binaries, ini, logs, runtime state only):
- `Run/` — server runtime state (`mysql-data/` datadir, legacy `Server.MirADB`
  backup, `Exports/`, logs).
- `ClientRun/` — client binaries, `Mir2Test.ini`, `KeyBinds.ini`, `Layout/`,
  `UserData/`, logs.

## How to run

MySQL dev server (local 8.4): `scripts/mysql-dev.sh start` (datadir
`Run/mysql-data/`, 127.0.0.1:3306, DB `crystal_mir2`, user `crystal`/`crystal_dev`).

Server: `cd Run && nohup /Users/jinyangli/.dotnet/dotnet
../Build/ServerConsole/Debug/ServerConsole.dll &` (listens on 127.0.0.1:7000;
port 7000 is also held by macOS Control Center wildcard listener, harmless).

Persistence & actors (`Setup.ini [Database]`/`[Actors]`):
- `UseMySqlPersistence=True` replaces `Server.MirADB`/`Guilds`/`Conquests`/`Goods`
  as the runtime store. First start against an empty DB auto-imports legacy flat
  files (`AutoMigrateFromMirAdb`); afterwards accounts/characters live ONLY in
  MySQL — mutations must go through MySQL or mark players dirty, not `SaveAccounts()`.
- `UseActorModel=True`: `SocialActor` + `EconomyActor` (ACID MySQL txns) +
  `MapActorScheduler` (starter/town maps get dedicated actors; cross-map transfers
  use `MapTransferBundle`). `Multithreaded`/MobThreads is superseded.
- Shutdown: SIGTERM/ProcessExit and Ctrl-C funnel through
  `Envir.Main.StopGracefullyAsync` → sync `PersistenceActor.SyncFlush` (never
  await MySQL during CLR shutdown) → counter flush. `nohup`'d servers ignore
  SIGINT — stop with SIGTERM.
- `Shared/IniReader.cs` splits values on the FIRST `=` (connection strings contain
  `=`/`;`); don't reintroduce `Split('=')[1]`.
- Idle server CPU is ~0% (coordinator sleeps 15/4 ms).

Client: `cd ClientRun && DOTNET_ROOT=/Users/jinyangli/.dotnet nohup ./MirClient &`
Debug builds read `Mir2Test.ini` (NOT `Mir2Config.ini`), windowed 1024x768
logical (2048x1536 physical on 2x Retina), server 127.0.0.1:7000.
After a build you MUST stop any running client, then `rm -f` BEFORE `cp` of
`Build/ClientKNI/Debug/{MirClient,MirClient.dll,MirClient.pdb,Shared.dll,Shared.pdb,Client.Core.dll,Client.Core.pdb}` into `ClientRun/`
— overwriting an existing macOS apphost inode triggers SIGKILL on later execs.
The client loads `ClientRun/Shared.dll` from its own directory (app-dir probing),
NOT the freshly built copy under `Build/`; a stale `Shared.dll` there silently
reverts packet formats and shows up as decode crashes that look like server bugs.
Find the client window by owner PID via `CGWindowList`.

## Protocol / server gotchas

- Wire format: `[ushort length][short id][payload]`, packets in `Shared/Packet.cs`.
- `CheckVersion=False` — no version hash needed.
- Idle connections drop after `TimeOut` (10 s) — send `KeepAlive` periodically.
- Connection throttle: a new connection from an IP within 5 s of a previous one
  is silently dropped. Don't port-probe right before connecting.
- Max 3 accounts per IP per 24 h — reuse one account when testing.
- The server saves `GameData/Server/Configs/Setup.ini` from memory on shutdown
  — edit order: stop server → edit ini → start server.
- Deleted characters are tombstoned (`<name>-d<Index>`, `Deleted=true`).
- The real client never receives its own `ObjectPlayer`; local player comes from
  `UserInformation`.
- Live bilingual switching: client sends `C.SetLanguage`; server updates
  per-connection `Language` and replies with `S.LanguageSynced` + localized
  `S.WorldNavGraph` (no reconnect required).
- Persistence schema is `Envir.Version = 118` (backward-compatible with v117
  MySQL BLOBs): adds `AccountInfo.StorageGold` and `CharacterInfo.{HideHelmet,
  Reputation, ActiveTitle}`. Account-bound `Credit` is unified in Chinese to
  `元宝` and displayed only in `GameShopDialog` (bottom-right) and
  `TrustMerchantDialog` (`GameShop` mode). New QoL/feature packets:
  `C.SortInventory`/`S.InventorySorted`, `C.SortStorage`/`S.StorageSorted`,
  `C.StorageGoldChange`/`S.StorageGoldChanged`, `C.ToggleHideHelmet`/
  `S.HideHelmetChanged`, `C.RepairAllItems`, `C.CollectAllMail`,
  `C.DeleteReadMail`, `C.SetActiveTitle`/`S.ReputationInfo` (`TitleCatalog`).
- Quest progress records drop stale entries on DB schema changes; `CheckCompleted`
  re-seeds them. Inspect/repair with `TranslationTool charquests|uncomplete <name>`.
- Quest `NpcIndex`/`FinishNpcIndex` are LIVE server ObjectIDs captured when the
  NPC's script first loads (`NPCScript.ParseQuests`), not DB indexes — client
  nav-graph lookups must match `node.ObjectID` first and only fall back to
  `node.NpcIndex` for nodes with `ObjectID == 0` (a bare NpcIndex match once
  routed 猎杀屠夫 to the librarian whose DB index equaled the butcher's
  ObjectID). 18 of 154 quests have no script binding at all (legacy content,
  they can never be accepted). Audit with `GET /quests`.

## macOS Retina, graphics, text & input constraints

- Backslash paths are literal filenames on macOS — always normalize with `/` or
  `Path.Combine`.
- **2x Retina HiDPI (`CMain.cs`, `DXManager.cs`, `SlimDXCompat.cs`)**: `CMain`
  uses `GraphicsProfile.HiDef` (4096px max texture) and enables
  `setWantsBestResolutionOpenGLSurface:YES` + `NSOpenGLContext.update` to drive
  a true 2x physical backbuffer (`DpiScale = 2.0`) while keeping logical window
  bounds & mouse coords at 1x. Render targets (`FloorTexture`, `LightTexture`,
  scene RTs) and text textures carry `ContentScale = DpiScale`; `DXManager`
  applies `Matrix.CreateScale(CurrentSurface.ContentScale)` and scales source
  rects automatically. Opt out with `CRYSTAL_RETINA=0`.
- **Compiled atlases (`MLibrary.cs`, `AtlasLibrary.cs`, `DXManager.cs`)**:
  `AtlasLibrary` premultiplies decoded WebP RGBA (snapping `a <= 6` to 0) and
  downsamples pages exceeding GPU caps cleanly. `DXManager.DrawAtlas` draws them
  with premultiplied blend states (`PremulAlphaState` / `PremulAdditiveState`)
  and vertex-color alpha scaling for `Opacity`/`BlendingRate`. `AtlasLibrary.Count`
  exposes full sparse index space (`maxIndex + 1`). `SkinOverrides` PNGs under
  `GameData/Assets/Skins/Title/` are upright top-down PNGs (do NOT flip vertically).
- **Purple flash guard**: Creating `RenderTarget2D` during DRAW invalidates the
  macOS GL backbuffer (indigo garbage). Pre-warm RT-backed controls in Update;
  detect with `CRYSTAL_PURPLE_SCAN=1`. Render targets use
  `RenderTargetUsage.PreserveContents`, and `AttemptRecovery` unbinds RT before Present.
- **Night-light composite**: SpriteBatch ignores raw D3D9 states — use
  `DXManager.DrawMultiply`.
- **`GameScene` rendering**: `DrawControlTexture = false` (draws children directly
  to backbuffer); `LoginScene`/`SelectScene` keep the composite path (Magenta RT clear).
- **Typography & native hyperlinks (`Compat/TextCompat.cs`, `MirRichTextLine.cs`)**:
  Uses `Hiragino Sans GB` (scaled `0.87x` to match Mir2's fixed 14–18px label
  boxes) + `STHeiti` / `Arial Unicode` fallbacks, rasterized at `96 * DpiScale`
  DPI with `MeasureBounds` ink-based vertical centering (`"Ag传"` line-spacing
  probe) so tall CJK strokes and 8-direction outlines never clip.
  NPC/Notice/Quest/Chat hyperlinks use single-pass `MirRichTextLine` disjoint
  inline spans (shared baseline, hover color highlight, built-in hit-testing —
  no legacy white-text + overlay-label hack).
  KNI's `System.Drawing.Color.FromName` is empty — use `ColorCompat.FromName`.
- **Input & IME (`CMain.cs`, `WinFormsCompat.cs`)**: SDL pump fires Click before
  MouseUp. Focusing a `MirTextBox` activates `SDL_StartTextInput` +
  `SDL_SetTextInputRect` so macOS Chinese Pinyin IME & Unicode arrive via
  `Window.TextInput`; unfocusing calls `SDL_StopTextInput` so gameplay hotkeys
  stay clean.
- Guards where data exceeds client: `MonsterObject.Load` image bounds-check,
  `NPCObject.Load` null `BodyLibrary`. Minimap quest icons are pooled.

## Chinese data (bilingual switch)

- `Setup.ini [General] Language=Chinese` sets server default; `BilingualCatalog`
  loads both `GameData/Server/{English,Chinese}/` overlays for live per-client
  switching. Each language's `Envir/` must stay a REAL directory (never a shared
  symlink).
- Authentic source (`~/src/ref/Crystal.Database-ZhCN/Jev汉化版/`): same Jev
  indexes, 634 Chinese NPC scripts; missing drop/recipe files restored.
- DB build chain (`TranslationTool`, CWD=`Run/`): copy English DB →
  `apply zh_strings.json` → `overlay zh_han_names.json matches.json` →
  `dragon 邪恶之魂 邪恶之魂`. Verify 0 untranslated fields via `dumpstrings`.
- Goods are per-NPC binary `.msdn` files keyed by NPC index. Known upstream
  data typo: `Drops/HiGreatGhoul` line `"1/1RedDagger Q"`.

## Debug bridge (DEBUG builds, DebugMode=True)

- `Client.KNI/Debug/DebugServer.cs`: HTTP on `127.0.0.1:8777` (per-connection
  byte-exact UTF-8 HTTP/1.1 parser, actions marshalled via `TickQueue`).
  - `GET /tree` (incl. `MirRichTextLine` link spans), `/state`, `/player`,
    `/nearby?r=` (monsters/players/NPCs/ground items), `/targets`, `/nav`,
    `/corpses` (dead harvestable mobs), `/loot` (autopilot loot/fight state),
    `/quests[?idx=N]` (quest list with NPC bindings — flags NO-FINISH /
    UNRESOLVED-FINISH for quests whose bindings don't resolve via nav graph).
  - `POST /key?key=B` — synthesize a game keybind keydown (B big map, M minimap).
  - `GET /ui` — WYSIWYG UI preview page (HTML; catalogs EVERY GameScene dialog
    via reflection plus special views overview/character-status/character-skill/
    character-state; lazy per-card PNG rendering, 1x-6x scale buttons).
    `GET /ui/preview?dialog=X&scale=N` returns the PNG bytes; `GET /ui/shot?dialog=X&scale=N`
    writes `ClientRun/ui-preview/<name>_xN.png` and returns the path. Dialog names
    match with or without the `Dialog` suffix (`inventory` → InventoryDialog);
    hero-only dialogs (HeroDialog/HeroInventoryDialog/HeroBeltDialog/HeroBuffsDialog)
    need a character with a hero. Renders OFFSCREEN via a temp `Surface` +
    `ContentScale`, restoring the real screen untouched.
  - Per-dialog demo data (`Client.KNI/Debug/UiDemoData.cs`): before an offscreen
    render the live state is swapped with fabricated data and restored after the
    draw. `POST /ui/data?dialog=X` (JSON body) stores custom data; `GET /ui/data?dialog=X`
    returns `{preset, custom}`; `GET /ui/preset?dialog=X` returns the built-in
    preset; `POST /ui/data?dialog=X&reset=1` reverts to client data. JSON schema:
    `user`/`hero` (name/level/class/gender/hair/hp/mp/gold→GameScene.Gold/experience/
    guildname/guildrank/tradegold + `stats` {"AC":[min,max],"DC":…,scalar Stat names}),
    item arrays `inventory/equipment/trade/questinventory/storage/guildstorage/refine/
    inspect/awake/mailparcel/craft/guesttrade/heroinventory/heroequipment` (each entry
    `{"name"|"index"|"byType"+"pick","count","dura","maxdura","slot"}` — resolved against
    GameScene.ItemInfoList), `magics` [{name,level,key,icon}] (clones live magic by name),
    `npctext` (string or lines; `\n` splits; supports `<text/@@link>` hyperlinks),
    `goods` (NPCGoodsDialog family; NPCRate faked to 1 for prices), `listings`
    (TrustMerchantDialog rows: {name/byType, price, seller, itemtype}), `labels`
    {LabelFieldName:text}, `page` (character|status|state|skill). Injection calls the
    dialog's RefreshInterface so derived labels recompute. Hero-only dialogs render
    on hero-less accounts via a fabricated UserHeroObject that is disposed after the
    draw. `GET /ui/components` — base-widget & full-game/mobile blueprint gallery
    showcasing `UiKit` (`component-uikit-ab961`, `component-uikit-windows`,
    `component-uikit-controls`, `component-uikit-desktop-hud`,
    `component-uikit-hud-chat`,
    `component-uikit-char-inv`, `component-uikit-skill-trade`,
    `component-uikit-login-select`, `component-uikit-npc-shop`,
    `component-uikit-quest-mail`, `component-uikit-guild-social`,
    `component-uikit-storage-market`, `component-uikit-map-option`,
    `component-uikit-tooltips`, `component-uikit-mobile-hud`,
    `component-uikit-mobile-skills`) in `OrnateBronze`, plus legacy slice/button/icon cards.

- `Client.KNI/Ui/` + `AssetCompiler/UiKitCompiler.cs` — single-source modular Mir2 UI
  component system (namespace `Client.MirUi`). All scenes (`LoginScene`,
  `SelectScene`, `NewCharacterDialog`, `GameScene`), modal popups
  (`MirMessageBox`, `MirInputBox`, `MirAmountBox`), hover tooltips
  (`UiKitTooltip`), and all 50+ game dialogs directly inherit `MirWindowFrame`
  and compose `MirSkinButton`, `MirSkinCheckBox`, `MirSkinInput`, `MirItemSlot`,
  `MirItemCell` (`DrawUiKitSlot`), etc. with `DrawControlTexture = false`
  so zero mid-Draw RT purple flashes occur. `/ui/components` desktop blueprint
  cards instantiate these live screen/dialog classes directly (no duplicate mocks).
  `MirControl.FindMouseTarget` / `TryDispatchMouseMove` descend into `NotControl = true`
  containers (`MirInsetBox`) so interactive children stay clickable without blocking
  empty space. Text inputs use pure `input_normal`/`input_focus` chrome only (no
  green/red validation borders) with a 500ms blinking caret aligned via
  `TextRenderer.MeasureAdvance`. In-game desktop UI scales independently of the
  1.0x world map via `Settings.UiScale` (default `0.60f`, presets `50%/60%/75%/85%/100%`
  in `OptionDialog` & `[Graphics] UiScale`), keeping `CMain.MPoint` in screen space
  (for `MapControl` world clicks/hovers) and `CMain.UiMPoint` in virtual UI space
  (`Settings.UiScreenWidth × UiScreenHeight`), while `LoginScene`/`SelectScene`
  remain at `1.0x`. Centered single-line `MirLabel` textures apply pixel-bounds
  centering (`MirLabel.CenterRasterizedInk`) for <= 1 physical px symmetry across
  all small buttons and fallback glyphs.
  - **Offline asset pipeline (`compile-uikit`)**: extracts & cleans authentic 2x
    UI parts directly from `Prguse`/`Prguse2`/`Title` into inspectable PNGs
    under `GameData/Assets/UiKit/bronze/` (manual edits in
    `GameData/Assets/UiKit/overrides/bronze/<part>.png` take precedence),
    applies cosine periodic cross-fade blending for zero-seam tiling, extracts
    anchored floral watermark decals from `Prguse#961`, the fiery golden
    Dragon-Crest HP/MP orb bezel from `Prguse#1/#4/#6`, and HUD toolbar micro-icons,
    circular medallions & Weight/Gold/Credit badges (`Prguse#1900-1914`, `#826-828`,
    `#1960-1962`, `#1`, `Title#749`), class emblems (`Prguse#100-104`), and paperdoll base
    bodies (`Prguse#340-341`), packing all 96 `OrnateBronze` parts into a single
    lossless 2x page at
    `GameData/AssetsCompiled/atlases/UiKit/{atlas.json,uikit.json,page_000.webp}`.
    Additional themes must be authentic independent art packs (never hue-shifted
    recolors). Rebuild via:
    `dotnet Build/AssetCompiler/Debug/AssetCompiler.dll compile-uikit --assets GameData/Assets --out GameData/AssetsCompiled`.
  - **Composable controls**: `UiKit` (low-level 15-slice/9-slice/3-slice/tiled
    renderer; call `UiKit.Prewarm()` during Update/init before Draw),
    `MirWindowFrame` (15-slice header + seamless rails + `HeavyBar`/`HeavyBarClean`/`Slim`
    footer + anchored watermark + built-in close `X` + `HeaderBounds`/
    `ContentBounds`/`FooterBounds`), `MirInsetBox`, `MirDivider` (H/V),
    `MirSectionHeader`, `MirTooltipFrame`, `MirSkinButton` (3-slice
    `Standard`/`Hero`/`Slim`/`Accent` with `Active` and `Selected` states for
    arbitrary EN/ZH width), `MirSkinTabBar`/`MirSkinTab`, `MirSkinCheckBox`,
    `MirSkinScrollBar`, `MirSkinInput` (wraps native IME `MirTextBox`),
    `MirSkinProgressBar` (`Standard`/`Slim` + cleaned `Prguse2#423` frame +
    HP/MP/XP/Gold fills), `MirItemSlot`, `MirVitalOrb` (`Prguse#1/#4/#6`
    Dragon-Crest split HP/MP or Warrior HP-only orb), `MirHudIconButton`
    (sapphire HUD icons & circular medallions), `MirStatBadge` (Weight/Gold/Credit),
    `MirHighlightCard`, `MirPaperdollStage`, and `MirSpriteBox`.
  - `OrnateFrame`/`PillButton`/`NineSlice` remain as fallback/legacy helpers.
  - `POST /click?id=&link=`, `/text?id=` (UTF-8 body), `/chat`, `/focus`,
    `/move` (`save=1`), `/walk`, `/logout`, `/target?name=`,
    `/language?lang=English|Chinese`,
    `/lock?id=&tab=&toggle=1&clear=1`,
    `/autopath?map=&x=&y=&npc=&monster=&label=&cancel=1`,
    `/rt?which=floor|light|scene|maprt|screen|mapinfo|input|reflect|handle|textprobe|mouseat|clickat`.
- Synthetic world clicks: call `mouseat?x=&y=` FIRST, then `clickat?x=&y=`.
  Never enqueue a nested `TickQueue` action from inside a `TickQueue` action.
- Trust physical `screencapture -l <wid>` over `/rt?which=screen`.
- Test account: `mactest1`/`test1234` (`MacT5234`, `MacWar1` in BichonProvince).
- Message-box buttons: Yes/OK = `MirSkinButton[0]`, No/Cancel = `MirSkinButton[1]`.
