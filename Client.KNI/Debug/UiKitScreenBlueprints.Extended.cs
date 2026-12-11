using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirScenes;
using Client.MirScenes.Dialogs;
using Client.MirUi;

namespace Client.Debug
{
    /// <summary>
    /// Extended full-game screen blueprints covering the rest of Legend of Mir 2's core UI
    /// (Full HUD + Chat + Minimap + Target/Buffs, NPC Dialog + Shop, Quest Log + Mail,
    /// Guild + Group/Friends, Storage + Auction Market, BigMap + Options/Keybinds, and a
    /// Mobile Landscape Responsive HUD prototype) — 100% composed from <see cref="Client.MirUi"/>.
    /// </summary>
    internal static partial class UiKitScreenBlueprints
    {
        private sealed class StyledCanvasPanel : MirControl
        {
            public UiThemeKind Theme = UiThemeKind.OrnateBronze;
            public bool DrawInset = true;
            public Action<Rectangle> Painter;

            public StyledCanvasPanel()
            {
                BackColour = Color.Transparent;
                DrawControlTexture = false;
                NotControl = true;
            }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                var r = new Rectangle(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
                if (DrawInset)
                    UiKit.DrawNineSlice(Theme, "inset", r.X, r.Y, r.Width, r.Height);
                Painter?.Invoke(r);
                base.DrawControl();
            }
        }

        // ------------------------------------------------------------------
        // 0. Full Main HUD + Chat + Minimap + Target Portrait & Buffs
        // ------------------------------------------------------------------

        // ------------------------------------------------------------------
        // 0. Overall Desktop In-Game HUD & Spatial Viewport Blueprint (1024x768 @ 60% UI Scale)
        // ------------------------------------------------------------------

        private sealed class ScaledUiLayer : MirControl
        {
            public float Scale { get; set; } = Settings.DefaultUiScale;
            public override Point DisplayLocation => Point.Empty;

            public override void Draw()
            {
                if (IsDisposed || !Visible) return;
                Point origin = Parent != null ? Parent.DisplayLocation.Add(Location) : Location;
                DXManager.SetUiDrawScale(Scale, origin.X, origin.Y);
                try { DrawChildControls(); }
                finally { DXManager.SetUiDrawScale(1.0f); }
            }
        }

        private static MirControl BuildDesktopOverallHudBlueprint()
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            Libraries.MagIcon?.TryGetAtlasFrameRegion(0, out _, out _, out _);
            Libraries.ChrSel?.TryGetAtlasFrameRegion(220, out _, out _, out _);
            var woomaLib = Libraries.Monsters != null && (ushort)Monster.WoomaGuardian < Libraries.Monsters.Length
                ? Libraries.Monsters[(ushort)Monster.WoomaGuardian] : null;
            var omaLib = Libraries.Monsters != null && (ushort)Monster.OmaWarrior < Libraries.Monsters.Length
                ? Libraries.Monsters[(ushort)Monster.OmaWarrior] : null;
            woomaLib?.TryGetAtlasFrameRegion(24, out _, out _, out _);
            omaLib?.TryGetAtlasFrameRegion(20, out _, out _, out _);

            var metrics = UiKit.GetMetrics(T);
            int padX = (metrics.SideBorderWidth + 2) * 2;
            int padY = metrics.SlimBottomHeight * 2 + 4;
            int frameW = 1024 + padX;
            int frameH = 768 + padY;

            var canvas = new MirControl
            {
                Size = new Size(frameW + 12, frameH + 34),
                BackColour = Color.Transparent,
                DrawControlTexture = false,
            };
            Label(canvas, "桌面端整体战斗 HUD 空间布局蓝图（1024×768 世界视口 · 默认 60% 界面缩放 [可在系统设置调整 50%–100%] · 真实运行组件 1:1 排布）",
                6, 4, Color.Gold, size: 9, width: frameW, bold: true);

            var desktopFrame = new MirWindowFrame
            {
                Parent = canvas,
                Theme = T,
                Location = new Point(6, 26),
                Size = new Size(frameW, frameH),
                FooterStyle = WindowFooterStyle.Slim,
                ShowHeader = false,
                ShowWatermark = false,
                ShowCloseButton = false,
                Movable = false,
            };
            var dc = desktopFrame.ContentBounds;

