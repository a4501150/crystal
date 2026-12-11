using System;
using System.Drawing;
using System.Linq;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirObjects;
using Client.MirScenes;
using Client.MirScenes.Dialogs;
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
        public static MirControl TryBuild(string kind)
        {
            return kind switch
            {
                "uikitdesktophud" => BuildDesktopOverallHudBlueprint(),
                "uikithudchat" => BuildFullHudAndChatCanvas(),
                "uikitcharinv" => BuildPairedCanvas(992, 596,
                    "新版界面蓝图 (1/8)：角色属性与装备（左）  ·  随身背包（右）",
                    (c, x, y) => BuildCharacterDialog(c, x, y),
                    (c, x, y) => BuildInventoryDialog(c, x, y)),
                "uikitskilltrade" => BuildPairedCanvas(992, 596,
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
            var selStage = new MirHighlightCard { Parent = worldBox, Theme = T, Selected = false, Location = new Point(12, 34), Size = new Size(worldBox.Size.Width - 24, 46) };
            Label(selStage, "选中目标（稀有蓝名）：", 8, 4, Color.FromArgb(166, 170, 180), size: 7, width: selStage.Size.Width - 16);
            var selLine = new MirRichTextLine { Parent = selStage, Location = new Point(8, 22), Size = new Size(selStage.Size.Width - 16, 18), Font = new Font(Settings.FontName, 9F, FontStyle.Bold), OutLine = true, NotControl = true };
            selLine.SetSpans(new[]
            {
                new RichTextSpan { Text = "    >", Color = Color.FromArgb(255, 224, 118) },
                new RichTextSpan { Text = "稀有_半兽勇士", Color = MonsterRarityData.GetProfile(MonsterType.Rare).NameColour },
                new RichTextSpan { Text = "<", Color = Color.FromArgb(255, 224, 118) },
            });

            var lockStage = new MirHighlightCard { Parent = worldBox, Theme = T, Selected = false, Location = new Point(12, 86), Size = new Size(worldBox.Size.Width - 24, 46) };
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
        // 1. Character Dialog (角色属性与装备) — Live CharacterDialog
        // ------------------------------------------------------------------

        private static UserItem MakeDemoItem(ItemType type, string fallbackName, ushort fallbackImage, ushort count = 1, int minReq = 0, int skip = 0)
        {
            ItemInfo info = null;
            if (GameScene.ItemInfoList != null && GameScene.ItemInfoList.Count > 0)
            {
                if (minReq > 0)
                {
                    info = GameScene.ItemInfoList.FirstOrDefault(x =>
                        x.Type == type && x.Image > 0 &&
                        (x.RequiredClass == RequiredClass.None || x.RequiredClass.HasFlag(RequiredClass.Warrior)) &&
                        (x.RequiredGender == RequiredGender.None || x.RequiredGender.HasFlag(RequiredGender.Male)) &&
                        x.RequiredAmount >= minReq &&
                        (Libraries.StateItems == null || Libraries.StateItems.GetTrueSize(x.Image).Width > 0));
                }
                info ??= GameScene.ItemInfoList.Where(x => x.Type == type && x.Image > 0).Skip(skip).FirstOrDefault()
                      ?? GameScene.ItemInfoList.FirstOrDefault(x => x.Type == type && x.Image > 0);
            }

            info ??= new ItemInfo
            {
                Name = fallbackName,
                Type = type,
                Image = fallbackImage,
                Durability = 25000,
                StackSize = Math.Max((ushort)1, count),
            };

            return new UserItem(info)
            {
                UniqueID = (ulong)(100000 + fallbackImage * 31 + skip),
                Count = count,
                CurrentDura = info.Durability > 0 ? info.Durability : (ushort)20000,
                MaxDura = info.Durability > 0 ? info.Durability : (ushort)20000,
            };
        }

        private static UserObject CreateDemoUserObject()
        {
            var actor = new UserObject
            {
                Name = "战神无双",
                Level = 42,
                Class = MirClass.Warrior,
                Gender = MirGender.Male,
                Hair = 1,
                HP = 1306,
                MP = 310,
                Experience = 1810000,
                MaxExperience = 2500000,
                GuildName = "沙巴克义气堂",
                GuildRankName = "会长",
                Reputation = 1280,
                ActiveTitle = "sabuk_lord",
                CurrentBagWeight = 186,
                CurrentHandWeight = 62,
                CurrentWearWeight = 48,
                Stats = new Stats(),
            };
            actor.Stats[Stat.HP] = 1420;
            actor.Stats[Stat.MP] = 380;
            actor.Stats[Stat.MinDC] = 42; actor.Stats[Stat.MaxDC] = 96;
            actor.Stats[Stat.MinAC] = 18; actor.Stats[Stat.MaxAC] = 36;
            actor.Stats[Stat.MinMAC] = 12; actor.Stats[Stat.MaxMAC] = 24;
            actor.Stats[Stat.MinMC] = 0; actor.Stats[Stat.MaxMC] = 4;
            actor.Stats[Stat.MinSC] = 0; actor.Stats[Stat.MaxSC] = 2;
            actor.Stats[Stat.Accuracy] = 24;
            actor.Stats[Stat.Agility] = 19;
            actor.Stats[Stat.Luck] = 7;
            actor.Stats[Stat.AttackSpeed] = 2;
            actor.Stats[Stat.CriticalRate] = 12;
            actor.Stats[Stat.CriticalDamage] = 25;
            actor.Stats[Stat.HandWeight] = 98;
            actor.Stats[Stat.WearWeight] = 76;
            actor.Stats[Stat.BagWeight] = 300;

            actor.Equipment[(int)EquipmentSlot.Weapon] = MakeDemoItem(ItemType.Weapon, "裁决之杖", 142, minReq: 26, skip: 2);
            actor.Equipment[(int)EquipmentSlot.Armour] = MakeDemoItem(ItemType.Armour, "天魔神甲", 60, minReq: 22, skip: 0);
            actor.Equipment[(int)EquipmentSlot.Helmet] = MakeDemoItem(ItemType.Helmet, "圣战头盔", 36, minReq: 20, skip: 1);
            actor.Equipment[(int)EquipmentSlot.Necklace] = MakeDemoItem(ItemType.Necklace, "绿色项链", 240, skip: 1);
            actor.Equipment[(int)EquipmentSlot.BraceletL] = MakeDemoItem(ItemType.Bracelet, "阎罗手套", 260, skip: 0);
            actor.Equipment[(int)EquipmentSlot.BraceletR] = MakeDemoItem(ItemType.Bracelet, "骑士手镯", 261, skip: 1);
            actor.Equipment[(int)EquipmentSlot.RingL] = MakeDemoItem(ItemType.Ring, "力量戒指", 280, skip: 0);
            actor.Equipment[(int)EquipmentSlot.RingR] = MakeDemoItem(ItemType.Ring, "麻痹戒指", 281, skip: 1);
            actor.Equipment[(int)EquipmentSlot.Amulet] = MakeDemoItem(ItemType.Amulet, "荣誉勋章", 300, skip: 0);
            actor.Equipment[(int)EquipmentSlot.Belt] = MakeDemoItem(ItemType.Belt, "雷霆腰带", 320, skip: 0);
            actor.Equipment[(int)EquipmentSlot.Boots] = MakeDemoItem(ItemType.Boots, "雷霆战靴", 330, skip: 0);
            actor.Equipment[(int)EquipmentSlot.Stone] = MakeDemoItem(ItemType.Stone, "魔血石", 340, skip: 0);
            actor.Equipment[(int)EquipmentSlot.Torch] = MakeDemoItem(ItemType.Torch, "火把", 350, skip: 0);

            actor.Magics.AddRange(new[]
            {
                new ClientMagic { Name = "烈火剑法", Spell = Spell.FlamingSword, Level = 3, Icon = 25, BaseCost = 7, Experience = 3000, Need1 = 500, Need2 = 1500, Need3 = 3000, Key = 1 },
                new ClientMagic { Name = "半月弯刀", Spell = Spell.HalfMoon, Level = 2, Icon = 24, BaseCost = 4, Experience = 2520, Need1 = 500, Need2 = 1500, Need3 = 3000, Key = 2 },
                new ClientMagic { Name = "刺杀剑术", Spell = Spell.Thrusting, Level = 3, Icon = 11, BaseCost = 0, Experience = 2400, Need1 = 400, Need2 = 1200, Need3 = 2400, Key = 3 },
                new ClientMagic { Name = "野蛮冲撞", Spell = Spell.ShoulderDash, Level = 2, Icon = 26, BaseCost = 6, Experience = 1120, Need1 = 400, Need2 = 1000, Need3 = 2000, Key = 4 },
                new ClientMagic { Name = "攻杀剑术", Spell = Spell.Slaying, Level = 3, Icon = 6, BaseCost = 0, Experience = 1600, Need1 = 300, Need2 = 800, Need3 = 1600, Key = 0 },
                new ClientMagic { Name = "基本剑术", Spell = Spell.Fencing, Level = 3, Icon = 3, BaseCost = 0, Experience = 1000, Need1 = 200, Need2 = 500, Need3 = 1000, Key = 0 },
            });

            return actor;
        }

        private static void BuildCharacterDialog(MirControl parent, int x0, int y0)
        {
            var demoActor = CreateDemoUserObject();
            var dlg = new CharacterDialog(MirGridType.Equipment, demoActor)
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
                Visible = true,
            };
            dlg.ApplyPreviewData(demoActor, showSkills: false, loverName: "倾城之恋");
        }

        // ------------------------------------------------------------------
        // 2. Inventory Dialog (随身背包) — Live InventoryDialog
        // ------------------------------------------------------------------

        private static void BuildInventoryDialog(MirControl parent, int x0, int y0)
        {
            var dlg = new InventoryDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
                Visible = true,
            };
            var items = new UserItem[46];
            items[0] = MakeDemoItem(ItemType.Potion, "强效太阳水", 100, count: 12, skip: 0);
            items[1] = MakeDemoItem(ItemType.Potion, "万年雪霜", 101, count: 12, skip: 1);
            items[2] = MakeDemoItem(ItemType.Scroll, "回城卷", 110, count: 5, skip: 0);
            items[3] = MakeDemoItem(ItemType.Scroll, "随机传送卷", 111, count: 5, skip: 1);

            ItemType[] sampleOrder =
            {
                ItemType.Weapon, ItemType.Armour, ItemType.Helmet, ItemType.Necklace,
                ItemType.Ring, ItemType.Bracelet, ItemType.Boots, ItemType.Belt,
                ItemType.Potion, ItemType.Potion, ItemType.Scroll, ItemType.Scroll,
                ItemType.Ore, ItemType.Gem, ItemType.Book, ItemType.Meat,
                ItemType.Stone, ItemType.Amulet, ItemType.Torch, ItemType.Ring,
                ItemType.Potion, ItemType.Scroll,
            };
            for (int i = 0; i < sampleOrder.Length; i++)
            {
                ushort cnt = (ushort)(i is 8 or 9 or 20 ? 18 : (i is 10 or 11 ? 6 : 1));
                items[6 + i] = MakeDemoItem(sampleOrder[i], sampleOrder[i].ToString(), (ushort)(120 + i), count: cnt, skip: i % 3);
            }

            dlg.ApplyPreviewData(items, curWeight: 186, maxWeight: 300, gold: 1284500);
        }

        // ------------------------------------------------------------------
        // 3. Skills Dialog (武学技能) — Live CharacterDialog (SkillPage)
        // ------------------------------------------------------------------

        private static void BuildSkillsDialog(MirControl parent, int x0, int y0)
        {
            var demoActor = CreateDemoUserObject();
            var dlg = new CharacterDialog(MirGridType.Equipment, demoActor)
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
                Visible = true,
            };
            dlg.ApplyPreviewData(demoActor, showSkills: true);
        }

        // ------------------------------------------------------------------
        // 4. Trade Dialog (安全交易) — Live TradeDialog
        // ------------------------------------------------------------------

        private static void BuildTradeDialog(MirControl parent, int x0, int y0)
        {
            var dlg = new TradeDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Movable = false,
                Visible = true,
            };
            var partnerItems = new UserItem[10];
            partnerItems[0] = MakeDemoItem(ItemType.Weapon, "屠龙", 142, skip: 0);
            partnerItems[1] = MakeDemoItem(ItemType.Ring, "圣战戒指", 280, skip: 1);
            partnerItems[2] = MakeDemoItem(ItemType.Gem, "祝福油", 160, skip: 2);
            partnerItems[3] = MakeDemoItem(ItemType.Book, "烈火剑法秘籍", 170, skip: 0);

            var myItems = new UserItem[10];
            myItems[0] = MakeDemoItem(ItemType.Armour, "圣战宝甲", 60, skip: 1);
            myItems[1] = MakeDemoItem(ItemType.Necklace, "圣战项链", 240, skip: 2);
            myItems[2] = MakeDemoItem(ItemType.Potion, "超级金创药", 100, count: 20, skip: 0);

            dlg.ApplyPreviewData("铁血狂刀", 250000, partnerItems, "MacWar1", 80000, myItems, "80000");
        }

        // ------------------------------------------------------------------
        // 5. Login Dialog (账号登录) — Live LoginScene.LoginDialog
        // ------------------------------------------------------------------

        private static void BuildLoginDialog(MirControl parent, int x0, int y0)
        {
            var win = new LoginScene.LoginDialog
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Visible = true,
            };
            win.ApplyDemoData("一区 · 雷霆光芒", 12, "mactest1", "12345678", remember: true, autoLogin: false, focusAccountPreview: true);
        }

        // ------------------------------------------------------------------
        // 6. Character Select Scene Panel (角色选择) — Live SelectScene.SelectCharacterPanel
        // ------------------------------------------------------------------

        private static void BuildCharSelectDialog(MirControl parent, int x0, int y0)
        {
            var panel = new SelectScene.SelectCharacterPanel
            {
                Parent = parent,
                Location = new Point(x0, y0),
                Visible = true,
            };
            var demoChars = new[]
            {
                new SelectInfo { Index = 1, Name = "战神无双", Level = 42, Class = MirClass.Warrior, Gender = MirGender.Male, LastAccess = new DateTime(2026, 12, 10, 20, 55, 0) },
                new SelectInfo { Index = 2, Name = "青云道长", Level = 35, Class = MirClass.Taoist, Gender = MirGender.Male, LastAccess = new DateTime(2026, 12, 10, 18, 20, 0) },
                new SelectInfo { Index = 3, Name = "冰霜法神", Level = 28, Class = MirClass.Wizard, Gender = MirGender.Female, LastAccess = new DateTime(2026, 12, 9, 22, 10, 0) },
            };
            panel.UpdateCharacters(demoChars, selectedIndex: 0, staticPreview: true,
                mapLabels: new[] { "比奇省 安全区", "盟重省 土城", "毒蛇山谷" });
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
