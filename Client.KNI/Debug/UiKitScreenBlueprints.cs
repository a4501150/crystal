using System;
using System.Drawing;
using System.Linq;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirScenes;
using Client.MirUi;

namespace Client.Debug
{
    /// <summary>
    /// Full-feature screen blueprints composed 100% from <see cref="Client.MirUi"/> components plus
    /// authentic Mir2 sprites (<c>Items</c>, <c>MagIcon</c>, <c>ChrSel</c>) in <see cref="UiThemeKind.OrnateBronze"/>.
    /// Rendered on <c>/ui/components</c> to preview full-game migration of core dialogs &amp; HUD.
    /// </summary>
    internal static partial class UiKitScreenBlueprints
    {
        private sealed class SpriteBox : MirControl
        {
            public MLibrary Library;
            public int Index;
            public bool ScaleToFit;
            public bool AllowUpscale;
            public float Pad = 8f;
            public bool DrawInsetBg;
            public bool DrawSpotlight;
            public UiThemeKind Theme = UiThemeKind.OrnateBronze;

            public SpriteBox()
            {
                BackColour = Color.Transparent;
                DrawControlTexture = false;
                NotControl = true;
            }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                int x = DisplayLocation.X;
                int y = DisplayLocation.Y;
                if (DrawInsetBg)
                    UiKit.DrawNineSlice(Theme, "inset", x, y, Size.Width, Size.Height);

                if (DrawSpotlight)
                {
                    int cx = x + Size.Width / 2;
                    int cy = y + Size.Height / 2;
                    int maxW = Math.Max(20, Size.Width - 28);
                    int maxH = Math.Max(20, Size.Height - 48);
                    for (int step = 5; step >= 1; step--)
                    {
                        float frac = step / 5f;
                        int rw = (int)(maxW * frac);
                        int rh = (int)(maxH * frac);
                        byte alpha = (byte)(18 + (6 - step) * 9);
                        DXManager.FillRect(
                            new Rectangle(cx - rw / 2, cy - rh / 2, rw, rh),
                            Color.FromArgb(alpha, 152, 114, 62));
                    }
                }

                if (Library != null && Index >= 0)
                {
                    if (ScaleToFit && Library.TryGetAtlasFrameRegion(Index, out var tex, out var fr, out float sc))
                    {
                        float lw = fr.Width / sc;
                        float lh = fr.Height / sc;
                        float fit = Math.Min((Size.Width - Pad * 2) / Math.Max(1f, lw), (Size.Height - Pad * 2) / Math.Max(1f, lh));
                        if (!AllowUpscale) fit = Math.Min(fit, 1.0f);
                        int dw = Math.Max(1, (int)MathF.Round(lw * fit));
                        int dh = Math.Max(1, (int)MathF.Round(lh * fit));
                        int dx = x + (Size.Width - dw) / 2;
                        int dy = y + (Size.Height - dh) / 2;
                        DXManager.DrawAtlas(tex, fr, new Microsoft.Xna.Framework.Rectangle(dx, dy, dw, dh), Color.White, 1f, useLinear: true);
                    }
                    else
                    {
                        var sz = Library.GetTrueSize(Index);
                        int dx = x + (Size.Width - sz.Width) / 2;
                        int dy = y + (Size.Height - sz.Height) / 2;
                        Library.Draw(Index, new Point(dx, dy), Color.White, false, 1F);
                    }
                }
                base.DrawControl();
            }
        }

        private sealed class UiKitPartBox : MirControl
        {
            public UiThemeKind Theme = UiThemeKind.OrnateBronze;
            public string Part;
            public bool DrawMedallionBg;

