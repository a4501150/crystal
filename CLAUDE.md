# Crystal (Legend of Mir 2) — macOS native port

Goal: run the full Crystal server + client natively on macOS (no Wine/VMs), KNI
graphics (MonoGame fork) chosen so the same client code can later target
iOS/Android/web. Suprcode/Crystal clone at commit `82ddafd5`.

## Data layout

Repo = https://github.com/a4501150/crystal (origin; upstream = Suprcode/Crystal).
A clean machine needs only: `git clone` + `scripts/setup.sh` (builds, then
downloads the big data from the repo's GitHub releases: server-data.zip
~1 GB, client-data-NN.zip ~8.6 GB split under the 2 GiB/asset limit).

ALL shared data lives in `GameData/` (both `Settings.cs` files locate it by
walking up from the executable dir and expose `Settings.GameDataPath`):

- `GameData/Assets/` — client assets: `Data/` (Lib sprites), `Map/` (.map
  files), `Sound/` (wav + SoundList.lst), `Skins/` (our art overrides; the
  only part in git — rest comes from the release).
- `GameData/Server/English/` + `GameData/Server/Chinese/` — server templates
  per language: `Envir/` + `Server.MirDB`. `GameData/Server/Configs/` — shared
  Configs (incl. Setup.ini with the Language switch). `GameData/Maps/` —
  shared server-side map files. (In git: only Configs; Envir/Maps/MirDB come
  from server-data.zip.)
- `GameData/Text/Client|Server/` — Localization JSONs (`<Language>.json`).
- `GameData/Translations/` — small JSON inputs for the DB build chain
  (zh_strings.json, zh_han_names.json, matches.json, zh_magics.json,
  skill_names_official.json) + audit dumps. Regenerable from `~/src/ref`.

Launch dirs are THIN (binaries, ini, logs, runtime state only):
- `Run/` — server: `Server.MirADB` (accounts + characters at runtime!),
  `Guilds/`, `Conquests/`, `Exports/`, logs.
- `ClientRun/` — client: binaries, `Mir2Test.ini`, `KeyBinds.ini`, `Layout/`,
  `UserData/` (QuestTracking.ini), logs.

## How to run

Server: `cd Run && nohup /Users/jinyangli/.dotnet/dotnet
../Build/ServerConsole/Debug/ServerConsole.dll &` (project `Server.Console/`,
net8.0). Listens on 127.0.0.1:7000 — port 7000 is also held by a macOS
Control Center wildcard listener, harmless.

Client: `cd ClientRun && DOTNET_ROOT=/Users/jinyangli/.dotnet nohup ./MirClient &`
(project `Client.KNI/`, KNI 4.3.9001, `kni-sdl2-gl`). Debug builds read
`Mir2Test.ini` (NOT `Mir2Config.ini`), windowed 1024x768, server 127.0.0.1:7000.
After a build you MUST rm+cp `Build/ClientKNI/Debug/{MirClient,MirClient.dll,
MirClient.pdb}` into `ClientRun/` — a plain `cp` over the old apphost poisons
the inode (later execs die with SIGKILL even though `codesign -v` passes), and
never copy over a RUNNING client. The client has no bundle ID; find its window
by owner PID via CGWindowList.

Headless test client: `TestClient/` — protocol-level E2E
(account/login/character/enter world/walk/chat).

## Protocol / server gotchas

- Wire format: `[ushort length][short id][payload]`, packets in `Shared/Packet.cs`.
- `CheckVersion=False` — no version hash needed.
- Idle connections drop after `TimeOut` (10 s) — send `KeepAlive` periodically.
- Connection throttle: a new connection from an IP within 5 s of a previous one
  is silently dropped. Don't port-probe right before connecting.
- Max 3 accounts per IP per 24 h — reuse one account when testing.
- The server saves `GameData/Server/Configs/Setup.ini` from memory on shutdown
  — edit order: stop server → edit ini → start server.
- Deleted characters are tombstoned (`<name>-d<Index>`, `Deleted=true`); the
  name is reusable but `CharacterExists` still matches deleted records.
- The real client never receives its own `ObjectPlayer`; the local player is
  built from `UserInformation`.
- The engine tick wraps everything in a catch-all that disconnects every
  connection on any exception — server exceptions surface as disconnects.
- Characters live in `Run/Server.MirADB` at runtime (`Envir.LoadAccounts`,
  called from StartNetwork), NOT in Server.MirDB — tools that mutate character
  data must `SaveAccounts()`, not just `SaveDB()`.