            var arena = new StyledCanvasPanel
            {
                Parent = desktopFrame,
                Theme = T,
                Location = new Point(dc.X, dc.Y),
                Size = new Size(1024, 768),
                Painter = r =>
                {
                    // Deep obsidian-moss ancient Mir2 stone courtyard floor
                    DXManager.FillRect(r, Color.FromArgb(255, 16, 19, 17));
                    DXManager.FillRect(new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), Color.FromArgb(255, 20, 24, 21));

                    // Subtle stone courtyard tile grid
                    for (int gx = r.X + 48; gx < r.Right - 8; gx += 64)
                        DXManager.FillRect(new Rectangle(gx, r.Y + 6, 1, r.Height - 12), Color.FromArgb(22, 168, 142, 92));
                    for (int gy = r.Y + 42; gy < r.Bottom - 8; gy += 48)
                        DXManager.FillRect(new Rectangle(r.X + 6, gy, r.Width - 12, 1), Color.FromArgb(22, 168, 142, 92));

                    // Warm radial torchlight pool around the unobstructed combat focal center (x=592, y=396)
                    int fx = r.X + 592, fy = r.Y + 396;
                    DXManager.FillRect(new Rectangle(fx - 154, fy - 116, 308, 232), Color.FromArgb(14, 224, 174, 86));
                    DXManager.FillRect(new Rectangle(fx - 104, fy - 76, 208, 152), Color.FromArgb(18, 238, 184, 92));
                    DXManager.StrokeRect(new Rectangle(fx - 118, fy - 86, 236, 172), Color.FromArgb(34, 196, 158, 86), 1);

                    // Player ground shadow pad (战神无双 at x=516, y=428)
                    int px = r.X + 522, py = r.Y + 424;
                    DXManager.FillRect(new Rectangle(px - 24, py - 8, 48, 16), Color.FromArgb(135, 6, 8, 6));
                    DXManager.StrokeRect(new Rectangle(px - 22, py - 7, 44, 14), Color.FromArgb(80, 142, 226, 164), 1);

                    // Secondary mob ground shadow pad (稀有_半兽勇士 at x=604, y=336)
                    int m2x = r.X + 604, m2y = r.Y + 334;
                    DXManager.FillRect(new Rectangle(m2x - 20, m2y - 6, 40, 12), Color.FromArgb(120, 6, 8, 6));

                    // Locked Elite Boss ground lock reticle (红角标框 at x=676, y=428)
                    int bx = r.X + 676, by = r.Y + 426;
                    DXManager.FillRect(new Rectangle(bx - 30, by - 10, 60, 20), Color.FromArgb(145, 10, 6, 6));
                    Color lockRed = Color.FromArgb(235, 255, 68, 60);
                    int rx1 = bx - 38, ry1 = by - 18, rx2 = bx + 38, ry2 = by + 18;
                    DXManager.FillRect(new Rectangle(rx1, ry1, 13, 2), lockRed);
                    DXManager.FillRect(new Rectangle(rx1, ry1, 2, 11), lockRed);
                    DXManager.FillRect(new Rectangle(rx2 - 13, ry1, 13, 2), lockRed);
                    DXManager.FillRect(new Rectangle(rx2 - 2, ry1, 2, 11), lockRed);
                    DXManager.FillRect(new Rectangle(rx1, ry2 - 2, 13, 2), lockRed);
                    DXManager.FillRect(new Rectangle(rx1, ry2 - 11, 2, 11), lockRed);
                    DXManager.FillRect(new Rectangle(rx2 - 13, ry2 - 2, 13, 2), lockRed);
                    DXManager.FillRect(new Rectangle(rx2 - 2, ry2 - 11, 2, 11), lockRed);

                    // Gleaming golden loot drop pillar on the courtyard floor (x=586, y=488)
                    int lx = r.X + 586, ly = r.Y + 488;
                    DXManager.FillRect(new Rectangle(lx - 2, ly - 54, 4, 54), Color.FromArgb(62, 255, 220, 106));
                    DXManager.FillRect(new Rectangle(lx - 1, ly - 44, 2, 44), Color.FromArgb(135, 255, 238, 158));
                    DXManager.FillRect(new Rectangle(lx - 10, ly - 3, 20, 6), Color.FromArgb(120, 255, 214, 96));

                    // Subtle coordinate zone markers along open edges
                    DXManager.StrokeRect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), Color.FromArgb(56, 156, 126, 72), 1);
                },
            };

            // ---- In-World Combat Entities (center open viewport) ----
            // Player Warrior sprite + overhead name/guild
            _ = new MirSpriteBox
            {
                Parent = arena,
                Location = new Point(488, 344),
                Size = new Size(68, 86),
                Library = Libraries.ChrSel,
                Index = 220,
                ScaleToFit = true,
                AllowUpscale = true,
                Pad = 2f,
            };
            Label(arena, "沙巴克义气堂", 472, 314, Color.FromArgb(132, 224, 156), size: 7, width: 100, center: true);
            Label(arena, "战神无双", 472, 329, Color.FromArgb(255, 236, 168), size: 8, width: 100, center: true, bold: true);

            // Secondary nearby monster (real 2x OmaWarrior sprite + overhead selection brackets)
            if (omaLib != null)
            {
                _ = new MirSpriteBox
                {
                    Parent = arena,
                    Location = new Point(568, 274),
                    Size = new Size(72, 68),
                    Library = omaLib,
                    Index = 20,
                    ScaleToFit = true,
                    AllowUpscale = false,
                    Pad = 1f,
                };
            }
            var mob2Line = new MirRichTextLine { Parent = arena, Location = new Point(544, 248), Size = new Size(148, 18), Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold), OutLine = true, NotControl = true };
            mob2Line.SetSpans(new[]
            {
                new RichTextSpan { Text = ">", Color = Color.FromArgb(255, 224, 118) },
                new RichTextSpan { Text = "稀有_半兽勇士", Color = MonsterRarityData.GetProfile(MonsterType.Rare).NameColour },
                new RichTextSpan { Text = "<", Color = Color.FromArgb(255, 224, 118) },
            });
            _ = new MirSkinProgressBar { Parent = arena, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(560, 267), Size = new Size(88, 6), Ratio = 0.88f };

            // Locked Elite Boss (real 2x WoomaGuardian sprite + overhead lock brackets + HP bar + crit popup)
            if (woomaLib != null)
            {
                _ = new MirSpriteBox
                {
                    Parent = arena,
                    Location = new Point(622, 342),
                    Size = new Size(108, 96),
                    Library = woomaLib,
                    Index = 24,
                    ScaleToFit = true,
                    AllowUpscale = false,
                    Pad = 1f,
                };
            }
            Label(arena, "-248 暴击!", 630, 302, Color.FromArgb(255, 220, 88), size: 9, width: 92, center: true, bold: true);
            var bossLine = new MirRichTextLine { Parent = arena, Location = new Point(602, 320), Size = new Size(164, 18), Font = new Font(Settings.FontName, 9F, FontStyle.Bold), OutLine = true, NotControl = true };
            bossLine.SetSpans(new[]
            {
                new RichTextSpan { Text = ">>", Color = Color.FromArgb(255, 66, 58) },
                new RichTextSpan { Text = "◆精英_沃玛卫士", Color = MonsterRarityData.GetProfile(MonsterType.Elite).NameColour },
                new RichTextSpan { Text = "<<", Color = Color.FromArgb(255, 66, 58) },
            });
            _ = new MirSkinProgressBar { Parent = arena, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(622, 340), Size = new Size(108, 7), Ratio = 0.64f };

            // Ground loot drop label
            var lootTag = new MirInsetBox { Parent = arena, Theme = T, Location = new Point(536, 488), Size = new Size(104, 22), NotControl = true };
            Label(lootTag, "★ 裁决之杖 +3", 2, 2, Color.FromArgb(255, 224, 96), size: 7, width: 100, center: true, bold: true);

            // ---- Scaled Desktop HUD Layer (60% default -> 1707x1280 virtual UI space over 1024x768 world) ----
            const float hudScale = Settings.DefaultUiScale;
            int uiW = (int)MathF.Round(1024f / hudScale);
            int uiH = (int)MathF.Round(768f / hudScale);
            var hudLayer = new ScaledUiLayer
            {
                Parent = arena,
                Location = Point.Empty,
                Size = new Size(uiW, uiH),
                Scale = hudScale,
                BackColour = Color.Transparent,
                DrawControlTexture = false,
            };

            // ---- 1. Top-Left: Live QuestTrackingDialog (6, 10) ----
            var questTrack = new MirScenes.Dialogs.QuestTrackingDialog
            {
                Parent = hudLayer,
                Location = new Point(6, 10),
                Movable = false,
            };
            questTrack.ApplyPreviewData(new[]
            {
                ("★ 沃玛教主的威胁", "击杀沃玛护卫 7 / 10", Color.FromArgb(255, 226, 134), Color.FromArgb(216, 220, 228)),
                ("✓ 收集黑铁矿石", "返回 比奇省 293:603 交付", Color.FromArgb(136, 232, 152), Color.FromArgb(164, 232, 178)),
                ("• 比奇城防巡逻", "巡视东门哨塔 2 / 3", Color.FromArgb(228, 222, 206), Color.FromArgb(186, 194, 206)),
            });

            // ---- 2. Top-Center: Live TargetPortraitDialog ----
            var tgtPortrait = new MirScenes.Dialogs.TargetPortraitDialog(null)
            {
                Parent = hudLayer,
                Location = new Point((uiW - 272) / 2, 6),
                Movable = false,
            };
            tgtPortrait.ApplyPreviewData("当前目标 · Boss 头像框", "◆精英_沃玛卫士 (Lv.45)", "精英首领 · 弱雷电 · 距离 3m", 0.64f, "HP 1,408 / 2,200 (64%)", locked: true, crestIconIndex: 50);

            // ---- 3. Upper-Center: Live AutoPathBanner ----
            var navBanner = new AutoPathBanner
            {
                Parent = hudLayer,
                Location = new Point((uiW - 272) / 2, 144),
                Movable = false,
            };
            navBanner.ApplyPreviewData(2, "目标：沃玛森林 · 武器店老板 (142, 88)", 0.58f);

            // ---- 4. Top-Right: Live MiniMapDialog ----
            var miniMap = new MirScenes.Dialogs.MiniMapDialog
            {
                Parent = hudLayer,
                Location = new Point(uiW - 228 - 4, 4),
                Movable = false,
            };
            miniMap.ApplyPreviewData("比奇省 (332, 268)");

            // ---- 5. Top-Right Inner Column (flush-right 6px left of MiniMap, zero vertical gaps) ----
            int innerRight = miniMap.Location.X - 6;
            var buffStrip = new MirScenes.Dialogs.BuffDialog
            {
                Parent = hudLayer,
            };
            buffStrip.ApplyCompactPreviewData(new[]
            {
                (50, "14m", false), (48, "8m", false), (22, "42s", false), (52, "12s", true),
            });
            buffStrip.Location = new Point(innerRight - buffStrip.Size.Width, 6);

            var duraBtn = new MirScenes.Dialogs.DuraStatusDialog
            {
                Parent = hudLayer,
                Location = new Point(innerRight - 44, buffStrip.Location.Y + buffStrip.Size.Height + 4),
            };
            _ = new MirScenes.Dialogs.CharacterDuraPanel
            {
                Parent = hudLayer,
                Location = new Point(innerRight - 64, duraBtn.Location.Y + duraBtn.Size.Height + 4),
                Visible = true,
            };

            // ---- 6. Mid-Right: Live TargetSelectorDialog (flush under MiniMap) ----
            var targetSel = new MirScenes.Dialogs.TargetSelectorDialog
            {
                Parent = hudLayer,
                Location = new Point(uiW - 228 - 4, miniMap.Location.Y + miniMap.Size.Height + 4),
                Movable = false,
            };
            targetSel.ApplyPreviewData(
                new[]
                {
                    new TargetEntrySnapshot { ObjectId = 1001, Name = "精英_沃玛卫士", Distance = 3, PercentHealth = 64, IsMonster = true, IsBoss = true, Rarity = MonsterType.Elite, NameColour = MonsterRarityData.GetProfile(MonsterType.Elite).NameColour },
                    new TargetEntrySnapshot { ObjectId = 1002, Name = "稀有_半兽勇士", Distance = 5, PercentHealth = 88, IsMonster = true, Rarity = MonsterType.Rare, NameColour = MonsterRarityData.GetProfile(MonsterType.Rare).NameColour },
                    new TargetEntrySnapshot { ObjectId = 1003, Name = "非凡_钉耙猫", Distance = 7, PercentHealth = 100, IsMonster = true, Rarity = MonsterType.Uncommon, NameColour = MonsterRarityData.GetProfile(MonsterType.Uncommon).NameColour },
                    new TargetEntrySnapshot { ObjectId = 1004, Name = "森林雪人", Distance = 9, PercentHealth = 45, IsMonster = true, Rarity = MonsterType.Normal, NameColour = Color.White },
                },
                new[]
                {
                    new TargetEntrySnapshot { ObjectId = 2001, Name = "冰霜法神", Distance = 6, PercentHealth = 92, IsMonster = false, NameColour = Color.FromArgb(148, 214, 255) },
                },
                selectedId: 1001,
                lockedId: 1001,
                autoAttack: false);

            // ---- 7. Bottom-Left: Live ChatDialog at real 462x228 height ----
            int mainY = uiH - 192;
            var chatWin = new MirScenes.Dialogs.ChatDialog
            {
                Parent = hudLayer,
                Location = new Point(6, mainY - 228 - 4),
                Movable = false,
            };
            static RichTextSpan[] DSpans(params (string Text, Color Col)[] parts)
            {
                var arr = new RichTextSpan[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                    arr[i] = new RichTextSpan { Text = parts[i].Text, Color = parts[i].Col };
                return arr;
            }
            chatWin.ApplyPreviewData(228,
                DSpans(("[行会] ", Color.FromArgb(120, 232, 136)), ("沙巴克城主：", Color.FromArgb(255, 230, 146)), ("今晚 20:00 沙巴克攻城战集合！", Color.FromArgb(236, 236, 240))),
                DSpans(("[掉落] ", Color.FromArgb(255, 166, 98)), ("战神无双 击杀 ◆沃玛教主 获得了 ", Color.FromArgb(228, 224, 212)), ("[裁决之杖 +3]", Color.FromArgb(255, 224, 96))),
                DSpans(("[战斗] ", Color.FromArgb(255, 126, 114)), ("你的 烈火剑法 对 精英_沃玛卫士 造成 248 点暴击伤害！", Color.FromArgb(248, 206, 188))),
                DSpans(("[提示] ", Color.FromArgb(164, 214, 248)), ("已自动拾取 金币 x1,850、强效太阳水 x2", Color.FromArgb(210, 218, 226)))
            );

            // ---- 8. Bottom Center: Live MainDialog (980x192) ----
            var beltItems = new UserItem[6];
            for (int i = 0; i < 5; i++)
                beltItems[i] = MakeDemoItem(i < 3 ? ItemType.Potion : ItemType.Scroll, i < 3 ? "强效太阳水" : "回城卷", (ushort)(100 + i), count: (ushort)(i < 3 ? 18 : 6), skip: i);
            int[] fIcons = { 50, 48, 22, 52, 12, 6, 42, 34, 18, 26 };

            var mainHud = new MirScenes.Dialogs.MainDialog(980)
            {
                Parent = hudLayer,
                Location = new Point((uiW - 980) / 2, mainY),
            };
            mainHud.ApplyPreviewData(
                "比奇省 (332, 268)  ·  安全区",
                "战神无双", 42, 1280, 1420, 310, 380,
                0.684f, "EXP  68.42%   (1,710,500 / 2,500,000)",
                fIcons, beltItems, 61, 45, 1284500);

            return canvas;
        }

        // ------------------------------------------------------------------
        // 1. Live HUD & Multi-Tab Chat Showcase (Real MainDialog/ChatDialog/Target/Buff/MiniMap)
        // ------------------------------------------------------------------

        private static MirControl BuildFullHudAndChatCanvas()
        {
            Libraries.MagIcon?.TryGetAtlasFrameRegion(0, out _, out _, out _);

            var canvas = new MirControl
            {
                Size = new Size(992, 608),
                BackColour = Color.Transparent,
                DrawControlTexture = false,
            };
            Label(canvas, "新版主界面完整蓝图：聊天框 · 目标头像与 Buff · 迷你地图 · 底部龙首主 HUD 状态栏", 6, 4, Color.Gold, size: 9, width: 980, bold: true);

            // Top-Left: Live Multi-Tab ChatDialog (462x368)
            var chatWin = new MirScenes.Dialogs.ChatDialog
            {
                Parent = canvas,
                Location = new Point(6, 26),
                Movable = false,
            };
            static RichTextSpan[] Spans(params (string Text, Color Col)[] parts)
            {
                var arr = new RichTextSpan[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                    arr[i] = new RichTextSpan { Text = parts[i].Text, Color = parts[i].Col };
                return arr;
            }
            chatWin.ApplyPreviewData(
                Spans(("[系统] ", Color.FromArgb(255, 204, 102)), ("欢迎来到玛法大陆！当前版本支持中英文实时切换。", Color.FromArgb(228, 224, 212))),
                Spans(("[行会] ", Color.FromArgb(120, 232, 136)), ("沙巴克城主：", Color.FromArgb(255, 230, 146)), ("今晚 20:00 沙巴克攻城战集合！", Color.FromArgb(236, 236, 240))),
                Spans(("[附近] ", Color.FromArgb(212, 216, 226)), ("青云道长：", Color.FromArgb(156, 216, 255)), ("有人一起去沃玛寺庙三层吗？", Color.FromArgb(236, 236, 240))),
                Spans(("[掉落] ", Color.FromArgb(255, 166, 98)), ("战神无双 击杀 ◆沃玛教主 获得了 ", Color.FromArgb(228, 224, 212)), ("[裁决之杖 +3]", Color.FromArgb(255, 224, 96))),
                Spans(("[组队] ", Color.FromArgb(136, 212, 255)), ("冰霜法神：", Color.FromArgb(182, 226, 255)), ("坐标 ", Color.FromArgb(226, 226, 230)), ("比奇省(332,268)", Color.FromArgb(116, 238, 176)), (" 药水已补满", Color.FromArgb(226, 226, 230))),
                Spans(("[私聊] ", Color.FromArgb(255, 164, 218)), ("铁血狂刀 对你说：", Color.FromArgb(255, 186, 226)), ("裁决卖吗？25万金币收", Color.FromArgb(242, 236, 240))),
                Spans(("[任务] ", Color.FromArgb(255, 224, 128)), ("任务「猎杀沃玛教主」进度更新 (7/10)", Color.FromArgb(228, 224, 212))),
                Spans(("[战斗] ", Color.FromArgb(255, 126, 114)), ("你的 烈火剑法 对 半兽勇士 造成了 248 点暴击伤害！", Color.FromArgb(248, 206, 188))),
                Spans(("[提示] ", Color.FromArgb(164, 214, 248)), ("已自动拾取 金币 x1,850、强效太阳水 x2", Color.FromArgb(210, 218, 226)))
            );

            // Top-Middle: Live TargetPortraitDialog + Live BuffDialog + Live AutoPathBanner
            const int midX = 478;
            var tgtCard = new MirScenes.Dialogs.TargetPortraitDialog(null)
            {
                Parent = canvas,
                Location = new Point(midX, 26),
                Movable = false,
            };
            tgtCard.ApplyPreviewData("当前目标 · Boss 头像框", "◆沃玛教主 (Lv.45)", "首领 · 弱雷电 · 距离 4m", 0.64f, "HP 1,408 / 2,200 (64%)", locked: true, crestIconIndex: 50);

            var buffCard = new MirScenes.Dialogs.BuffDialog
            {
                Parent = canvas,
                Location = new Point(midX, 168),
            };
            buffCard.ApplyPreviewData(new[]
            {
                (50, "14m", false), (48, "8m", false), (22, "42s", false), (12, "3m", false), (52, "12s", true),
            });

            var navCard = new AutoPathBanner
            {
                Parent = canvas,
                Location = new Point(midX, 294),
                Movable = false,
            };
            navCard.ApplyPreviewData(2, "目标：沃玛森林 · 武器店老板 (142, 88)", 0.58f);

            // Top-Right: Live MiniMapDialog (228x368)
            var mmWin = new MirScenes.Dialogs.MiniMapDialog
            {
                Parent = canvas,
                Location = new Point(758, 26),
                Movable = false,
            };
            mmWin.ApplyPreviewData("比奇省 (332, 268)");

            // Bottom Full-Width Live MainDialog (980x192)
            var beltItems = new UserItem[6];
            for (int i = 0; i < 5; i++)
                beltItems[i] = MakeDemoItem(i < 3 ? ItemType.Potion : ItemType.Scroll, i < 3 ? "强效太阳水" : "回城卷", (ushort)(100 + i), count: (ushort)(i < 3 ? 18 : 6), skip: i);
            int[] fIcons = { 50, 48, 22, 52, 12, 6, 42, 34, 18, 26 };

            var hudWin = new MirScenes.Dialogs.MainDialog(980)
            {
                Parent = canvas,
                Location = new Point(6, 404),
            };
            hudWin.ApplyPreviewData(
                "比奇省 (332, 268)  ·  安全区",
                "战神无双", 42, 1280, 1420, 310, 380,
                0.684f, "EXP  68.42%   (1,710,500 / 2,500,000)",
                fIcons, beltItems, 61, 45, 1284500);

            return canvas;
        }

        // ------------------------------------------------------------------
        // 4. NPC Dialog (NPC 对话) & NPC Goods Shop (NPC 商店)
        // ------------------------------------------------------------------

        private static void BuildNpcDialogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.NPCDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };
            var lines = new System.Collections.Generic.List<string>
            {
                "欢迎光临比奇城最好的铁匠铺，勇士！",
                "近来沃玛森林的魔物越发猖獗，没有一把称手的兵器可不行。",
                "我可以为你修理磨损的装备，或者锻造更加锋利的武器。",
                "",
                "<购买武器装备/@buy>          <出售闲置武器/@sell>",
                "<普通修理/@repair>          <特殊精修 (不降持久)/@s_repair>",
                "<武器升级与炼制/@upgrade>          <查看强化规则/@rules>",
                "<[任务] 收集黑铁矿石 (可提交)/@quest>",
                "<离开对话/@Exit>",
                "",
                "提示：所有超链接使用 MirRichTextLine 单遍渲染，支持悬停高亮与精准点击。",
            };
            dlg.ApplyPreviewData(
                "比奇省 · 铁匠铺老板",
                "武器锻造与修理 · NPC 对话",
                lines,
                "可提交任务奖励预览：收集黑铁矿石",
                new[] { FindItemImage(ItemType.Weapon, 0), FindItemImage(ItemType.Ore, 1), FindItemImage(ItemType.Potion, 2) },
                new[] { 1, 1, 10 },
                "经验值 +25,000\n金币 +15,000  ·  声望 +2",
                "状态：✓ 已达成目标 (黑铁矿石 5/5)");
        }

        private static void BuildNpcShopBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.NPCGoodsDialog(PanelType.Buy)
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };

            UserItem ShopItem(string name, ItemType type, ushort fallbackImg, uint price, int skip, int minDc = 0, int maxDc = 0, int minAc = 0, int maxAc = 0, int reqLv = 0, byte weight = 10, ushort dura = 28000)
            {
                var item = MakeDemoItem(type, name, fallbackImg, count: 1, skip: skip);
                var cloned = new ItemInfo
                {
                    Index = item.Info.Index,
                    Name = name,
                    Type = type,
                    Image = item.Info.Image,
                    Price = price,
                    Weight = weight,
                    Durability = dura,
                    StackSize = (ushort)(type == ItemType.Potion || type == ItemType.Scroll ? 20 : 1),
                    RequiredType = RequiredType.Level,
                    RequiredAmount = (byte)reqLv,
                    Stats = new Stats(),
                };
                if (maxDc > 0) { cloned.Stats[Stat.MinDC] = minDc; cloned.Stats[Stat.MaxDC] = maxDc; }
                if (maxAc > 0) { cloned.Stats[Stat.MinAC] = minAc; cloned.Stats[Stat.MaxAC] = maxAc; }
                return new UserItem(cloned) { UniqueID = (ulong)(9000 + skip * 10 + (int)type), IsShopItem = true, CurrentDura = dura, MaxDura = dura, Count = 1 };
            }

            var demoGoods = new[]
            {
                ShopItem("炼狱", ItemType.Weapon, 142, 185000, 0, minDc: 0, maxDc: 25, reqLv: 26, weight: 60),
                ShopItem("井中月", ItemType.Weapon, 143, 320000, 1, minDc: 7, maxDc: 22, reqLv: 28, weight: 58),
                ShopItem("修罗", ItemType.Weapon, 144, 68000, 2, minDc: 0, maxDc: 20, reqLv: 22, weight: 40),
                ShopItem("重盔甲 (男)", ItemType.Armour, 60, 42000, 0, minAc: 4, maxAc: 7, reqLv: 22, weight: 23),
                ShopItem("强效太阳水", ItemType.Potion, 100, 1200, 0, weight: 1, dura: 1000),
                ShopItem("随机传送卷", ItemType.Scroll, 110, 450, 0, weight: 1, dura: 1000),
            };
            dlg.ApplyPreviewData("比奇武器店 · 商店交易", demoGoods, 1284500);
        }

        // ------------------------------------------------------------------
        // 5. Quest Log (任务日志) & Mail / Parcel (邮件包裹)
        // ------------------------------------------------------------------

        private static void BuildQuestLogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.QuestDiaryDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };

            ClientQuestProgress MakeQuest(int id, string name, string grp, int lv, string task, bool done, uint exp, uint gold, string[] desc = null)
            {
                var qi = new ClientQuestInfo
                {
                    Index = id,
                    Name = name,
                    Group = grp,
                    MinLevelNeeded = lv,
                    RewardExp = exp,
                    RewardGold = gold,
                    Description = desc != null ? new System.Collections.Generic.List<string>(desc) : new System.Collections.Generic.List<string>(),
                    TaskDescription = new System.Collections.Generic.List<string> { task },
                };
                return new ClientQuestProgress
                {
                    Id = id,
                    QuestInfo = qi,
                    Taken = true,
                    Completed = done,
                    TaskList = new System.Collections.Generic.List<string> { task },
                };
            }

            var demoQuests = new System.Collections.Generic.List<ClientQuestProgress>
            {
                MakeQuest(1, "沃玛教主的威胁", "主线", 30, "击杀沃玛护卫 7/10", false, 80000, 50000, new[]
                {
                    "比奇城主委托你前往沃玛寺庙，清剿沃玛护卫并带回沃玛号角。",
                    "接取 NPC：比奇城主 (332, 268)",
                    "交付 NPC：比奇城主 (332, 268)",
                }),
                MakeQuest(2, "收集黑铁矿石", "支线", 24, "黑铁矿石 5/5", true, 25000, 15000),
                MakeQuest(3, "比奇城防巡逻", "日常", 20, "巡逻检查点 2/3", false, 12000, 8000),
                MakeQuest(4, "毒蛇山谷清剿", "悬赏", 22, "红蛇 0/15", false, 18000, 10000),
                MakeQuest(5, "矿洞深处的异动", "主线", 26, "探索僵尸洞 1/1", true, 32000, 20000),
            };
            dlg.ApplyPreviewData(demoQuests, completedCount: 48,
                rewardImages: new[] { FindItemImage(ItemType.Weapon, 0), FindItemImage(ItemType.Ring, 1), FindItemImage(ItemType.Potion, 2), FindItemImage(ItemType.Potion, 3) },
                rewardCounts: new[] { 1, 1, 10, 10 });
        }

        private static void BuildMailDialogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.MailListDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };

            var demoMails = new System.Collections.Generic.List<ClientMail>
            {
                new ClientMail
                {
                    MailID = 1, SenderName = "寄售拍卖行", Opened = false, Collected = false, Gold = 237500,
                    Message = "【成交】您寄售的「裁决之杖」已售出\n尊敬的 战神无双：您寄售的物品「裁决之杖 +3」已被玩家「青云道长」拍下！扣除 5% 手续费后，实得货款 237,500 金币及赠品包裹已附在下方，请在 30 天内查收。",
                },
                new ClientMail
                {
                    MailID = 2, SenderName = "沙巴克城主", Opened = false, Collected = false, Gold = 50000,
                    Message = "攻城战补给包裹发放\n今晚 20:00 沙巴克皇宫集合，补给药水请提前查收！",
                },
                new ClientMail
                {
                    MailID = 3, SenderName = "铁血狂刀", Opened = true, Collected = true, Gold = 0,
                    Message = "黑铁矿石已寄出，请查收\n祝你升级武器一路成功！",
                },
            };
            dlg.ApplyPreviewData(demoMails,
                dateLabels: new[] { "10分钟前", "2小时前", "昨天" },
                attachImages: new[] { FindItemImage(ItemType.Gem, 0), FindItemImage(ItemType.Potion, 1), FindItemImage(ItemType.Potion, 2) },
                attachCounts: new[] { 1, 1, 15 });
        }

        // ------------------------------------------------------------------
        // 6. Guild Management (行会管理) & Group/Friend Social (组队好友)
        // ------------------------------------------------------------------

        private static void BuildGuildDialogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.GuildDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };
            dlg.ApplyPreviewData(
                "沙巴克荣耀 (Lv.5)", "战神无双", 24, 86,
                "今晚 20:00 全员沙巴克皇宫集合，行会仓库已补充强效太阳水！",
                0.78f, 8450000,
                new[]
                {
                    ("战神无双", "沙城城主", "战士 Lv.42", "● 在线", true, true),
                    ("青云道长", "副会长", "道士 Lv.39", "● 在线", true, false),
                    ("冰霜法神", "护法长老", "法师 Lv.38", "● 在线", true, false),
                    ("铁血狂刀", "先锋队长", "战士 Lv.36", "● 在线", true, false),
                    ("暗影刺客", "精英成员", "刺客 Lv.34", "● 在线", true, false),
                    ("灵韵弓手", "正式成员", "弓手 Lv.31", "○ 2小时前", false, false),
                    ("沧海一粟", "正式成员", "道士 Lv.29", "○ 昨天", false, false),
                });
        }

        private static void BuildSocialDialogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.GroupDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };
            dlg.ApplyPreviewData(
                new[]
                {
                    ("★ 战神无双", "Lv.42 战士 · 比奇省", 0.90f, 0.82f, true),
                    ("  青云道长", "Lv.39 道士 · 比奇省", 0.76f, 0.64f, false),
                    ("  冰霜法神", "Lv.38 法师 · 沃玛森林", 0.52f, 0.91f, false),
                },
                new[]
                {
                    ("铁血狂刀", "战士 Lv.36 · 盟重省土城", true, true),
                    ("青云道长", "道士 Lv.39 · 当前同队", true, false),
                    ("冰霜法神", "法师 Lv.38 · 沃玛森林", true, false),
                    ("暗影刺客", "刺客 Lv.34 · 离线 (3小时前)", false, false),
                },
                totalFriends: 12, blacklistCount: 1);
        }

        // ------------------------------------------------------------------
        // 7. Personal Storage (个人仓库) & TrustMerchant Market (寄售拍卖行)
        // ------------------------------------------------------------------

        private static void BuildStorageDialogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.StorageDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };
            ItemType[] items =
            {
                ItemType.Weapon, ItemType.Weapon, ItemType.Armour, ItemType.Helmet, ItemType.Necklace, ItemType.Ring, ItemType.Ring, ItemType.Bracelet,
                ItemType.Ore, ItemType.Ore, ItemType.Ore, ItemType.Gem, ItemType.Gem, ItemType.Book, ItemType.Book, ItemType.Scroll,
                ItemType.Potion, ItemType.Potion, ItemType.Stone, ItemType.Belt, ItemType.Boots,
            };
            var demoStorage = new UserItem[160];
            for (int i = 0; i < items.Length; i++)
            {
                ushort cnt = (ushort)(i is 8 or 9 or 10 or 16 or 17 ? 20 : 1);
                demoStorage[i] = MakeDemoItem(items[i], items[i].ToString(), (ushort)(120 + i), count: cnt, skip: i % 4);
            }
            dlg.ApplyPreviewData("比奇仓库保管员 · 个人仓库", demoStorage, 12500000, items.Length, 120, "500000");
        }

        private static void BuildMarketDialogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new MirScenes.Dialogs.TrustMerchantDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
            };

            ClientAuction MakeListing(ulong id, string name, ItemType type, ushort fallbackImg, int skip, string seller, uint price, int minDc = 0, int maxDc = 0, int minMc = 0, int maxMc = 0, int minAc = 0, int maxAc = 0, int luck = 0)
            {
                var baseItem = MakeDemoItem(type, name, fallbackImg, count: 1, skip: skip);
                var cloned = new ItemInfo
                {
                    Index = baseItem.Info.Index,
                    Name = name,
                    Type = type,
                    Image = baseItem.Info.Image,
                    StackSize = 1,
                    Durability = 28000,
                    Stats = new Stats(),
                };
                if (maxDc > 0) { cloned.Stats[Stat.MinDC] = minDc; cloned.Stats[Stat.MaxDC] = maxDc; }
                if (maxMc > 0) { cloned.Stats[Stat.MinMC] = minMc; cloned.Stats[Stat.MaxMC] = maxMc; }
                if (maxAc > 0) { cloned.Stats[Stat.MinAC] = minAc; cloned.Stats[Stat.MaxAC] = maxAc; }
                if (luck > 0) cloned.Stats[Stat.Luck] = luck;
                return new ClientAuction
                {
                    AuctionID = id,
                    Item = new UserItem(cloned) { UniqueID = id, Count = 1, CurrentDura = 28000, MaxDura = 28000 },
                    Seller = seller,
                    Price = price,
                    ItemType = MarketItemType.Consign,
                    ConsignmentDate = DateTime.Now,
                };
            }

            var demoListings = new System.Collections.Generic.List<ClientAuction>
            {
                MakeListing(1, "裁决之杖 +7", ItemType.Weapon, 142, 2, "铁血狂刀", 1850000, minDc: 0, maxDc: 37, luck: 3),
                MakeListing(2, "骨玉权杖 +4", ItemType.Weapon, 143, 0, "冰霜法神", 680000, minMc: 2, maxMc: 10),
                MakeListing(3, "天魔神甲", ItemType.Armour, 60, 1, "沙巴克城主", 2400000, minAc: 5, maxAc: 12),
                MakeListing(4, "麻痹戒指", ItemType.Ring, 280, 0, "隐世高人", 9999000, minDc: 0, maxDc: 1),
                MakeListing(5, "烈火剑法秘籍", ItemType.Book, 170, 0, "比奇书商", 320000),
                MakeListing(6, "黑铁矿石 x10", ItemType.Ore, 180, 0, "矿洞老矿工", 45000),
            };
            dlg.ApplyPreviewData(demoListings, 1284500, totalPages: 12, totalCount: 72);
        }

        // ------------------------------------------------------------------
        // 8. BigMap & Cross-Map Nav (大地图) + Options & Keybinds (系统设置)
        // ------------------------------------------------------------------

        private static void BuildBigMapBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new Client.MirScenes.Dialogs.BigMapDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
                Visible = true,
            };
            dlg.ApplyPreviewData();
        }

        private static void BuildOptionDialogBlueprint(MirControl parent, int x0, int y0)
        {
            var dlg = new Client.MirScenes.Dialogs.OptionDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
                Visible = true,
            };
            dlg.ApplyPreviewData();
        }

        // ------------------------------------------------------------------
        // 9. Mobile Responsive Landscape Combat HUD (10 Configurable Skills + Sleek Inset Overlays + Ornate MiniMap)
        // ------------------------------------------------------------------

        private static MirControl BuildMobileResponsiveBlueprint()
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            Libraries.MagIcon?.TryGetAtlasFrameRegion(0, out _, out _, out _);

            var canvas = new MirControl
            {
                Size = new Size(992, 566),
                BackColour = Color.Transparent,
                DrawControlTexture = false,
            };
            Label(canvas, "移动端横屏战斗 HUD 蓝图（简洁细金框任务/目标/聚合菜单 · 雕花小地图 · 10 技能全自由轮盘）", 6, 4, Color.Gold, size: 9, width: 980, bold: true);

            var phone = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(6, 26), Size = new Size(980, 532),
                FooterStyle = WindowFooterStyle.Slim, ShowHeader = false, ShowWatermark = false, Movable = false,
            };
            var pc = phone.ContentBounds;

            var arena = new StyledCanvasPanel
            {
                Parent = phone, Theme = T, Location = new Point(pc.X + 2, pc.Y + 2), Size = new Size(pc.Width - 4, pc.Height - 4),
                Painter = r =>
                {
                    DXManager.FillRect(new Rectangle(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12), Color.FromArgb(245, 18, 21, 18));
                    for (int gx = r.X + 44; gx < r.Right - 16; gx += 76)
                        DXManager.FillRect(new Rectangle(gx, r.Y + 10, 1, r.Height - 20), Color.FromArgb(20, 168, 142, 92));
                    for (int gy = r.Y + 40; gy < r.Bottom - 16; gy += 58)
                        DXManager.FillRect(new Rectangle(r.X + 10, gy, r.Width - 20, 1), Color.FromArgb(20, 168, 142, 92));

                    // Bottom-left virtual joystick pad
                    int jx = r.X + 76, jy = r.Y + 418;
                    DXManager.StrokeRect(new Rectangle(jx - 52, jy - 52, 104, 104), Color.FromArgb(145, 184, 152, 92), 2);
                    DXManager.FillRect(new Rectangle(jx - 50, jy - 50, 100, 100), Color.FromArgb(78, 22, 18, 14));
                    DXManager.FillRect(new Rectangle(jx - 20, jy - 20, 40, 40), Color.FromArgb(172, 186, 148, 78));
                    DXManager.StrokeRect(new Rectangle(jx - 20, jy - 20, 40, 40), Color.FromArgb(235, 245, 218, 146), 1);
                },
            };

            // 1. Top-Left: Compact Dragon-Crest Orb + Player Status Pill (sleek MirInsetBox)
            var mOrb = new MirVitalOrb { Parent = arena, Theme = T, Location = new Point(10, 4), Size = new Size(76, 90), ShowPrefix = false };
            mOrb.SetVitals(1280, 1420, 310, 380, hpOnly: false);
            var infoPill = new MirInsetBox { Parent = arena, Theme = T, Location = new Point(90, 12), Size = new Size(184, 72) };
            Label(infoPill, "战神无双  Lv.42", 10, 5, Color.FromArgb(255, 228, 142), size: 9, width: 120, bold: true);
            Label(infoPill, "和平", 136, 6, Color.FromArgb(148, 224, 168), size: 7, width: 38, right: true);
            _ = new MirSkinProgressBar { Parent = infoPill, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(10, 27), Size = new Size(164, 9), Ratio = 0.90f };
            _ = new MirSkinProgressBar { Parent = infoPill, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Mp, Location = new Point(10, 40), Size = new Size(164, 8), Ratio = 0.82f };
            _ = new MirSkinProgressBar { Parent = infoPill, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Xp, Location = new Point(10, 53), Size = new Size(164, 8), Ratio = 0.68f };

            // 2. Mid-Left: Sleek Lightweight Collapsible Quest Tracker (MirInsetBox chrome)
            var qPanel = new MirInsetBox { Parent = arena, Theme = T, Location = new Point(10, 100), Size = new Size(216, 152) };
            Label(qPanel, "当前任务", 10, 6, Color.FromArgb(255, 226, 146), size: 8, width: 120, bold: true);
            _ = new MirSkinButton { Parent = qPanel, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(188, 6), Size = new Size(20, 16), Text = "−" };
            _ = new MirDivider { Parent = qPanel, Theme = T, Location = new Point(8, 25), Size = new Size(200, 4) };

            var qCard1 = new MirHighlightCard { Parent = qPanel, Theme = T, Selected = true, Location = new Point(8, 32), Size = new Size(200, 48) };
            Label(qCard1, "★ 沃玛教主的威胁", 6, 4, Color.FromArgb(255, 228, 134), size: 8, width: 134, bold: true);
            Label(qCard1, "寻路▸", qCard1.Size.Width - 44, 5, Color.FromArgb(124, 228, 255), size: 7, width: 38, right: true, bold: true);
            Label(qCard1, "击杀沃玛护卫 7/10", 6, 21, Color.FromArgb(206, 210, 218), size: 7, width: 120);
            _ = new MirSkinProgressBar { Parent = qCard1, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Xp, Location = new Point(6, 37), Size = new Size(qCard1.Size.Width - 12, 6), Ratio = 0.70f };

            var qCard2 = new MirHighlightCard { Parent = qPanel, Theme = T, Selected = false, Location = new Point(8, 84), Size = new Size(200, 30) };
            Label(qCard2, "✓ 收集黑铁矿石  (可交付)", 6, 6, Color.FromArgb(136, 232, 152), size: 7, width: qCard2.Size.Width - 12);

            var qCard3 = new MirHighlightCard { Parent = qPanel, Theme = T, Selected = false, Location = new Point(8, 118), Size = new Size(200, 26) };
            Label(qCard3, "• 比奇城防巡逻  (2/3)", 6, 4, Color.FromArgb(204, 206, 214), size: 7, width: qCard3.Size.Width - 12);

            // 3. Top-Center: Compact Locked Elite Pill + In-World Red >>精英_沃玛卫士<<
            var mTgt = new MirInsetBox { Parent = arena, Theme = T, Location = new Point(286, 12), Size = new Size(264, 52) };
            Label(mTgt, "精英_沃玛卫士 (Lv.45 · 4m)", 10, 5, MonsterRarityData.GetProfile(MonsterType.Elite).NameColour, size: 8, width: 178, bold: true);
            _ = new MirSkinButton { Parent = mTgt, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(192, 5), Size = new Size(64, 18), Text = "★ 已锁定", Active = true };
            _ = new MirSkinProgressBar { Parent = mTgt, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(10, 30), Size = new Size(244, 11), Ratio = 0.64f };

            var mobLine = new MirRichTextLine { Parent = arena, Location = new Point(286, 188), Size = new Size(176, 20), Font = new Font(Settings.FontName, 10F, FontStyle.Bold), OutLine = true, NotControl = true };
            mobLine.SetSpans(new[]
            {
                new RichTextSpan { Text = ">>", Color = Color.FromArgb(255, 66, 58) },
                new RichTextSpan { Text = "精英_沃玛卫士", Color = MonsterRarityData.GetProfile(MonsterType.Elite).NameColour },
                new RichTextSpan { Text = "<<", Color = Color.FromArgb(255, 66, 58) },
            });
            _ = new MirSkinProgressBar { Parent = arena, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(288, 212), Size = new Size(110, 7), Ratio = 0.64f };

            // 4. Top-Right: Aggregate Menu Trigger Button + Sleek MirInsetBox Popover (Image #15 style)
            var aggBtn = new MirHudIconButton { Parent = arena, Theme = T, Kind = MirHudIconKind.MenuMedallion, Location = new Point(708, 10), Size = new Size(46, 46) };
            aggBtn.ForcePreviewState(hover: true, pressed: false);
            Label(arena, "聚合菜单", 702, 55, Color.FromArgb(255, 226, 138), size: 7, width: 58, center: true, bold: true);

            var aggMenu = new MirInsetBox { Parent = arena, Theme = T, Location = new Point(494, 76), Size = new Size(262, 128) };
            Label(aggMenu, "更多功能菜单（点击龙徽展开）", 10, 6, Color.FromArgb(255, 226, 146), size: 8, width: 210, bold: true);
            _ = new MirSkinButton { Parent = aggMenu, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(234, 6), Size = new Size(20, 16), Text = "×" };
            _ = new MirDivider { Parent = aggMenu, Theme = T, Location = new Point(8, 25), Size = new Size(246, 4) };
            MirHudIconKind[] aggIcons = { MirHudIconKind.Character, MirHudIconKind.Inventory, MirHudIconKind.Skills, MirHudIconKind.Quests, MirHudIconKind.Options };
            string[] aggIconNames = { "角色", "背包", "技能", "任务", "设置" };
            for (int i = 0; i < aggIcons.Length; i++)
            {
                int ix = 12 + i * 48;
                _ = new MirHudIconButton { Parent = aggMenu, Theme = T, Kind = aggIcons[i], Location = new Point(ix + 6, 33), Size = new Size(30, 30) };
                Label(aggMenu, aggIconNames[i], ix, 64, Color.FromArgb(228, 224, 212), size: 7, width: 42, center: true);
            }
            _ = new MirDivider { Parent = aggMenu, Theme = T, Location = new Point(8, 86), Size = new Size(246, 4) };
            string[] aggMore = { "行会", "交易", "邮件", "寄售", "商城" };
            for (int i = 0; i < aggMore.Length; i++)
                _ = new MirSkinButton { Parent = aggMenu, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(10 + i * 49, 95), Size = new Size(45, 22), Text = aggMore[i] };

            // 5. Top-Right: Ornate Gold-Framed Mobile MiniMap (keeps MirWindowFrame gold flourishes!)
            var mmWin = new MirWindowFrame
            {
                Parent = arena, Theme = T, Location = new Point(766, 8), Size = new Size(180, 122),
                FooterStyle = WindowFooterStyle.Slim, ShowHeader = false, ShowWatermark = false, Movable = false,
            };
            var mmc = mmWin.ContentBounds;
            Label(mmWin, "比奇省 (332,268)", mmc.X + 2, mmc.Y - 2, Color.FromArgb(255, 226, 146), size: 7, width: 112, bold: true);
            Label(mmWin, "大地图▸", mmc.Right - 46, mmc.Y - 2, Color.FromArgb(128, 222, 255), size: 7, width: 44, right: true);
            _ = new StyledCanvasPanel
            {
                Parent = mmWin, Theme = T, Location = new Point(mmc.X + 2, mmc.Y + 15), Size = new Size(mmc.Width - 4, mmc.Height - 16),
                Painter = r =>
                {
                    var inner = new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8);
                    DXManager.FillRect(inner, Color.FromArgb(245, 22, 28, 22));
                    DXManager.StrokeRect(new Rectangle(inner.X + 34, inner.Y + 12, 76, 48), Color.FromArgb(200, 128, 110, 74), 1);
                    DXManager.FillRect(new Rectangle(inner.X + 68, inner.Y + 2, 6, inner.Height - 4), Color.FromArgb(135, 86, 74, 52));
                    DXManager.FillRect(new Rectangle(inner.X + 2, inner.Y + 32, inner.Width - 4, 6), Color.FromArgb(135, 86, 74, 52));
                    for (int k = 0; k < 5; k++)
                        DXManager.FillRect(new Rectangle(inner.X + 70 + k * 7, inner.Y + 34 - k * 5, 3, 3), Color.FromArgb(230, 255, 214, 96));
                    DXManager.FillRect(new Rectangle(inner.X + 68, inner.Y + 33, 5, 5), Color.White);
                    DXManager.FillRect(new Rectangle(inner.X + 46, inner.Y + 20, 4, 4), Color.FromArgb(255, 92, 232, 118));
                    DXManager.FillRect(new Rectangle(inner.X + 108, inner.Y + 13, 5, 5), Color.FromArgb(255, 255, 218, 68));
                    DXManager.FillRect(new Rectangle(inner.X + 22, inner.Y + 52, 4, 4), Color.FromArgb(255, 236, 72, 66));
                },
            };

            // 6. Mid-Right: Sleek MirInsetBox Mobile Target List (compact, thin gold rim)
            var tPanel = new MirInsetBox { Parent = arena, Theme = T, Location = new Point(766, 134), Size = new Size(180, 144) };
            int mtw = (164 - 6) / 2;
            _ = new MirSkinButton { Parent = tPanel, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(8, 7), Size = new Size(mtw, 18), Text = "怪物(4)", Selected = true };
            _ = new MirSkinButton { Parent = tPanel, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(8 + mtw + 6, 7), Size = new Size(164 - mtw - 6, 18), Text = "玩家(1)" };

            void AddMobTargetRow(int idx, string name, int dist, float hp, Color nc, bool sel, bool lck)
            {
                int ry = 30 + idx * 28;
                var rl = new MirRichTextLine { Parent = tPanel, Location = new Point(10, ry), Size = new Size(130, 16), Font = new Font(Settings.FontName, 7.5F), OutLine = true, NotControl = true };
                if (lck)
                    rl.SetSpans(new[] { new RichTextSpan { Text = ">>", Color = Color.FromArgb(255, 68, 62) }, new RichTextSpan { Text = name, Color = nc }, new RichTextSpan { Text = "<<", Color = Color.FromArgb(255, 68, 62) } });
                else if (sel)
                    rl.SetSpans(new[] { new RichTextSpan { Text = ">", Color = Color.FromArgb(255, 218, 114) }, new RichTextSpan { Text = name, Color = nc }, new RichTextSpan { Text = "<", Color = Color.FromArgb(255, 218, 114) } });
                else
                    rl.SetSpans(new[] { new RichTextSpan { Text = name, Color = nc } });
                Label(tPanel, $"{dist}m", 142, ry, Color.FromArgb(192, 196, 206), size: 7, width: 28, right: true);
                _ = new MirSkinProgressBar { Parent = tPanel, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(10, ry + 17), Size = new Size(160, 5), Ratio = hp };
            }
            AddMobTargetRow(0, "精英_沃玛卫士", 3, 0.64f, MonsterRarityData.GetProfile(MonsterType.Elite).NameColour, true, true);
            AddMobTargetRow(1, "稀有_半兽勇士", 5, 0.88f, MonsterRarityData.GetProfile(MonsterType.Rare).NameColour, true, false);
            AddMobTargetRow(2, "非凡_钉耙猫", 7, 1.00f, MonsterRarityData.GetProfile(MonsterType.Uncommon).NameColour, false, false);

            _ = new MirSkinButton { Parent = tPanel, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(8, 118), Size = new Size(mtw, 18), Text = "★ 锁敌", Active = true };
            _ = new MirSkinButton { Parent = tPanel, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(8 + mtw + 6, 118), Size = new Size(164 - mtw - 6, 18), Text = "自动打怪" };

            // 7. Bottom-Left: Virtual Joystick + Quick Potions + Compact Chat Ticker
            Label(arena, "虚拟摇杆", 34, 472, Color.FromArgb(212, 204, 180), size: 7, width: 84, center: true);
            _ = new MirItemSlot { Parent = arena, Theme = T, Location = new Point(142, 396), Size = new Size(42, 38), ItemImageIndex = FindItemImage(ItemType.Potion, 0), Count = 18 };
            _ = new MirItemSlot { Parent = arena, Theme = T, Location = new Point(142, 442), Size = new Size(42, 38), ItemImageIndex = FindItemImage(ItemType.Potion, 1), Count = 12 };

            var mChat = new MirInsetBox { Parent = arena, Theme = T, Location = new Point(194, 396), Size = new Size(272, 86) };
            Label(mChat, "[行会] 城主：今晚 20:00 沙巴克集合！\n[掉落] 获得 [裁决之杖 +3]\n[提示] 自动战斗已开启", 8, 6, Color.FromArgb(222, 220, 210), size: 7, width: 256);
            _ = new MirSkinButton { Parent = mChat, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(8, 62), Size = new Size(50, 17), Text = "附近 ▾" };
            _ = new MirSkinButton { Parent = mChat, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(64, 62), Size = new Size(198, 17), Text = "点击输入聊天 / 语音..." };

            // 8. Bottom-Right: 10-Skill Fully Configurable Wheel (Primary Slot 1 + Inner 2-5 + Outer 6-10)
            // Normal attack is just a configurable skill slot (Wizards/Taoists can bind Thunder/SoulFireBall to Primary Slot 1!)
            _ = new MirSkinButton { Parent = arena, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(632, 388), Size = new Size(94, 26), Text = "自动战斗" };
            _ = new MirSkinButton { Parent = arena, Theme = T, Location = new Point(632, 420), Size = new Size(94, 26), Text = "一键拾取" };
            _ = new MirSkinButton { Parent = arena, Theme = T, Location = new Point(632, 452), Size = new Size(94, 26), Text = "10技能配置" };

            // Primary Anchor Slot 1 (large 62x56 thumb pad — configurable to Normal Attack or main class spell)
            var mainPad = new MirItemSlot { Parent = arena, Theme = T, Location = new Point(876, 424), Size = new Size(62, 56), Selected = true };
            _ = new MirSpriteBox { Parent = mainPad, Location = new Point(3, 3), Size = new Size(56, 50), Library = Libraries.MagIcon, Index = 50, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
            Label(mainPad, "主位", 3, 2, Color.FromArgb(255, 232, 138), size: 7, width: 32, bold: true);

            // Surrounding 9 Skill Slots (Inner 4: slots 2-5, Outer 5: slots 6-10)
            (int Icon, Point Pos)[] ninePads =
            {
                // Inner arc (2..5)
                (48, new Point(816, 438)), (22, new Point(810, 386)), (52, new Point(850, 342)), (6,  new Point(900, 366)),
                // Outer arc (6..10)
                (12, new Point(756, 438)), (42, new Point(750, 386)), (34, new Point(764, 336)), (18, new Point(810, 292)), (26, new Point(866, 292)),
            };
            for (int i = 0; i < ninePads.Length; i++)
            {
                var sPad = new MirItemSlot { Parent = arena, Theme = T, Location = ninePads[i].Pos, Size = new Size(44, 40) };
                _ = new MirSpriteBox { Parent = sPad, Location = new Point(2, 2), Size = new Size(40, 36), Library = Libraries.MagIcon, Index = ninePads[i].Icon, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
                Label(sPad, $"{i + 2}", 2, 1, Color.FromArgb(255, 228, 134), size: 7, width: 16, bold: true);
            }

            return canvas;
        }

        // ------------------------------------------------------------------
        // 10. Mobile 10-Skill Placement & Thumb-Wheel Editor Blueprint (Normal Attack = Configurable Skill)
        // ------------------------------------------------------------------

        private static MirControl BuildMobileSkillPlacementBlueprint()
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            Libraries.MagIcon?.TryGetAtlasFrameRegion(0, out _, out _, out _);

            var canvas = new MirControl
            {
                Size = new Size(992, 566),
                BackColour = Color.Transparent,
                DrawControlTexture = false,
            };
            Label(canvas, "移动端技能放置蓝图：10 技能全自由轮盘（普攻可自由替换 · 法师/道士可将主位设为雷电/火符）", 6, 4, Color.Gold, size: 9, width: 980, bold: true);

            var win = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(6, 26), Size = new Size(980, 532),
                FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "移动端技能放置 · 10 技能全自由轮盘 (普攻可替换)", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            // Left Column (414px): Learned Skill Pool (including Normal Attack as a standard assignable skill)
            int lx = c.X + 4;
            int lw = 414;
            var sTabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(lx, c.Y + 4), Size = new Size(lw, 23) };
            sTabs.SetTabs("全部技能 (12)", "主动绝学", "护体控制", "基础 / 普攻");
            sTabs.SelectedIndex = 0;

            int poolY = c.Y + 33;
            int poolH = 318;
            var poolBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(lx, poolY), Size = new Size(lw - 14, poolH) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(lx + lw - 12, poolY), Size = new Size(12, poolH), Maximum = 12, Value = 0 };

            (string Name, string Desc, int Icon, string SlotTag, bool Sel)[] pool =
            {
                ("烈火剑法 Lv.3", "MP 7 · CD 10s · 下次攻击 260% 火焰伤害", 50, "主位 1", true),
                ("普通攻击 (基础)", "无消耗 · 法师/道士中后期可卸下换雷电/火符", 6, "槽位 5", false),
                ("半月弯刀 Lv.3", "MP 3 · 扇形范围剑气，清怪核心", 48, "槽位 2", false),
                ("刺杀剑术 Lv.3", "MP 0 · 隔位无视防御剑气", 22, "槽位 3", false),
                ("野蛮冲撞 Lv.2", "MP 5 · CD 8s · 突进撞退目标", 52, "槽位 4", false),
                ("逐日剑法 Lv.2", "MP 12 · CD 12s · 4 格直线强力剑气", 12, "槽位 6", false),
                ("开天斩 Lv.1", "MP 15 · CD 15s · 破盾重击斩杀", 42, "槽位 7", false),
            };
            for (int i = 0; i < pool.Length; i++)
            {
                var sk = pool[i];
                var row = new MirHighlightCard { Parent = poolBox, Theme = T, Selected = sk.Sel, Location = new Point(6, 6 + i * 44), Size = new Size(poolBox.Size.Width - 12, 40) };
                var ic = new MirItemSlot { Parent = row, Theme = T, Location = new Point(4, 3), Size = new Size(36, 34) };
                _ = new MirSpriteBox { Parent = ic, Location = new Point(2, 2), Size = new Size(32, 30), Library = Libraries.MagIcon, Index = sk.Icon, ScaleToFit = true, AllowUpscale = true, Pad = 1f };
                Label(row, sk.Name, 46, 3, sk.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240), size: 8, width: 180, bold: true);
                Label(row, sk.Desc, 46, 21, Color.FromArgb(172, 178, 190), size: 7, width: 252);
                _ = new MirSkinButton { Parent = row, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(row.Size.Width - 62, 10), Size = new Size(56, 20), Text = sk.SlotTag, Selected = sk.Sel };
            }

            // Presets section at bottom-left
            int preY = poolY + poolH + 8;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(lx, preY), Size = new Size(lw, 22), Text = "技能轮盘预设方案（支持战/法/道不同主位习惯）" };
            int pw = (lw - 12) / 3;
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(lx, preY + 28), Size = new Size(pw, 24), Text = "方案1 · 刷怪", Selected = true };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(lx + pw + 6, preY + 28), Size = new Size(pw, 24), Text = "方案2 · PK攻城" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(lx + (pw + 6) * 2, preY + 28), Size = new Size(lw - (pw + 6) * 2, 24), Text = "方案3 · 打Boss" };

            // Vertical divider
            int divX = lx + lw + 10;
            _ = new MirDivider { Parent = win, Theme = T, Orientation = DividerOrientation.Vertical, Location = new Point(divX, c.Y + 4), Size = new Size(6, c.Height - 10) };

            // Right Column (512px): 10-Slot Thumb Wheel Placement Stage + Slot Inspector
            int rx = divX + 12;
            int rw = c.Right - rx - 4;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(rx, c.Y + 4), Size = new Size(254, 22), Text = "10 技能全自由轮盘放置区" };
            _ = new MirSkinCheckBox { Parent = win, Theme = T, Location = new Point(rx + 262, c.Y + 6), Size = new Size(134, 18), Text = "双页翻页 (10+10)", Checked = true };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(rx + rw - 104, c.Y + 5), Size = new Size(104, 20), Text = "一键智能推荐" };

            var stage = new StyledCanvasPanel
            {
                Parent = win, Theme = T, Location = new Point(rx, c.Y + 33), Size = new Size(rw, 294),
                Painter = r =>
                {
                    DXManager.FillRect(new Rectangle(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12), Color.FromArgb(242, 16, 17, 20));
                    DXManager.StrokeRect(new Rectangle(r.X + 206, r.Y + 44, r.Width - 216, r.Height - 54), Color.FromArgb(46, 198, 168, 96), 1);
                    DXManager.StrokeRect(new Rectangle(r.X + 292, r.Y + 106, r.Width - 302, r.Height - 116), Color.FromArgb(64, 224, 190, 112), 1);
                },
            };
            Label(stage, "拖拽左侧任意技能（含普攻）至右侧 1-10 号槽位，主位 1 可放主力输出技", 12, 10, Color.FromArgb(216, 206, 178), size: 7, width: 382);
            _ = new MirSkinButton { Parent = stage, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(rw - 116, 8), Size = new Size(104, 19), Text = "第 1 页 (1-10) ▾", Selected = true };

            // Left side of stage: Quick Potion Auto-Drink Binding Card
            var potCard = new MirInsetBox { Parent = stage, Theme = T, Location = new Point(12, 38), Size = new Size(182, 244) };
            Label(potCard, "左摇杆快捷补给槽", 8, 8, Color.FromArgb(255, 226, 146), size: 8, width: 166, center: true, bold: true);
            _ = new MirItemSlot { Parent = potCard, Theme = T, Location = new Point(16, 36), Size = new Size(46, 42), ItemImageIndex = FindItemImage(ItemType.Potion, 0), Count = 18 };
            Label(potCard, "红药 · 太阳水\nHP < 55% 自动用", 68, 38, Color.FromArgb(242, 186, 176), size: 7, width: 106);
            _ = new MirItemSlot { Parent = potCard, Theme = T, Location = new Point(16, 92), Size = new Size(46, 42), ItemImageIndex = FindItemImage(ItemType.Potion, 1), Count = 12 };
            Label(potCard, "蓝药 · 魔法药\nMP < 30% 自动用", 68, 94, Color.FromArgb(176, 214, 248), size: 7, width: 106);
            _ = new MirDivider { Parent = potCard, Theme = T, Location = new Point(10, 148), Size = new Size(162, 6) };
            _ = new MirSkinCheckBox { Parent = potCard, Theme = T, Location = new Point(12, 162), Size = new Size(160, 18), Text = "摇杆拖动自动松手施法", Checked = true };
            _ = new MirSkinCheckBox { Parent = potCard, Theme = T, Location = new Point(12, 188), Size = new Size(160, 18), Text = "主位支持连按自动追击", Checked = true };
            _ = new MirSkinCheckBox { Parent = potCard, Theme = T, Location = new Point(12, 214), Size = new Size(160, 18), Text = "显示技能冷却倒计时", Checked = true };

            // Right side of stage: 10-Slot Ergonomic Dual-Arc Wheel (Primary Slot 1 + 9 surrounding slots)
            var primSlot = new MirItemSlot { Parent = stage, Theme = T, Location = new Point(432, 210), Size = new Size(64, 58), Selected = true };
            _ = new MirSpriteBox { Parent = primSlot, Location = new Point(3, 3), Size = new Size(58, 52), Library = Libraries.MagIcon, Index = 50, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
            Label(primSlot, "主位1", 3, 2, Color.FromArgb(255, 232, 138), size: 7, width: 34, bold: true);
            Label(stage, "主位 · 烈火", 428, 269, Color.FromArgb(255, 228, 134), size: 7, width: 72, center: true, bold: true);

            (int Icon, string ShortName, Point Pos)[] nineWheel =
            {
                // Inner 4-skill arc (Slots 2..5)
                (48, "半月", new Point(366, 220)),
                (22, "刺杀", new Point(360, 162)),
                (52, "野蛮", new Point(404, 112)),
                (6,  "普攻", new Point(456, 146)),
                // Outer 5-skill arc (Slots 6..10)
                (12, "逐日", new Point(300, 220)),
                (42, "开天", new Point(294, 160)),
                (34, "护盾", new Point(308, 102)),
                (18, "狮吼", new Point(362, 50)),
                (26, "彻地", new Point(428, 50)),
            };
            for (int i = 0; i < nineWheel.Length; i++)
            {
                var w = nineWheel[i];
                var slot = new MirItemSlot { Parent = stage, Theme = T, Location = w.Pos, Size = new Size(48, 42) };
                _ = new MirSpriteBox { Parent = slot, Location = new Point(2, 2), Size = new Size(44, 38), Library = Libraries.MagIcon, Index = w.Icon, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
                Label(slot, $"{i + 2}", 2, 1, Color.FromArgb(255, 228, 134), size: 7, width: 16, bold: true);
                Label(stage, w.ShortName, w.Pos.X, w.Pos.Y + 42, Color.FromArgb(204, 206, 214), size: 7, width: 48, center: true);
            }

            // Bottom-Right Selected Slot Inspector
            var insp = new MirInsetBox { Parent = win, Theme = T, Location = new Point(rx, c.Y + 335), Size = new Size(rw, 88) };
            Label(insp, "当前选中：主位 1 · 烈火剑法 Lv.3  (可自由替换为普攻 / 雷电术 / 灵魂火符)", 12, 8, Color.FromArgb(255, 228, 138), size: 8, width: 378, bold: true);
            _ = new MirSkinCheckBox { Parent = insp, Theme = T, Location = new Point(12, 34), Size = new Size(236, 18), Text = "自动战斗时冷却完毕自动释放", Checked = true };
            _ = new MirSkinCheckBox { Parent = insp, Theme = T, Location = new Point(12, 58), Size = new Size(236, 18), Text = "仅对首领 / 玩家目标触发释放", Checked = false };
            _ = new MirSkinButton { Parent = insp, Theme = T, Location = new Point(rw - 122, 18), Size = new Size(110, 24), Text = "与其它槽位互换" };
            _ = new MirSkinButton { Parent = insp, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(rw - 122, 50), Size = new Size(110, 24), Text = "清空此槽位" };

            // Footer
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(106, 22), Text = "恢复默认轮盘" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 116, f.Y + 1), Size = new Size(132, 22), Text = "同步桌面 F1-F10" };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.Right - 208, f.Y + 1), Size = new Size(116, 22), Text = "保存并应用方案" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };

            return canvas;
        }

        // ------------------------------------------------------------------
        // 15. Hover Tooltips & GameShop 元宝 Showcase (悬停提示框 & 商城元宝)
        // ------------------------------------------------------------------

        private static MirControl BuildTooltipShowcaseBlueprint()
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var canvas = new MirControl { Size = new Size(992, 540), BackColour = Color.Transparent, DrawControlTexture = false };
            Label(canvas, "悬停提示框全套规范 (Hover Tooltips)：装备对比 / 技能详解 / 邮件预览 / 紧凑提示 + 商城元宝底栏", 6, 4, Color.FromArgb(245, 220, 154), size: 10, width: 980, bold: true);

            // 1. Legendary Weapon Hover Tooltip with Equipped Comparison (left)
            var eqTip = new MirUiKitTooltipBox { Parent = canvas, Theme = T, Location = new Point(12, 34), Size = new Size(274, 340) };
            _ = new MirItemSlot { Parent = eqTip, Theme = T, Location = new Point(12, 12), ItemImageIndex = FindWarriorEquipImage(ItemType.Weapon, minReq: 26, fallbackSkip: 0) };
            Label(eqTip, "(*)裁决之杖 +7", 58, 12, Color.DarkOrange, size: 10, width: 204, bold: true);
            Label(eqTip, "传说 · 武器 (战士)", 58, 32, Color.FromArgb(255, 206, 134), size: 7, width: 204);
            _ = new MirDivider { Parent = eqTip, Theme = T, Location = new Point(10, 54), Size = new Size(254, 6) };
            Label(eqTip, "持久度  32 / 32          重量  80", 12, 64, Color.FromArgb(228, 226, 218), size: 8, width: 250);
            Label(eqTip, "攻击力  0 - 37  (+7 精炼)", 12, 86, Color.FromArgb(255, 226, 124), size: 8, width: 250, bold: true);
            Label(eqTip, "幸  运  +3       准确  +2", 12, 108, Color.FromArgb(148, 238, 162), size: 8, width: 250);
            Label(eqTip, "暴击率  +5%      攻速  +1", 12, 128, Color.FromArgb(148, 238, 162), size: 8, width: 250);
            _ = new MirDivider { Parent = eqTip, Theme = T, Location = new Point(10, 152), Size = new Size(254, 6) };
            Label(eqTip, "觉醒属性：攻击上限 +4 (Lv.3)", 12, 162, Color.FromArgb(182, 156, 255), size: 8, width: 250);
            Label(eqTip, "镶嵌孔位：[◆ 攻击宝石 +3] [◇ 空槽]", 12, 184, Color.FromArgb(156, 216, 255), size: 8, width: 250);
            _ = new MirDivider { Parent = eqTip, Theme = T, Location = new Point(10, 208), Size = new Size(254, 6) };
            Label(eqTip, "需要等级：30   ·   需要职业：战士", 12, 218, Color.FromArgb(212, 214, 220), size: 8, width: 250);
            Label(eqTip, "“传说中沙巴克初代城主佩剑，重逾千钧。”", 12, 240, Color.FromArgb(186, 178, 158), size: 7, width: 250);
            _ = new MirDivider { Parent = eqTip, Theme = T, Location = new Point(10, 266), Size = new Size(254, 6) };
            Label(eqTip, "当前已装备：炼狱 (0-25)", 12, 276, Color.FromArgb(164, 212, 248), size: 8, width: 250, bold: true);
            Label(eqTip, "▲ 攻击上限 +12   ▲ 幸运 +3   ▲ 准确 +2", 12, 298, Color.FromArgb(132, 238, 152), size: 8, width: 250);
            Label(eqTip, "右键装备  ·  Shift+右键发送至聊天", 12, 318, Color.FromArgb(146, 150, 160), size: 7, width: 250);

            // 2. Broken Durability Alert Tooltip (crimson inner alert rim)
            var brokenTip = new MirUiKitTooltipBox { Parent = canvas, Theme = T, Location = new Point(12, 386), Size = new Size(274, 136), AccentBorder = Color.FromArgb(220, 224, 58, 52) };
            _ = new MirItemSlot { Parent = brokenTip, Theme = T, Location = new Point(12, 12), ItemImageIndex = FindWarriorEquipImage(ItemType.Armour, minReq: 22, fallbackSkip: 0) };
            Label(brokenTip, "天魔神甲", 58, 12, Color.DeepSkyBlue, size: 10, width: 204, bold: true);
            Label(brokenTip, "稀有 · 战甲 · 持久耗尽！", 58, 32, Color.FromArgb(255, 118, 108), size: 7, width: 204, bold: true);
            _ = new MirDivider { Parent = brokenTip, Theme = T, Location = new Point(10, 54), Size = new Size(254, 6) };
            Label(brokenTip, "持久度  0 / 35（属性暂时失效）", 12, 66, Color.FromArgb(255, 118, 108), size: 8, width: 250, bold: true);
            Label(brokenTip, "防御 5-12  ·  魔御 4-7  ·  攻击 1-2", 12, 88, Color.FromArgb(168, 170, 178), size: 8, width: 250);
            Label(brokenTip, "请前往铁匠铺或特修 NPC 进行修理", 12, 110, Color.FromArgb(236, 206, 138), size: 7, width: 250);

            // 3. Skill Hover Tooltip (middle-top)
            var skTip = new MirUiKitTooltipBox { Parent = canvas, Theme = T, Location = new Point(302, 34), Size = new Size(292, 232) };
            _ = new MirSpriteBox { Parent = skTip, Library = Libraries.MagIcon, Index = 25, ScaleToFit = true, AllowUpscale = true, Pad = 2f, DrawInsetBg = true, Location = new Point(12, 12), Size = new Size(40, 40) };
            Label(skTip, "烈火剑法  Lv.3", 60, 12, Color.FromArgb(255, 226, 138), size: 10, width: 218, bold: true);
            Label(skTip, "主动蓄力 · 快捷键 [F3] · 冷却 8.0 秒", 60, 34, Color.FromArgb(164, 212, 248), size: 7, width: 218);
            _ = new MirDivider { Parent = skTip, Theme = T, Location = new Point(10, 58), Size = new Size(272, 6) };
            Label(skTip, "法力消耗：7 MP    ·    熟练度：2,400 / 2,400", 12, 68, Color.FromArgb(186, 214, 255), size: 8, width: 268);
            Label(skTip, "召唤火焰精灵附着于武器之上，下一次普通攻击\n造成 2.6 倍爆发火焰伤害，对首领与玩家均有效。", 12, 92, Color.FromArgb(232, 228, 218), size: 8, width: 268);
            _ = new MirDivider { Parent = skTip, Theme = T, Location = new Point(10, 146), Size = new Size(272, 6) };
            Label(skTip, "支持：自动蓄力（冷却完毕自动预充能）", 12, 156, Color.FromArgb(132, 238, 152), size: 8, width: 268);
            Label(skTip, "已加入连击序列：[槽位 1]", 12, 178, Color.FromArgb(255, 218, 124), size: 8, width: 268);
            Label(skTip, "右键切换快捷键  ·  拖拽可放入技能快捷栏", 12, 204, Color.FromArgb(148, 152, 162), size: 7, width: 268);

            // 4. Mail Preview + Compact Control Hint + Buff Hint (middle-bottom)
            var mailTip = new MirUiKitTooltipBox { Parent = canvas, Theme = T, Location = new Point(302, 280), Size = new Size(292, 126) };
            Label(mailTip, "寄件人：寄售拍卖行（系统）", 12, 10, Color.FromArgb(255, 224, 134), size: 9, width: 268, bold: true);
            Label(mailTip, "发送时间：2026-12-11 04:12:08", 12, 32, Color.FromArgb(228, 224, 214), size: 8, width: 268);
            Label(mailTip, "随附金币：237,500 金币  ·  附件 1 件", 12, 54, Color.FromArgb(255, 224, 118), size: 8, width: 268, bold: true);
            _ = new MirDivider { Parent = mailTip, Theme = T, Location = new Point(10, 78), Size = new Size(272, 6) };
            Label(mailTip, "状态：未读新邮件（点击立即查收并提取附件）", 12, 90, Color.FromArgb(148, 238, 162), size: 8, width: 268);

            var hint1 = new MirUiKitTooltipBox { Parent = canvas, Theme = T, Location = new Point(302, 420), Size = new Size(292, 44) };
            Label(hint1, "角色信息 (F10) · 查看装备外观、属性与称号声望", 10, 11, Color.FromArgb(255, 232, 166), size: 8, width: 272);

            var hint2 = new MirUiKitTooltipBox { Parent = canvas, Theme = T, Location = new Point(302, 476), Size = new Size(292, 46) };
            Label(hint2, "行会战神增益 Lv.2 · 全员攻击 +3、防御 +2（剩余 42 分钟）", 10, 12, Color.FromArgb(156, 236, 174), size: 8, width: 272);

            // 5. GameShop 元宝 Bottom-Right Preview Card (right)
            var shopCard = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(612, 34), Size = new Size(368, 488),
                FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "玛法商城 · 元宝 / 金币双币", ShowCloseButton = true, Movable = false,
            };
            var sc = shopCard.ContentBounds;
            var sf = shopCard.FooterBounds;

            var sTabs = new MirSkinTabBar { Parent = shopCard, Theme = T, Location = new Point(sc.X + 4, sc.Y + 4), Size = new Size(sc.Width - 8, 23) };
            sTabs.SetTabs("全部商品", "热销推荐", "限时特惠", "新品上架");
            sTabs.SelectedIndex = 0;

            _ = new MirSkinInput { Parent = shopCard, Theme = T, Location = new Point(sc.X + 4, sc.Y + 33), Size = new Size(sc.Width - 8, 24), Placeholder = "搜索商城道具..." };

            var sGrid = new MirInsetBox { Parent = shopCard, Theme = T, Location = new Point(sc.X + 4, sc.Y + 63), Size = new Size(sc.Width - 8, 294) };
            (string Name, string Price, bool IsCredit, ItemType Type, int Pick)[] shopItems =
            {
                ("强效太阳水包", "120 元宝", true, ItemType.Potion, 0),
                ("随机传送卷捆", "50,000 金币", false, ItemType.Scroll, 0),
                ("双倍经验卷轴", "280 元宝", true, ItemType.Scroll, 1),
                ("高级祝福油", "450 元宝", true, ItemType.Potion, 1),
                ("行会召唤令", "180 元宝", true, ItemType.Amulet, 0),
                ("特修神水", "80,000 金币", false, ItemType.Potion, 2),
            };
            for (int i = 0; i < shopItems.Length; i++)
            {
                int col = i % 2, row = i / 2;
                int cw = (sGrid.Size.Width - 24) / 2;
                var cell = new MirHighlightCard { Parent = sGrid, Theme = T, Selected = (i == 0), Location = new Point(8 + col * (cw + 8), 8 + row * 92), Size = new Size(cw, 84) };
                _ = new MirItemSlot { Parent = cell, Theme = T, Location = new Point(8, 10), ItemImageIndex = FindItemImage(shopItems[i].Type, shopItems[i].Pick) };
                Label(cell, shopItems[i].Name, 52, 10, Color.FromArgb(242, 236, 224), size: 8, width: cw - 58, bold: true);
                Label(cell, shopItems[i].Price, 52, 30, shopItems[i].IsCredit ? Color.FromArgb(166, 226, 255) : Color.FromArgb(255, 224, 118), size: 8, width: cw - 58, bold: true);
                _ = new MirSkinButton { Parent = cell, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cw - 64, 56), Size = new Size(56, 19), Text = "购 买" };
            }

            // Bottom-right account-bound 元宝 + 金币 bar (matching user decision!)
            Label(shopCard, "账号绑定货币：", sc.X + 6, sc.Bottom - 36, Color.FromArgb(178, 182, 192), size: 7, width: 92);
            _ = new MirStatBadge
            {
                Parent = shopCard, Theme = T, Kind = MirStatBadgeKind.Gold,
                Location = new Point(sc.Right - 252, sc.Bottom - 38), Size = new Size(134, 22),
                Text = "1,284,500", PrimaryColour = Color.FromArgb(255, 224, 118), Bold = true,
            };
            _ = new MirStatBadge
            {
                Parent = shopCard, Theme = T, Kind = MirStatBadgeKind.Credit,
                Location = new Point(sc.Right - 112, sc.Bottom - 38), Size = new Size(108, 22),
                Text = "3,600", PrimaryColour = Color.FromArgb(166, 226, 255), Bold = true,
            };

            _ = new MirSkinCheckBox { Parent = shopCard, Theme = T, Location = new Point(sf.X + 4, sf.Y + 4), Size = new Size(110, 18), Text = "优先使用元宝", Checked = true };
            _ = new MirSkinButton { Parent = shopCard, Theme = T, Location = new Point(sf.Right - 84, sf.Y + 1), Size = new Size(80, 22), Text = "关 闭" };

            return canvas;
        }
    }
}