            public UiKitPartBox()
            {
                BackColour = Color.Transparent;
                DrawControlTexture = false;
                NotControl = true;
            }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                int x = DisplayLocation.X;
                int y = DisplayLocation.Y;
                if (DrawMedallionBg)
                {
                    UiKit.DrawNineSlice(Theme, "inset", x, y, Size.Width, Size.Height);
                    int pad = 6;
                    UiKit.DrawPart(Theme, Part, x + pad, y + pad, Size.Width - pad * 2, Size.Height - pad * 2, useLinear: true);
                }
                else
                {
                    UiKit.DrawPart(Theme, Part, x, y, Size.Width, Size.Height, useLinear: true);
                }
                base.DrawControl();
            }
        }

        /// <summary>
        /// Renders the real in-game equipped character paperdoll (<c>paperdoll_male/female</c> +
        /// <see cref="Libraries.StateItems"/> Armour, Weapon, Helmet/Hair) inside a warm lit alcove,
        /// mirroring <see cref="Client.MirScenes.Dialogs.CharacterDialog"/>.
        /// </summary>
        private sealed class PaperdollBox : MirControl
        {
            public UiThemeKind Theme = UiThemeKind.OrnateBronze;
            public bool Female { get; set; }
            public int ArmourImage = -1;
            public int WeaponImage = -1;
            public int HelmetImage = -1;
            public int HairIndex = 1;

            public PaperdollBox()
            {
                BackColour = Color.Transparent;
                DrawControlTexture = false;
                NotControl = true;
            }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                int x = DisplayLocation.X;
                int y = DisplayLocation.Y;
                UiKit.DrawNineSlice(Theme, "inset", x, y, Size.Width, Size.Height);

                // Warm golden alcove spotlight behind the equipped paperdoll
                int cx = x + Size.Width / 2;
                int cy = y + Size.Height / 2 - 14;
                int maxW = Math.Max(20, Size.Width - 104);
                int maxH = Math.Max(20, Size.Height - 104);
                for (int step = 5; step >= 1; step--)
                {
                    float frac = step / 5f;
                    int rw = (int)(maxW * frac);
                    int rh = (int)(maxH * frac);
                    byte alpha = (byte)(16 + (6 - step) * 8);
                    DXManager.FillRect(new Rectangle(cx - rw / 2, cy - rh / 2, rw, rh), Color.FromArgb(alpha, 152, 114, 62));
                }

                // StateItems offsets assume CharacterDialog origin where base body sits at origin+(88,160) (96x166)
                int bodyX = cx - 48;
                int bodyY = y + 54;
                var origin = new Point(bodyX - 88, bodyY - 160);

                // 1. Base character body silhouette
                UiKit.DrawPart(Theme, Female ? "paperdoll_female" : "paperdoll_male", bodyX, bodyY, 96, 166, useLinear: true);

                // 2. Actual equipped Armour, Weapon, Helmet (or Hair) from Libraries.StateItems
                if (Libraries.StateItems != null)
                {
                    if (ArmourImage >= 0)
                        Libraries.StateItems.Draw(ArmourImage, origin, Color.White, true, 1F);
                    if (WeaponImage >= 0)
                        Libraries.StateItems.Draw(WeaponImage, origin, Color.White, true, 1F);
                    if (HelmetImage >= 0)
                        Libraries.StateItems.Draw(HelmetImage, origin, Color.White, true, 1F);
                    else
                        Libraries.Prguse?.Draw(441 + HairIndex + (Female ? 40 : 0), origin, Color.White, true, 1F);
                }

                base.DrawControl();
            }
        }

        private sealed class HighlightCard : MirControl
        {
            public UiThemeKind Theme = UiThemeKind.OrnateBronze;
            public bool Selected;
            public bool Empty;

            public HighlightCard()
            {
                BackColour = Color.Transparent;
                DrawControlTexture = false;
                NotControl = true;
            }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                int x = DisplayLocation.X;
                int y = DisplayLocation.Y;
                UiKit.DrawNineSlice(Theme, Selected ? "input_focus" : "inset", x, y, Size.Width, Size.Height, opacity: Empty ? 0.65f : 1f);
                if (Selected)
                {
                    DXManager.FillRect(
                        new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)),
                        Color.FromArgb(62, 168, 124, 46));
                }
                base.DrawControl();
            }
        }

        public static MirControl TryBuild(string kind)
        {
            return kind switch
            {
                "uikithudchat" => BuildFullHudAndChatCanvas(),
                "uikitcharinv" => BuildPairedCanvas(992, 596,
                    "新版界面蓝图 (1/8)：角色属性与装备（左）  ·  随身背包（右）",
                    (c, x, y) => BuildCharacterDialog(c, x, y),
                    (c, x, y) => BuildInventoryDialog(c, x, y)),
                "uikitskilltrade" => BuildPairedCanvas(992, 550,
                    "新版界面蓝图 (2/8)：武学技能（左）  ·  双人安全交易（右）",
                    (c, x, y) => BuildSkillsDialog(c, x, y),
                    (c, x, y) => BuildTradeDialog(c, x, y)),
                "uikitloginselect" => BuildPairedCanvas(992, 526,
                    "新版界面蓝图 (3/8)：账号登录（左）  ·  角色选择（右）",
                    (c, x, y) => BuildLoginDialog(c, x, y),
                    (c, x, y) => BuildCharSelectDialog(c, x, y)),
                "uikitnpcshop" => BuildPairedCanvas(992, 556,
                    "新版界面蓝图 (4/8)：NPC 对话与超链接任务（左）  ·  NPC 商店买卖修理（右）",
                    (c, x, y) => BuildNpcDialogBlueprint(c, x, y),
                    (c, x, y) => BuildNpcShopBlueprint(c, x, y)),
                "uikitquestmail" => BuildPairedCanvas(992, 556,
                    "新版界面蓝图 (5/8)：任务日志与跨图寻路（左）  ·  邮件与附件包裹（右）",
                    (c, x, y) => BuildQuestLogBlueprint(c, x, y),
                    (c, x, y) => BuildMailDialogBlueprint(c, x, y)),
                "uikitguildsocial" => BuildPairedCanvas(992, 566,
                    "新版界面蓝图 (6/8)：行会管理与领地（左）  ·  组队与好友社交（右）",
                    (c, x, y) => BuildGuildDialogBlueprint(c, x, y),
                    (c, x, y) => BuildSocialDialogBlueprint(c, x, y)),
                "uikitstoragemarket" => BuildPairedCanvas(992, 566,
                    "新版界面蓝图 (7/8)：个人仓库（左）  ·  寄售拍卖行（右）",
                    (c, x, y) => BuildStorageDialogBlueprint(c, x, y),
                    (c, x, y) => BuildMarketDialogBlueprint(c, x, y)),
                "uikitmapoption" => BuildPairedCanvas(992, 556,
                    "新版界面蓝图 (8/8)：世界大地图与寻路（左）  ·  系统设置与快捷键（右）",
                    (c, x, y) => BuildBigMapBlueprint(c, x, y),
                    (c, x, y) => BuildOptionDialogBlueprint(c, x, y)),
                "uikitmobilehud" => BuildMobileResponsiveBlueprint(),
                "uikitmobileskills" => BuildMobileSkillPlacementBlueprint(),
                "uikittooltips" => BuildTooltipShowcaseBlueprint(),
                _ => null,
            };
        }

        private static MirControl BuildPairedCanvas(int width, int height, string banner,
            Action<MirControl, int, int> leftBuilder,
            Action<MirControl, int, int> rightBuilder)
        {
            Libraries.ChrSel?.TryGetAtlasFrameRegion(220, out _, out _, out _);
            Libraries.MagIcon?.TryGetAtlasFrameRegion(0, out _, out _, out _);
            Libraries.StateItems?.Initialize();

            var canvas = new MirControl
            {
                Size = new Size(width, height),
                BackColour = Color.Transparent,
                DrawControlTexture = false,
            };
            Label(canvas, banner, 6, 4, Color.Gold, size: 9, width: width - 12, bold: true);
            leftBuilder(canvas, 6, 26);
            rightBuilder(canvas, 500, 26);
            return canvas;
        }

        /// <summary>
        /// Builds the right-hand HUD &amp; Vitals showcase panel on <c>component-uikit-controls</c>:
        /// fiery Dragon-Crest <see cref="MirVitalOrb"/>, authentic <see cref="MirHudIconButton"/> &amp;
        /// <see cref="MirStatBadge"/>, upgraded <c>TargetSelectorDialog</c> (clean focus rim without
        /// HP bar overlap), and in-world overhead <c>&gt;name&lt;</c> / red <c>&gt;&gt;name&lt;&lt;</c> brackets.
        /// </summary>
        public static void BuildHudAndVitalsShowcase(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var box = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 656),
                Theme = T, FooterStyle = WindowFooterStyle.Slim, ShowWatermark = true,
                Title = "龙首红蓝球 · HUD 图标组件 · 场内目标标记", ShowCloseButton = true, Movable = false,
            };
            var c = box.ContentBounds;
            int lx = c.X + 8;
            int ly = c.Y + 4;
            int cw = c.Width - 16;

            // 1. Classic Mir2 Dragon-Crest Vital Orbs (Split HP/MP + Low-HP + Warrior HP-Only)
            Label(box, "1. 龙首生命 / 魔法水晶球 (MirVitalOrb · Prguse#1 龙冠金环 + #4/#6)", lx, ly, Color.Silver, size: 8, width: cw);
            ly += 19;

            var orbPanel = new MirInsetBox { Parent = box, Theme = T, Location = new Point(lx, ly), Size = new Size(cw, 152) };

            var orb1 = new MirVitalOrb { Parent = orbPanel, Theme = T, Location = new Point(16, 4) };
            orb1.SetVitals(1120, 1420, 268, 380, hpOnly: false);
            Label(orbPanel, "红蓝双球 (79% / 71%)", 6, 130, Color.FromArgb(228, 220, 198), size: 7, width: 126, center: true);

            var orb2 = new MirVitalOrb { Parent = orbPanel, Theme = T, Location = new Point(166, 4) };
            orb2.SetVitals(420, 1420, 80, 380, hpOnly: false);
            Label(orbPanel, "低血预警 (30% / 21%)", 156, 130, Color.FromArgb(255, 162, 134), size: 7, width: 126, center: true);

            var orb3 = new MirVitalOrb { Parent = orbPanel, Theme = T, Location = new Point(316, 4) };
            orb3.SetVitals(880, 1000, 0, 0, hpOnly: true);
            Label(orbPanel, "战士纯血球 (88%)", 306, 130, Color.FromArgb(255, 206, 168), size: 7, width: 126, center: true);
            ly += 158;

            // 2. Authentic HUD Action Micro-Icons, Circular Medallions & Weight/Gold/Credit Stat Badges
            Label(box, "2. 原版 HUD 圆形徽章 · 蓝晶功能图标 · 负重 / 金币 / 元宝状态条", lx, ly, Color.Silver, size: 8, width: cw);
            ly += 19;

            var icoPanel = new MirInsetBox { Parent = box, Theme = T, Location = new Point(lx, ly), Size = new Size(cw, 108) };

            // Left: Circular Medallions (Normal & Hover)
            _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.ShopMedallion, Location = new Point(12, 10), Size = new Size(40, 38) };
            _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.MenuMedallion, Location = new Point(58, 9), Size = new Size(40, 40) };
            var medHover = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.MenuMedallion, Location = new Point(104, 9), Size = new Size(40, 40) };
            medHover.ForcePreviewState(hover: true, pressed: false);
            Label(icoPanel, "商城 / 菜单圆形徽章", 10, 52, Color.FromArgb(196, 192, 178), size: 7, width: 138, center: true);

            // Bottom-left: 5 Square Sapphire Toolbar Icons (Normal + Hover sample)
            MirHudIconKind[] barIcons = { MirHudIconKind.Character, MirHudIconKind.Inventory, MirHudIconKind.Skills, MirHudIconKind.Quests, MirHudIconKind.Options };
            for (int i = 0; i < barIcons.Length; i++)
            {
                var btn = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = barIcons[i], Location = new Point(12 + i * 26, 72), Size = new Size(24, 24) };
                if (i == 1) btn.ForcePreviewState(hover: true, pressed: false);
            }

            // Right: Complete HUD right-corner cluster (exact composition matching classic HUD)
            int rx = 166;
            _ = new MirDivider { Parent = icoPanel, Theme = T, Orientation = DividerOrientation.Vertical, Location = new Point(rx - 10, 8), Size = new Size(6, 92) };
            _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.ShopMedallion, Location = new Point(rx + 18, 6), Size = new Size(34, 32) };
            _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.MenuMedallion, Location = new Point(rx + 66, 5), Size = new Size(34, 34) };
            for (int i = 0; i < barIcons.Length; i++)
                _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = barIcons[i], Location = new Point(rx + i * 24, 42), Size = new Size(22, 22) };
            _ = new MirStatBadge { Parent = icoPanel, Theme = T, Kind = MirStatBadgeKind.Weight, Location = new Point(rx, 66), Size = new Size(118, 17), Text = "61", SecondaryText = "45" };
            _ = new MirStatBadge { Parent = icoPanel, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(rx, 85), Size = new Size(118, 17), Text = "1,284,500", PrimaryColour = Color.FromArgb(255, 224, 118) };

            // Far-right mobile-scaled touch badge preview (Gold + Credit/Yuanbao)
            _ = new MirDivider { Parent = icoPanel, Theme = T, Orientation = DividerOrientation.Vertical, Location = new Point(rx + 126, 8), Size = new Size(6, 92) };
            Label(icoPanel, "移动端放大 · 货币徽章", rx + 136, 6, Color.FromArgb(245, 220, 154), size: 7, width: 122, center: true);
            _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.Inventory, Location = new Point(rx + 144, 24), Size = new Size(30, 30) };
            _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.Skills, Location = new Point(rx + 182, 24), Size = new Size(30, 30) };
            _ = new MirHudIconButton { Parent = icoPanel, Theme = T, Kind = MirHudIconKind.Quests, Location = new Point(rx + 220, 24), Size = new Size(30, 30) };
            _ = new MirStatBadge { Parent = icoPanel, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(rx + 138, 60), Size = new Size(120, 20), Text = "1,284,500", PrimaryColour = Color.FromArgb(255, 224, 118), Bold = true };
            _ = new MirStatBadge { Parent = icoPanel, Theme = T, Kind = MirStatBadgeKind.Credit, Location = new Point(rx + 138, 83), Size = new Size(120, 20), Text = "3,600", PrimaryColour = Color.FromArgb(166, 226, 255), Bold = true };
            ly += 116;

            // 3. TargetSelector (4-corner ornate HeavyBar + in-world rarity NameColour) & In-World overhead brackets
            Label(box, "3. 目标选择器（四角金纹 · 同步大世界稀有/精英染色）& 场景头顶标记", lx, ly, Color.Silver, size: 8, width: cw);
            ly += 19;

            var tgtDemo = new MirWindowFrame
            {
                Parent = box, Theme = T, Location = new Point(lx, ly), Size = new Size(212, 232),
                FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "附近目标", ShowCloseButton = false, CenterTitle = false, Movable = false,
            };
            var tc = tgtDemo.ContentBounds;
            var tf = tgtDemo.FooterBounds;
            _ = new MirSkinButton { Parent = tgtDemo, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(140, 7), Size = new Size(36, 17), Text = "EN" };
            _ = new MirSkinButton { Parent = tgtDemo, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(179, 7), Size = new Size(20, 17), Text = "−" };

            int tw = (tc.Width - 10) / 2;
            _ = new MirSkinButton { Parent = tgtDemo, Theme = T, Location = new Point(tc.X + 2, tc.Y + 2), Size = new Size(tw, 22), Text = "怪物(4)", Selected = true };
            _ = new MirSkinButton { Parent = tgtDemo, Theme = T, Location = new Point(tc.X + 2 + tw + 6, tc.Y + 2), Size = new Size(tc.Width - tw - 10, 22), Text = "玩家(1)" };

            var tList = new MirInsetBox { Parent = tgtDemo, Theme = T, Location = new Point(tc.X + 2, tc.Y + 28), Size = new Size(tc.Width - 4, 118) };
            void AddTargetRow(int rowIdx, string name, int dist, float hp, Color nameCol, bool isSelected, bool isLocked)
            {
                int ry = 6 + rowIdx * 26;
                var line = new MirRichTextLine
                {
                    Parent = tList, Location = new Point(10, ry + 1), Size = new Size(tList.Size.Width - 46, 16),
                    Font = new Font(Settings.FontName, 8F), OutLine = true, NotControl = true,
                };
                if (isLocked)
                {
                    Color red = Color.FromArgb(255, 68, 62);
                    line.SetSpans(new[] { new RichTextSpan { Text = ">>", Color = red }, new RichTextSpan { Text = name, Color = nameCol }, new RichTextSpan { Text = "<<", Color = red } });
                }
                else if (isSelected)
                {
                    Color gold = Color.FromArgb(255, 218, 114);
                    line.SetSpans(new[] { new RichTextSpan { Text = ">", Color = gold }, new RichTextSpan { Text = name, Color = nameCol }, new RichTextSpan { Text = "<", Color = gold } });
                }
                else
                {
                    line.SetSpans(new[] { new RichTextSpan { Text = name, Color = nameCol } });
                }
                Label(tList, $"{dist}m", tList.Size.Width - 38, ry, Color.FromArgb(196, 198, 206), size: 7, width: 28, right: true);
                _ = new MirSkinProgressBar
                {
                    Parent = tList, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp,
                    Location = new Point(10, ry + 18), Size = new Size(tList.Size.Width - 20, 5), Ratio = hp,
                };
            }
            AddTargetRow(0, "精英_沃玛卫士", 3, 0.64f, MonsterRarityData.GetProfile(MonsterType.Elite).NameColour, isSelected: true, isLocked: true);
            AddTargetRow(1, "稀有_半兽勇士", 5, 0.88f, MonsterRarityData.GetProfile(MonsterType.Rare).NameColour, isSelected: true, isLocked: false);
            AddTargetRow(2, "非凡_钉耙猫", 7, 1.00f, MonsterRarityData.GetProfile(MonsterType.Uncommon).NameColour, isSelected: false, isLocked: false);
            AddTargetRow(3, "森林雪人", 9, 0.45f, MonsterRarityData.GetProfile(MonsterType.Normal).NameColour, isSelected: false, isLocked: false);

            int fw2 = (tf.Width - 10) / 2;
            _ = new MirSkinButton { Parent = tgtDemo, Theme = T, Location = new Point(tf.X + 2, tf.Y + 1), Size = new Size(fw2, 22), Text = "★ 已锁定", Active = true };
            _ = new MirSkinButton { Parent = tgtDemo, Theme = T, Location = new Point(tf.X + 2 + fw2 + 6, tf.Y + 1), Size = new Size(tf.Width - fw2 - 10, 22), Text = "自动攻击" };

            // Right: In-world overhead name bracket showcase + crisp spec
            var worldBox = new MirInsetBox { Parent = box, Theme = T, Location = new Point(lx + 222, ly), Size = new Size(cw - 222, 232) };
            Label(worldBox, "游戏场景头顶名效果", 10, 8, Color.FromArgb(255, 226, 146), size: 9, width: worldBox.Size.Width - 20, center: true, bold: true);

            // Simulated in-world dark terrain strip showing Selected >稀有_半兽勇士< and Locked >>精英_沃玛卫士<<
            var selStage = new HighlightCard { Parent = worldBox, Theme = T, Selected = false, Location = new Point(12, 34), Size = new Size(worldBox.Size.Width - 24, 46) };
            Label(selStage, "选中目标（稀有蓝名）：", 8, 4, Color.FromArgb(166, 170, 180), size: 7, width: selStage.Size.Width - 16);
            var selLine = new MirRichTextLine { Parent = selStage, Location = new Point(8, 22), Size = new Size(selStage.Size.Width - 16, 18), Font = new Font(Settings.FontName, 9F, FontStyle.Bold), OutLine = true, NotControl = true };
            selLine.SetSpans(new[]
            {
                new RichTextSpan { Text = "    >", Color = Color.FromArgb(255, 224, 118) },
                new RichTextSpan { Text = "稀有_半兽勇士", Color = MonsterRarityData.GetProfile(MonsterType.Rare).NameColour },
                new RichTextSpan { Text = "<", Color = Color.FromArgb(255, 224, 118) },
            });

            var lockStage = new HighlightCard { Parent = worldBox, Theme = T, Selected = false, Location = new Point(12, 86), Size = new Size(worldBox.Size.Width - 24, 46) };
            Label(lockStage, "锁定目标（精英金名）：", 8, 4, Color.FromArgb(166, 170, 180), size: 7, width: lockStage.Size.Width - 16);
            var lockLine = new MirRichTextLine { Parent = lockStage, Location = new Point(8, 22), Size = new Size(lockStage.Size.Width - 16, 18), Font = new Font(Settings.FontName, 9F, FontStyle.Bold), OutLine = true, NotControl = true };
            lockLine.SetSpans(new[]
            {
                new RichTextSpan { Text = "  >>", Color = Color.FromArgb(255, 66, 58) },
                new RichTextSpan { Text = "精英_沃玛卫士", Color = MonsterRarityData.GetProfile(MonsterType.Elite).NameColour },
                new RichTextSpan { Text = "<<", Color = Color.FromArgb(255, 66, 58) },
            });

            Label(worldBox, "• 名字直接复用大世界 NameColour\n  精英(金) / 稀有(蓝) / 非凡(绿) / 普通(白)\n• 选中 >名称< 金色 · 锁定 >>名称<< 红色\n• 同步支持红名/褐名玩家与狂暴变色", 12, 140, Color.FromArgb(216, 212, 200), size: 7, width: worldBox.Size.Width - 24);
        }

        // ------------------------------------------------------------------
        // 1. Character Dialog (角色属性与装备)
        // ------------------------------------------------------------------

        private static void BuildCharacterDialog(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 562),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "角色信息 · 战神无双 (Lv.42 战士)", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar
            {
                Parent = win, Theme = T,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            tabs.SetTabs("装备外观", "战斗属性", "角色状态", "称号声望");
            tabs.SelectedIndex = 0;

            int topY = c.Y + 33;
            int leftW = 248;
            int paperH = 338;

            int eqWeapon = FindWarriorEquipImage(ItemType.Weapon, minReq: 26, fallbackSkip: 2);
            int eqArmour = FindWarriorEquipImage(ItemType.Armour, minReq: 22, fallbackSkip: 0);
            int eqHelmet = FindWarriorEquipImage(ItemType.Helmet, minReq: 20, fallbackSkip: 1);

            var stage = new PaperdollBox
            {
                Parent = win, Theme = T,
                Location = new Point(c.X + 4, topY),
                Size = new Size(leftW, paperH),
                ArmourImage = eqArmour,
                WeaponImage = eqWeapon,
                HelmetImage = eqHelmet,
            };
            Label(stage, "沙巴克城主 · 战士", 8, 6, Color.FromArgb(255, 224, 138), size: 8, width: leftW - 16, center: true, bold: true);

            (int Img, string Hint)[] leftEquip =
            {
                (eqWeapon, "武器"),
                (eqHelmet, "头盔"),
                (FindItemImage(ItemType.Necklace, 1), "项链"),
                (FindItemImage(ItemType.Bracelet, 0), "手镯"),
            };
            (int Img, string Hint)[] rightEquip =
            {
                (eqArmour, "战甲"),
                (FindItemImage(ItemType.Amulet, 0), "勋章"),
                (FindItemImage(ItemType.Ring, 0), "戒指"),
                (FindItemImage(ItemType.Ring, 1), "戒指"),
            };
            (ItemType Type, string Hint, int Pick)[] botEquip =
            {
                (ItemType.Belt, "腰带", 0),
                (ItemType.Boots, "战靴", 0),
                (ItemType.Stone, "宝石", 0),
                (ItemType.Torch, "火把", 0),
            };

            for (int i = 0; i < 4; i++)
            {
                int sy = 28 + i * 64;
                _ = new MirItemSlot { Parent = stage, Theme = T, Location = new Point(8, sy), ItemImageIndex = leftEquip[i].Img, Selected = (i == 0) };
                Label(stage, leftEquip[i].Hint, 8, sy + 35, Color.FromArgb(166, 168, 174), size: 7, width: 38, center: true);

                _ = new MirItemSlot { Parent = stage, Theme = T, Location = new Point(leftW - 46, sy), ItemImageIndex = rightEquip[i].Img, ForceHoverPreview = (i == 0) };
                Label(stage, rightEquip[i].Hint, leftW - 46, sy + 35, Color.FromArgb(166, 168, 174), size: 7, width: 38, center: true);
            }

            int botRowY = paperH - 52;
            for (int i = 0; i < 4; i++)
            {
                int sx = 28 + i * 50;
                _ = new MirItemSlot { Parent = stage, Theme = T, Location = new Point(sx, botRowY), ItemImageIndex = FindItemImage(botEquip[i].Type, botEquip[i].Pick) };
                Label(stage, botEquip[i].Hint, sx, botRowY + 35, Color.FromArgb(166, 168, 174), size: 7, width: 38, center: true);
            }

            int rx = c.X + leftW + 10;
            int rw = c.Right - rx - 4;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(rx, topY), Size = new Size(rw, 22), Text = "核心战斗属性" };
            var statBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(rx, topY + 26), Size = new Size(rw, paperH - 26) };

            int sy2 = 8;
            Label(statBox, "生命值  1420 / 1420", 10, sy2, Color.FromArgb(255, 196, 186), size: 8, width: rw - 20);
            _ = new MirSkinProgressBar { Parent = statBox, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(10, sy2 + 16), Size = new Size(rw - 20, 9), Ratio = 0.92f };
            sy2 += 30;
            Label(statBox, "魔法值  310 / 380", 10, sy2, Color.FromArgb(176, 214, 255), size: 8, width: rw - 20);
            _ = new MirSkinProgressBar { Parent = statBox, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Mp, Location = new Point(10, sy2 + 16), Size = new Size(rw - 20, 9), Ratio = 0.81f };
            sy2 += 32;

            (string Key, string Val, Color Col)[] stats =
            {
                ("攻击力", "42 - 96", Color.FromArgb(255, 222, 134)),
                ("物理防御", "18 - 36", Color.FromArgb(228, 228, 224)),
                ("魔法防御", "12 - 24", Color.FromArgb(228, 228, 224)),
                ("魔法力", "0 - 4", Color.FromArgb(178, 192, 210)),
                ("道术力", "0 - 2", Color.FromArgb(178, 192, 210)),
                ("准  确", "+24", Color.FromArgb(164, 234, 178)),
                ("敏  捷", "+19", Color.FromArgb(164, 234, 178)),
                ("幸  运", "+7", Color.FromArgb(255, 212, 92)),
                ("攻  速", "+2", Color.FromArgb(255, 212, 92)),
                ("暴击率", "12% (+25%)", Color.FromArgb(255, 152, 118)),
                ("腕力/穿戴", "62/98 · 48/76", Color.FromArgb(196, 198, 206)),
            };
            foreach (var st in stats)
            {
                Label(statBox, st.Key, 10, sy2, Color.FromArgb(176, 176, 182), size: 8, width: 70);
                Label(statBox, st.Val, 74, sy2, st.Col, size: 8, width: rw - 84, right: true);
                sy2 += 21;
            }

            int expY = topY + paperH + 8;
            _ = new MirDivider { Parent = win, Theme = T, Location = new Point(c.X + 4, expY), Size = new Size(c.Width - 8, 6) };
            Label(win, "行会：沙巴克义气堂 (会长)   ·   伴侣：倾城之恋   ·   PK值：0", c.X + 8, expY + 10, Color.FromArgb(226, 214, 184), size: 8, width: c.Width - 16);
            _ = new MirSkinProgressBar
            {
                Parent = win, Theme = T, Style = MirProgressStyle.Standard, Tone = MirProgressTone.Xp,
                Location = new Point(c.X + 4, expY + 32), Size = new Size(c.Width - 8, 20),
                Ratio = 0.724f, LabelText = "Lv.42  经验 1,810,000 / 2,500,000 (72.4%)",
            };

            _ = new MirSkinCheckBox { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 4), Size = new Size(116, 18), Text = "隐藏头盔外观", Checked = false };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 184, f.Y + 1), Size = new Size(92, 22), Text = "英雄信息" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        // ------------------------------------------------------------------
        // 2. Inventory Dialog (随身背包)
        // ------------------------------------------------------------------

        private static void BuildInventoryDialog(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 562),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "随身背包 · 40格", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("普通包裹 (1/2)", "扩展包裹 (2/2)", "任务物品栏");
            tabs.SelectedIndex = 0;

            int gridBoxY = c.Y + 33;
            int gridBoxH = 224;
            var gridBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, gridBoxY), Size = new Size(c.Width - 8, gridBoxH) };

            int cellW = 44, cellH = 40;
            int startX = (gridBox.Size.Width - 8 * cellW) / 2 + 3;
            int startY = (gridBoxH - 5 * cellH) / 2 + 3;

            ItemType[] sampleOrder =
            {
                ItemType.Weapon, ItemType.Armour, ItemType.Helmet, ItemType.Necklace,
                ItemType.Ring, ItemType.Bracelet, ItemType.Boots, ItemType.Belt,
                ItemType.Potion, ItemType.Potion, ItemType.Scroll, ItemType.Scroll,
                ItemType.Ore, ItemType.Gem, ItemType.Book, ItemType.Meat,
                ItemType.Stone, ItemType.Amulet, ItemType.Torch, ItemType.Ring,
                ItemType.Potion, ItemType.Scroll,
            };

            for (int r = 0; r < 5; r++)
            for (int col = 0; col < 8; col++)
            {
                int idx = r * 8 + col;
                int imgIdx = idx < sampleOrder.Length ? FindItemImage(sampleOrder[idx], idx % 3) : -1;
                int cnt = idx is 8 or 9 or 20 ? 18 : (idx is 10 or 11 ? 6 : 1);
                _ = new MirItemSlot
                {
                    Parent = gridBox, Theme = T,
                    Location = new Point(startX + col * cellW, startY + r * cellH),
                    ItemImageIndex = imgIdx, Count = cnt,
                    ForceHoverPreview = (idx == 0), Selected = (idx == 8),
                };
            }

            // Quick-belt 6-slot strip
            int beltY = gridBoxY + gridBoxH + 8;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, beltY), Size = new Size(c.Width - 8, 22), Text = "快捷腰带栏 (1 - 6)" };
            var beltBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, beltY + 25), Size = new Size(c.Width - 8, 48) };
            for (int i = 0; i < 6; i++)
            {
                int bx = 18 + i * 54;
                var bSlot = new MirItemSlot
                {
                    Parent = beltBox, Theme = T, Location = new Point(bx, 7),
                    ItemImageIndex = i < 4 ? FindItemImage(i < 2 ? ItemType.Potion : ItemType.Scroll, i) : -1,
                    Count = i < 2 ? 12 : (i < 4 ? 5 : 1),
                };
                Label(bSlot, $"{i + 1}", 2, 1, Color.FromArgb(255, 224, 134), size: 7, width: 16);
            }
            Label(beltBox, "右键快速放入", beltBox.Size.Width - 104, 15, Color.FromArgb(164, 166, 174), size: 7, width: 94, right: true);

            // Weight & Gold & Search
            int infoY = beltY + 80;
            _ = new MirDivider { Parent = win, Theme = T, Location = new Point(c.X + 4, infoY), Size = new Size(c.Width - 8, 6) };

            Label(win, "背包负重", c.X + 6, infoY + 14, Color.FromArgb(204, 200, 190), size: 8, width: 62);
            _ = new MirSkinProgressBar
            {
                Parent = win, Theme = T, Style = MirProgressStyle.Standard, Tone = MirProgressTone.Gold,
                Location = new Point(c.X + 68, infoY + 12), Size = new Size(212, 18),
                Ratio = 0.62f, LabelText = "186 / 300 (62%)",
            };

            _ = new MirStatBadge
            {
                Parent = win, Theme = T, Kind = MirStatBadgeKind.Gold,
                Location = new Point(c.X + 288, infoY + 10), Size = new Size(c.Width - 292, 22),
                Text = "金币  1,284,500",
                PrimaryColour = Color.FromArgb(255, 224, 118),
                Bold = true,
            };

            var slotPill = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, infoY + 42), Size = new Size(132, 24) };
            Label(slotPill, "已用 22 / 40 格", 4, 2, Color.FromArgb(206, 210, 218), size: 8, width: 124, center: true);

            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(c.X + 142, infoY + 42), Size = new Size(c.Width - 146, 24), Placeholder = "搜索背包物品..." };

            // Footer
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(88, 22), Text = "一键整理" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 98, f.Y + 1), Size = new Size(88, 22), Text = "扩充包裹" };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 192, f.Y + 1), Size = new Size(88, 22), Text = "回收/丢弃" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 84, f.Y + 1), Size = new Size(80, 22), Text = "关 闭" };
        }

        // ------------------------------------------------------------------
        // 3. Skills Dialog (武学技能)
        // ------------------------------------------------------------------

        private static void BuildSkillsDialog(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 514),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "武学技能 · 战士", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("全部技能 (6)", "主动绝学", "被动心法", "连击配置");
            tabs.SelectedIndex = 0;

            int listY = c.Y + 33;
            int listH = 296;
            int listW = c.Width - 22;

            var listBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, listY), Size = new Size(listW, listH) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.X + 4 + listW + 2, listY), Size = new Size(12, listH), Maximum = 8, Value = 1 };

            (string Name, string Level, int Icon, float Mastery, string MasteryText, string Key, bool Sel)[] skills =
            {
                ("烈火剑法", "Lv.3", 50, 1.00f, "熟练度 3000 / 3000 (圆满)", "F1", true),
                ("半月弯刀", "Lv.3", 48, 0.84f, "熟练度 2520 / 3000", "F2", false),
                ("刺杀剑术", "Lv.3", 22, 1.00f, "熟练度 2400 / 2400 (圆满)", "F3", false),
                ("野蛮冲撞", "Lv.2", 52, 0.56f, "熟练度 1120 / 2000", "F4", false),
                ("攻杀剑术", "Lv.3", 12, 1.00f, "熟练度 1600 / 1600 (圆满)", "被动", false),
                ("基本剑术", "Lv.3", 6,  1.00f, "熟练度 1000 / 1000 (圆满)", "被动", false),
            };

            for (int i = 0; i < skills.Length; i++)
            {
                var sk = skills[i];
                int ry = 6 + i * 47;
                var row = new HighlightCard { Parent = listBox, Theme = T, Selected = sk.Sel, Location = new Point(6, ry), Size = new Size(listW - 12, 43) };

                var slotBg = new MirItemSlot { Parent = row, Theme = T, Location = new Point(5, 4) };
                _ = new SpriteBox { Parent = slotBg, Location = new Point(2, 2), Size = new Size(34, 30), Library = Libraries.MagIcon, Index = sk.Icon };

                Label(row, sk.Name, 50, 4, sk.Sel ? Color.FromArgb(255, 232, 146) : Color.FromArgb(236, 236, 240), size: 9, width: 140, bold: true);
                Label(row, sk.Level, 146, 5, Color.FromArgb(148, 214, 152), size: 8, width: 46, bold: true);
                Label(row, sk.MasteryText, 192, 5, Color.FromArgb(182, 186, 196), size: 7, width: 170);

                _ = new MirSkinProgressBar
                {
                    Parent = row, Theme = T, Style = MirProgressStyle.Slim,
                    Tone = sk.Mastery >= 1f ? MirProgressTone.Gold : MirProgressTone.Xp,
                    Location = new Point(50, 26), Size = new Size(298, 9), Ratio = sk.Mastery,
                };
                _ = new MirSkinButton { Parent = row, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(row.Size.Width - 54, 12), Size = new Size(46, 19), Text = sk.Key, Selected = sk.Sel };
            }

            int detY = listY + listH + 8;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, detY), Size = new Size(c.Width - 8, 22), Text = "烈火剑法 Lv.3 · 技能说明" };
            var descBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, detY + 25), Size = new Size(c.Width - 8, 52) };
            Label(descBox, "召唤火焰精灵附着武器，下一次近战攻击造成 260% 火焰伤害。\n消耗魔法：7 MP   ·   冷却时间：10 秒   ·   按 F1 键蓄力释放", 10, 8, Color.FromArgb(228, 224, 212), size: 8, width: c.Width - 28);

            _ = new MirSkinCheckBox { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 4), Size = new Size(134, 18), Text = "自动蓄力烈火剑法", Checked = true };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 186, f.Y + 1), Size = new Size(94, 22), Text = "重置快捷键" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        // ------------------------------------------------------------------
        // 4. Trade Dialog (安全交易)
        // ------------------------------------------------------------------

        private static void BuildTradeDialog(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 514),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "安全交易 · 与 铁血狂刀", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            int y = c.Y + 6;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 22), Text = "对方物品：铁血狂刀   [✓ 对方已锁定]" };
            y += 28;

            var topGrid = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(256, 94) };
            ItemType[] partnerItems = { ItemType.Weapon, ItemType.Ring, ItemType.Gem, ItemType.Book };
            for (int r = 0; r < 2; r++)
            for (int col = 0; col < 5; col++)
            {
                int idx = r * 5 + col;
                _ = new MirItemSlot { Parent = topGrid, Theme = T, Location = new Point(12 + col * 48, 10 + r * 38), ItemImageIndex = idx < partnerItems.Length ? FindItemImage(partnerItems[idx], idx) : -1, Selected = (idx == 0) };
            }

            var topInfo = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 266, y), Size = new Size(c.Width - 270, 94) };
            Label(topInfo, "对方出价金币", 10, 10, Color.FromArgb(182, 184, 190), size: 8, width: topInfo.Size.Width - 20);
            Label(topInfo, "250,000 金币", 10, 32, Color.FromArgb(255, 224, 118), size: 10, width: topInfo.Size.Width - 20, bold: true);
            Label(topInfo, "✓ 物品与金币已锁定", 10, 64, Color.FromArgb(128, 232, 146), size: 8, width: topInfo.Size.Width - 20);

            y += 108;
            _ = new MirDivider { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 6) };
            y += 16;

            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 22), Text = "己方物品：MacWar1   [编辑中]" };
            y += 28;

            var botGrid = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(256, 94) };
            ItemType[] myItems = { ItemType.Armour, ItemType.Necklace, ItemType.Potion };
            for (int r = 0; r < 2; r++)
            for (int col = 0; col < 5; col++)
            {
                int idx = r * 5 + col;
                _ = new MirItemSlot { Parent = botGrid, Theme = T, Location = new Point(12 + col * 48, 10 + r * 38), ItemImageIndex = idx < myItems.Length ? FindItemImage(myItems[idx], idx + 1) : -1, Count = idx == 2 ? 20 : 1, ForceHoverPreview = (idx == 1) };
            }

            var botInfo = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 266, y), Size = new Size(c.Width - 270, 94) };
            Label(botInfo, "输入交易金币", 10, 8, Color.FromArgb(182, 184, 190), size: 8, width: botInfo.Size.Width - 20);
            _ = new MirSkinInput { Parent = botInfo, Theme = T, Location = new Point(10, 28), Size = new Size(botInfo.Size.Width - 20, 24), Text = "80000", ForceFocusedPreview = true };
            _ = new MirSkinButton { Parent = botInfo, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(10, 60), Size = new Size(botInfo.Size.Width - 20, 20), Text = "放入金币" };

            y += 108;
            var tipBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 44) };
            Label(tipBox, "安全提示：双方锁定物品后才可点击“确认完成交易”，\n修改物品或金币将自动解除双方锁定状态。", 10, 6, Color.FromArgb(218, 204, 166), size: 8, width: tipBox.Size.Width - 20);

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(106, 22), Text = "锁定物品", Selected = true };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 118, f.Y + 1), Size = new Size(134, 22), Text = "确认完成交易" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 96, f.Y + 1), Size = new Size(92, 22), Text = "取消交易" };
        }

        // ------------------------------------------------------------------
        // 5. Login Dialog (账号登录)
        // ------------------------------------------------------------------

        private static void BuildLoginDialog(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 488),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "传奇 2 · 账号登录", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            int y = c.Y + 10;
            _ = new MirSectionHeader
            {
                Parent = win, Theme = T, Location = new Point(c.X + 8, y), Size = new Size(c.Width - 16, 24),
                Text = "当前服务器：一区 · 雷霆光芒    [流畅 12ms]",
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
            };
            y += 38;

            var formBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 20, y), Size = new Size(c.Width - 40, 142) };
            int fw = formBox.Size.Width;

            Label(formBox, "游戏账号", 18, 20, Color.FromArgb(236, 222, 186), size: 9, width: 76, bold: true);
            _ = new MirSkinInput { Parent = formBox, Theme = T, Location = new Point(98, 16), Size = new Size(fw - 118, 26), Text = "mactest1", ForceFocusedPreview = true };

            Label(formBox, "登录密码", 18, 58, Color.FromArgb(236, 222, 186), size: 9, width: 76, bold: true);
            _ = new MirSkinInput { Parent = formBox, Theme = T, Location = new Point(98, 54), Size = new Size(fw - 118, 26), Text = "••••••••" };

            _ = new MirSkinCheckBox { Parent = formBox, Theme = T, Location = new Point(98, 98), Size = new Size(106, 18), Text = "记住账号", Checked = true };
            _ = new MirSkinCheckBox { Parent = formBox, Theme = T, Location = new Point(210, 98), Size = new Size(106, 18), Text = "自动登录", Checked = false };
            _ = new MirSkinButton { Parent = formBox, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(fw - 78, 98), Size = new Size(58, 18), Text = "中 / EN" };

            y += 160;
            _ = new MirSkinButton
            {
                Parent = win, Theme = T, Variant = MirButtonVariant.Hero,
                Location = new Point(c.X + (c.Width - 270) / 2, y), Size = new Size(270, 35),
                Text = "进入玛法大陆 · 登 录",
            };

            y += 52;
            _ = new MirDivider { Parent = win, Theme = T, Location = new Point(c.X + 20, y), Size = new Size(c.Width - 40, 6) };
            y += 20;

            int bw = 124;
            int startX = c.X + (c.Width - (bw * 3 + 16)) / 2;
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(startX, y), Size = new Size(bw, 25), Text = "注册新账号" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(startX + bw + 8, y), Size = new Size(bw, 25), Text = "修改密码" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(startX + (bw + 8) * 2, y), Size = new Size(bw, 25), Text = "切换大区" };

            y += 42;
            var notice = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 20, y), Size = new Size(c.Width - 40, 56) };
            Label(notice, "最新公告：全新 2x Retina 引擎与跨图自动寻路已上线！\n健康游戏忠告：抵制不良游戏，拒绝盗版游戏，适度游戏益脑。", 12, 10, Color.FromArgb(196, 190, 174), size: 8, width: notice.Size.Width - 24);

            Label(win, "Crystal Native · 2x Retina", f.X + 8, f.Y + 4, Color.FromArgb(230, 224, 210), size: 8, width: 220);
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 92, f.Y + 1), Size = new Size(88, 22), Text = "退出游戏" };
        }

        // ------------------------------------------------------------------
        // 6. Character Select Scene Panel (角色选择)
        // ------------------------------------------------------------------

        private static void BuildCharSelectDialog(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 488),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "选择角色 · 一区 雷霆光芒", ShowCloseButton = false, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            int topY = c.Y + 6;
            int bodyH = c.Height - 12;
            int leftW = 218;

            var stage = new SpriteBox
            {
                Parent = win, Theme = T, DrawInsetBg = true, DrawSpotlight = true,
                Location = new Point(c.X + 4, topY), Size = new Size(leftW, bodyH),
                Library = Libraries.ChrSel, Index = 220, ScaleToFit = true,
            };
            Label(stage, "战神无双", 8, 10, Color.FromArgb(255, 228, 138), size: 11, width: leftW - 16, center: true, bold: true);
            Label(stage, "Lv.42  战士  ·  比奇省", 8, 34, Color.FromArgb(212, 220, 232), size: 8, width: leftW - 16, center: true);
            Label(stage, "最后在线：2026-12-10 20:55", 8, bodyH - 24, Color.FromArgb(164, 170, 182), size: 7, width: leftW - 16, center: true);

            int divX = c.X + leftW + 10;
            _ = new MirDivider { Parent = win, Theme = T, Orientation = DividerOrientation.Vertical, Location = new Point(divX, topY), Size = new Size(6, bodyH) };

            int rx = divX + 12;
            int rw = c.Right - rx - 4;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(rx, topY), Size = new Size(rw, 22), Text = "角色列表 (3 / 4)" };

            (string Name, string Meta, string Map, string ClassPart, bool Sel, bool Empty)[] chars =
            {
                ("战神无双", "Lv.42 · 战士 (男)", "所在：比奇省 安全区", "cls_warrior", true, false),
                ("青云道长", "Lv.35 · 道士 (男)", "所在：盟重省 土城", "cls_taoist", false, false),
                ("冰霜法神", "Lv.28 · 法师 (女)", "所在：毒蛇山谷", "cls_wizard", false, false),
                ("+ 创建新角色", "点击创建新的传奇冒险者", "可选：战 / 法 / 道 / 刺 / 弓", null, false, true),
            };

            for (int i = 0; i < chars.Length; i++)
            {
                var ch = chars[i];
                int cy = topY + 28 + i * 86;
                var card = new HighlightCard { Parent = win, Theme = T, Selected = ch.Sel, Empty = ch.Empty, Location = new Point(rx, cy), Size = new Size(rw, 78) };
                if (!ch.Empty)
                {
                    Color titleCol = ch.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(234, 234, 238);
                    Label(card, ch.Sel ? $"▶ {ch.Name}" : ch.Name, 12, 10, titleCol, size: 10, width: rw - 74, bold: true);
                    Label(card, ch.Meta, 12, 34, Color.FromArgb(204, 212, 222), size: 8, width: rw - 74);
                    Label(card, ch.Map, 12, 54, Color.FromArgb(156, 164, 178), size: 7, width: rw - 74);
                    if (!string.IsNullOrEmpty(ch.ClassPart))
                    {
                        _ = new UiKitPartBox
                        {
                            Parent = card, Theme = T, Part = ch.ClassPart, DrawMedallionBg = true,
                            Location = new Point(rw - 60, 15), Size = new Size(48, 48),
                        };
                    }
                }
                else
                {
                    Label(card, ch.Name, 12, 18, Color.FromArgb(172, 182, 198), size: 9, width: rw - 24, center: true, bold: true);
                    Label(card, ch.Meta, 12, 42, Color.FromArgb(132, 138, 150), size: 7, width: rw - 24, center: true);
                }
            }

            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(124, 22), Text = "开始游戏" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 134, f.Y + 1), Size = new Size(100, 22), Text = "创建角色" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 240, f.Y + 1), Size = new Size(100, 22), Text = "删除角色" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 96, f.Y + 1), Size = new Size(92, 22), Text = "返回登录" };
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static int FindWarriorEquipImage(ItemType type, int minReq, int fallbackSkip)
        {
            if (GameScene.ItemInfoList == null || GameScene.ItemInfoList.Count == 0)
                return FindItemImage(type, fallbackSkip);

            var match = GameScene.ItemInfoList.FirstOrDefault(x =>
                x.Type == type && x.Image > 0 &&
                (x.RequiredClass == RequiredClass.None || x.RequiredClass.HasFlag(RequiredClass.Warrior)) &&
                (x.RequiredGender == RequiredGender.None || x.RequiredGender.HasFlag(RequiredGender.Male)) &&
                x.RequiredAmount >= minReq &&
                (Libraries.StateItems == null || Libraries.StateItems.GetTrueSize(x.Image).Width > 0));
            if (match != null)
                return match.Image;
            return FindItemImage(type, fallbackSkip);
        }

        private static int FindItemImage(ItemType type, int skip)
        {
            if (GameScene.ItemInfoList == null || GameScene.ItemInfoList.Count == 0)
                return 1 + (int)type * 3;
            var matches = GameScene.ItemInfoList.Where(x => x.Type == type && x.Image > 0).ToList();
            if (matches.Count == 0)
                return GameScene.ItemInfoList[0].Image;
            return matches[skip % matches.Count].Image;
        }

        private static void Label(MirControl parent, string text, int x, int y, Color colour,
            int size = 9, int width = 200, bool center = false, bool right = false, bool bold = false)
        {
            int lines = string.IsNullOrEmpty(text) ? 1 : text.Split('\n').Length;
            int height = Math.Max(18, lines * (size + 8) + 4);
            var fmt = TextFormatFlags.VerticalCenter |
                (center ? TextFormatFlags.HorizontalCenter : (right ? TextFormatFlags.Right : TextFormatFlags.Left));
            if (lines > 1) fmt = TextFormatFlags.Left | TextFormatFlags.Top;

            _ = new MirLabel
            {
                Parent = parent,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = fmt,
                Font = new Font(Settings.FontName, size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColour = colour,
                Location = new Point(x, y),
                Size = new Size(width, height),
                OutLine = true,
                NotControl = true,
                Text = text ?? string.Empty,
                Visible = true,
            };
        }
    }
}