- Quest progress records silently drop kill/item/flag entries on load when the
  quest's task definitions changed between DB builds; `CheckCompleted` now
  re-seeds them (progress restarts at 0) instead of auto-completing. Repair
  false completions with `TranslationTool uncomplete <name>`; inspect with
  `charquests <name>` (run CWD=Run/).

## macOS porting constraints

- Backslash paths in data/settings are literal filenames on macOS — always
  forward slashes / `Path.Combine`. NPC scripts and quest files store Windows
  paths in the DB; normalized at the loading sites (`NPCScript.cs`,
  `IniReader.cs`, `QuestInfo.LoadInfo`, `MapCode.cs`).
- Creating render targets during the DRAW phase invalidates the macOS GL back
  buffer — that frame presents as full-screen garbage ("purple flash",
  indigo ~68,34,135; invisible to screen recording). Anything that can lazily
  create textures (tooltips, labels) must be pre-warmed in the update phase
  (`HintBaseLabel.Draw()` / `ItemLabel.Draw()` pattern). Detect with
  `CRYSTAL_PURPLE_SCAN=1` (`CMain.PurpleScan`, DEBUG builds). `IsDrawTime`
  honors `FPSCap=False`; skipped draws still present, so the back buffer is
  cleared after present as a defense.
- Render targets must preserve contents between frames (D3D9 semantics), and
  recovery must unbind the RT (`SetRenderTarget(null)`) before Present.
- Night-light composite: SpriteBatch ignores raw D3D9 blend states — use
  `DXManager.BlendMultiplyOnce`.
- `MirControl.CreateTexture` must recreate the target when
  `Size != TextureSize` (resizable hint boxes).
- `GameScene` draws children straight to the backbuffer (`DrawControlTexture =
  false`) instead of the upstream full-screen scene composite; because
  `MirScene.Draw` does NOT call `DrawChildControls`, `GameScene.DrawControl`
  must call it explicitly. LoginScene/SelectScene keep the composite path.
- `MirScene`'s RT clear colour is Magenta (upstream heritage) — not a bug.
- KNI's `System.Drawing.Color.FromName` has no name table — use
  `ColorCompat.FromName` (Compat/TextCompat.cs).
- Text rendering rules (Compat/TextCompat.cs): single-line boxes never re-wrap
  (ImageSharp wrapped layout mis-breaks CJK); DrawText implements GDI+ rect
  alignment itself (ImageSharp 2.x anchors alignment on the Origin point).
  Inline link/colour offsets use `CalculateLinkOffset` (ink-advance of the
  prefix + probe glyph) — MeasureText drops trailing spaces; the body label
  keeps the marker text and a coloured overlay draws on top, so the offset
  must be exact or both copies show. The link regex adds `@` only for button
  keys; `C` matches carry a colour name.
- Guards where the data pack exceeds the client: `MonsterObject.Load` image
  index bounds-check, `NPCObject.Load` null BodyLibrary.
- Minimap quest icons are pooled (upstream recreated 3+ RTs every frame).
- SDL input pump fires Click BEFORE MouseUp (WinForms order reversed would
  drop UI button clicks). SDL `Mouse.GetState().X/Y` are client-relative.
- Software TextBox routes focus through the host's active-control pointer.
- Compat namespaces replace SlimDX/WinForms/GDI+: `Compat/SlimDXCompat.cs`,
  `Compat/WinFormsCompat.cs`, `Compat/TextCompat.cs` (SixLabors ImageSharp
  replaces GDI+ TextRenderer). Data format: Crystal `.Lib` v3 (gzipped BGRA);
  `MLibrary.cs` also reads .wil. `Surface` handles are non-owning — they must
  not dispose the underlying RenderTarget2D.
- `SaveError` mirrors errors to the console (client.log); the error-log cap is
  100.
- NPC "missing lines" are usually the SCRIPT (e.g. Grocery.txt has no Ask
  line), not a bug — trace in `NPCSegment.ParseSay`.

## Client port architecture

- Only 14 client files used SlimDX, 4 WinForms; ~66 files untouched via the
  compat namespaces above. `DXManager.cs` is the XNA renderer with a
  legacy-shaped surface API.
- Skin overrides: `GameData/Assets/Skins/<LibName>/<index>.png` replaces a
  library image's pixels at load (PNG top-down, flipped to match bottom-up
  Lib data) — used for baked-in English art (CharacterDialog tabs/stat pages).
- `Wil2Lib/` — converter: classic WeMade .wil/.wix → Crystal .Lib v3. WIL rows
  are bottom-up; palette index 0 = transparent; the int32[count] index table
  after frameSeek must be written. Chinese client data source:
  github qigedashen/mir2-1.80-mirror (Git LFS).

## Chinese data (bilingual switch)

- `Setup.ini [General] Language=Chinese` → `Settings.ApplyDataLanguage()`
  points the server at `GameData/Server/{Chinese,English}/{Envir,Server.MirDB}`.
  `Server.Console/Program.cs` prints the effective paths at startup.
- Each language's Envir must stay a REAL directory (never a shared symlink —
  the server writes template drop files into whatever it points at).
- Authentic source (in `~/src/ref/`): `Crystal.Database-ZhCN/Jev汉化版/`
  (TiomTang) — a Chinese-localized copy of the EXACT same Jev database as ours
  (indexes identical; 634 Chinese NPC scripts). Its Envir lacked `Goods/` —
  ours is kept. `mir2ServerRelease/` (cjlaaa) is older, superseded.
  Known deltas repaired from pristine: the han pack deleted 746 drop files +
  79 recipes its DB still references (restored + content-replaced); 14
  translated Setup.ini name keys adopted (their AllowCreateAssassin/Archer=
  False NOT adopted — ours stay True). Their base is slightly older upstream
  (missing HeroBaseStats*.ini, MonsterRarity.ini, Language.ini).
- DB build chain (TranslationTool, CWD=Run/, `CRYSTAL_DB` env overrides the
  DB): copy English DB → `apply zh_strings.json` → `overlay zh_han_names.json
  matches.json` (adopts names, ItemInfo.ToolTip, quest Group/Goto/Kill/Item/
  Flag messages; skips ASCII names) → `dragon 邪恶之魂 邪恶之魂`. Audit with
  `dumpstrings` (reflection over all string fields) — result: 0 untranslated
  DB values.
- Server system strings: `GameData/Text/Server/<Language>.json` (Chinese.json
  = English base + 47 translated templates). Client text:
  `GameData/Text/Client/<Language>.json` (Chinese.json covers 100% of the
  1090 Text keys). Official skill names: `skill_names_official.json`.
- Goods are per-NPC binary `.msdn` files keyed by NPC INDEX — immune to
  renames. Known upstream data bug: `Drops/HiGreatGhoul` line "1/1RedDagger Q"
  fails to parse in both languages.
- NPC names follow the Han convention (商人_鲁本).

## Status

- Server + client run natively and are fully verified E2E: account → login →
  create/select character (all 5 classes) → enter world → walk → combat
  (target/chase/damage/death/revive) → NPC dialogs/store/quests → logout →
  delete character. Day/night lighting works (night is genuinely dark).
- UI: stock international (Crystal) UI; KNI scene/dialog sources are
  byte-identical to `Client/` originals except documented fixes. Original
  Crystal libs backed up in `GameData/Assets/Data/_crystal_backup/`.
- Chinese mode fully verified in-game (dialogs, goods, tracking, skill names).

## Debug bridge (DEBUG builds, DebugMode=True)

- `Client.KNI/Debug/DebugServer.cs`: HTTP on 127.0.0.1:8777. `GET /tree`
  (control tree, eN ids + stable paths), `/state`, `/player`, `/nearby?r=`
  (nearby objects incl. `rect=`/`draw=` for sprite hit-testing); `POST /click`,
  `/text?value=`, `/chat?value=`, `/focus`, `/move` (`save=1` persists),
  `/walk`, `/logout`, `/target?name=`, `/rt?which=floor|light|scene|maprt|
  screen|mapinfo|input|reflect|handle|textprobe|mouseat|clickat`. Actions are
  marshalled to the game thread via `TickQueue`.
- Synthetic clicks: set the game mouse with `mouseat?x=&y=` FIRST (real
  cursor motion is invisible to SDL), then `clickat?x=&y=`. Never Enqueue a
  nested action from inside a TickQueue action (deadlock).
- `screen` reads the backbuffer off-thread and can return garbage — trust
  physical screencapture for ground truth.
- `UiLayout.cs`: layout overrides from `ClientRun/Layout/overrides.json`.
- E2E driver: scratchpad `e2e_full.py`. Account mactest1/test1234; characters
  MacT5234, MacWar1 (BichonProvince).
- Message-box order: Yes/OK = `MirButton[0]`, No/Cancel = `MirButton[1]`.
  Delete-character flow: confirm box → MirInputBox requiring the exact name.
