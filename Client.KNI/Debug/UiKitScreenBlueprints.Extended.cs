using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirScenes;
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

        private static MirControl BuildFullHudAndChatCanvas()
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            Libraries.MagIcon?.TryGetAtlasFrameRegion(0, out _, out _, out _);

            var canvas = new MirControl
            {
                Size = new Size(992, 608),
                BackColour = Color.Transparent,
                DrawControlTexture = false,
            };
            Label(canvas, "新版主界面完整蓝图：聊天框 · 目标头像与 Buff · 迷你地图 · 底部龙首主 HUD 状态栏", 6, 4, Color.Gold, size: 9, width: 980, bold: true);

            // Top-Left: Multi-Tab Chat Dialog (462x368)
            var chatWin = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(6, 26), Size = new Size(462, 368),
                FooterStyle = WindowFooterStyle.Slim, ShowWatermark = true,
                Title = "世界频道 · 聊天与系统消息", ShowCloseButton = true, Movable = false,
            };
            var cc = chatWin.ContentBounds;
            var chatTabs = new MirSkinTabBar { Parent = chatWin, Theme = T, Location = new Point(cc.X + 4, cc.Y + 4), Size = new Size(cc.Width - 8, 22) };
            chatTabs.SetTabs("全部", "附近", "私聊", "组队", "行会", "系统");
            chatTabs.SelectedIndex = 0;

            var chatLog = new MirInsetBox { Parent = chatWin, Theme = T, Location = new Point(cc.X + 4, cc.Y + 30), Size = new Size(cc.Width - 22, 248) };
            _ = new MirSkinScrollBar { Parent = chatWin, Theme = T, Location = new Point(cc.Right - 16, cc.Y + 30), Size = new Size(12, 248), Maximum = 20, Value = 18 };

            void AddChatRow(int idx, params (string Text, Color Col)[] parts)
            {
                var line = new MirRichTextLine
                {
                    Parent = chatLog, Location = new Point(8, 8 + idx * 24), Size = new Size(chatLog.Size.Width - 16, 20),
                    Font = new Font(Settings.FontName, 8F), OutLine = true, NotControl = true,
                };
                var spans = new RichTextSpan[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                    spans[i] = new RichTextSpan { Text = parts[i].Text, Color = parts[i].Col };
                line.SetSpans(spans);
            }

            AddChatRow(0, ("[系统] ", Color.FromArgb(255, 204, 102)), ("欢迎来到玛法大陆！当前版本支持中英文实时切换。", Color.FromArgb(228, 224, 212)));
            AddChatRow(1, ("[行会] ", Color.FromArgb(120, 232, 136)), ("沙巴克城主：", Color.FromArgb(255, 230, 146)), ("今晚 20:00 沙巴克攻城战集合！", Color.FromArgb(236, 236, 240)));
            AddChatRow(2, ("[附近] ", Color.FromArgb(212, 216, 226)), ("青云道长：", Color.FromArgb(156, 216, 255)), ("有人一起去沃玛寺庙三层吗？", Color.FromArgb(236, 236, 240)));
            AddChatRow(3, ("[掉落] ", Color.FromArgb(255, 166, 98)), ("战神无双 击杀 ◆沃玛教主 获得了 ", Color.FromArgb(228, 224, 212)), ("[裁决之杖 +3]", Color.FromArgb(255, 224, 96)));
            AddChatRow(4, ("[组队] ", Color.FromArgb(136, 212, 255)), ("冰霜法神：", Color.FromArgb(182, 226, 255)), ("坐标 ", Color.FromArgb(226, 226, 230)), ("比奇省(332,268)", Color.FromArgb(116, 238, 176)), (" 药水已补满", Color.FromArgb(226, 226, 230)));
            AddChatRow(5, ("[私聊] ", Color.FromArgb(255, 164, 218)), ("铁血狂刀 对你说：", Color.FromArgb(255, 186, 226)), ("裁决卖吗？25万金币收", Color.FromArgb(242, 236, 240)));
            AddChatRow(6, ("[任务] ", Color.FromArgb(255, 224, 128)), ("任务「猎杀沃玛教主」进度更新 (7/10)", Color.FromArgb(228, 224, 212)));
            AddChatRow(7, ("[战斗] ", Color.FromArgb(255, 126, 114)), ("你的 烈火剑法 对 半兽勇士 造成了 248 点暴击伤害！", Color.FromArgb(248, 206, 188)));
            AddChatRow(8, ("[提示] ", Color.FromArgb(164, 214, 248)), ("已自动拾取 金币 x1,850、强效太阳水 x2", Color.FromArgb(210, 218, 226)));

            int inpY = cc.Y + 284;
            _ = new MirSkinButton { Parent = chatWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cc.X + 4, inpY + 2), Size = new Size(46, 20), Text = "附近 ▾" };
            _ = new MirSkinInput { Parent = chatWin, Theme = T, Location = new Point(cc.X + 54, inpY), Size = new Size(cc.Width - 118, 24), Placeholder = "按回车输入消息（支持原生中文拼音 IME）..." };
            _ = new MirSkinButton { Parent = chatWin, Theme = T, Location = new Point(cc.Right - 60, inpY), Size = new Size(56, 24), Text = "发 送" };

            // Top-Middle: Target Portrait + Active Buffs + AutoPilot Banner (272x368)
            var midX = 478;
            // 1) Target Portrait Card
            var tgtCard = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(midX, 26), Size = new Size(272, 134),
                FooterStyle = WindowFooterStyle.Slim, ShowWatermark = false,
                Title = "当前目标 · Boss 头像框", ShowCloseButton = true, Movable = false,
            };
            var tpc = tgtCard.ContentBounds;
            var crest = new MirItemSlot { Parent = tgtCard, Theme = T, Location = new Point(tpc.X + 6, tpc.Y + 6), Size = new Size(48, 48), Selected = true };
            _ = new SpriteBox { Parent = crest, Location = new Point(4, 4), Size = new Size(40, 40), Library = Libraries.MagIcon, Index = 50 };
            Label(tgtCard, "◆沃玛教主 (Lv.45)", tpc.X + 62, tpc.Y + 4, Color.FromArgb(255, 168, 102), size: 9, width: 176, bold: true);
            Label(tgtCard, "首领 · 弱雷电 · 距离 4m", tpc.X + 62, tpc.Y + 22, Color.FromArgb(192, 194, 204), size: 7, width: 176);
            _ = new MirSkinProgressBar
            {
                Parent = tgtCard, Theme = T, Tone = MirProgressTone.Hp,
                Location = new Point(tpc.X + 62, tpc.Y + 40), Size = new Size(tpc.Width - 68, 16),
                Ratio = 0.64f, LabelText = "HP 1,408 / 2,200 (64%)",
            };
            _ = new MirSkinButton { Parent = tgtCard, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(tpc.X + 6, tpc.Y + 62), Size = new Size(74, 18), Text = "★ 已锁定", Active = true };
            _ = new MirSkinButton { Parent = tgtCard, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(tpc.X + 86, tpc.Y + 62), Size = new Size(74, 18), Text = "查看掉落" };
            _ = new MirSkinButton { Parent = tgtCard, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(tpc.X + 166, tpc.Y + 62), Size = new Size(tpc.Width - 172, 18), Text = "切换目标" };

            // 2) Active Buffs & Debuffs Strip
            var buffCard = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(midX, 168), Size = new Size(272, 118),
                FooterStyle = WindowFooterStyle.Slim, ShowWatermark = false,
                Title = "增益 / 异常状态 (Buffs)", ShowCloseButton = false, Movable = false,
            };
            var bc = buffCard.ContentBounds;
            (int Icon, string Time, bool Debuff)[] buffs =
            {
                (50, "14m", false), (48, "8m", false), (22, "42s", false), (12, "3m", false), (52, "12s", true),
            };
            for (int i = 0; i < buffs.Length; i++)
            {
                var bSlot = new MirItemSlot
                {
                    Parent = buffCard, Theme = T,
                    Location = new Point(bc.X + 6 + i * 48, bc.Y + 6),
                    Size = new Size(42, 38),
                    Selected = !buffs[i].Debuff && i == 0,
                };
                _ = new SpriteBox { Parent = bSlot, Location = new Point(3, 3), Size = new Size(36, 32), Library = Libraries.MagIcon, Index = buffs[i].Icon };
                Label(buffCard, buffs[i].Time, bc.X + 6 + i * 48, bc.Y + 46, buffs[i].Debuff ? Color.FromArgb(255, 116, 108) : Color.FromArgb(148, 228, 166), size: 7, width: 42, center: true, bold: true);
            }

            // 3) AutoPilot Navigation Status Pill
            var navCard = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(midX, 294), Size = new Size(272, 100),
                FooterStyle = WindowFooterStyle.Slim, ShowHeader = false, ShowWatermark = false, Movable = false,
            };
            var nc = navCard.ContentBounds;
            Label(navCard, "跨图自动寻路中 · 剩余 2 跳", nc.X + 6, nc.Y + 2, Color.FromArgb(255, 224, 134), size: 8, width: 170, bold: true);
            _ = new MirSkinButton { Parent = navCard, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(nc.Right - 58, nc.Y), Size = new Size(54, 18), Text = "取消" };
            Label(navCard, "目标：沃玛森林 · 武器店老板 (142, 88)", nc.X + 6, nc.Y + 24, Color.FromArgb(216, 220, 228), size: 7, width: nc.Width - 12);
            _ = new MirSkinProgressBar { Parent = navCard, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Gold, Location = new Point(nc.X + 6, nc.Y + 46), Size = new Size(nc.Width - 12, 10), Ratio = 0.58f };

            // Top-Right: MiniMap Widget (228x368)
            var mmWin = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(758, 26), Size = new Size(228, 368),
                FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "比奇省 (332, 268)", ShowCloseButton = false, CenterTitle = false, Movable = false,
            };
            var mc = mmWin.ContentBounds;
            var mf = mmWin.FooterBounds;
            _ = new MirSkinButton { Parent = mmWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(178, 7), Size = new Size(40, 17), Text = "大地图" };

            var mmCanvas = new StyledCanvasPanel
            {
                Parent = mmWin, Theme = T,
                Location = new Point(mc.X + 4, mc.Y + 4), Size = new Size(mc.Width - 8, 198),
                Painter = r =>
                {
                    // Stylized dark topographic radar map with roads, city walls, NPC/Quest/Player markers
                    var inner = new Rectangle(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
                    DXManager.FillRect(inner, Color.FromArgb(245, 22, 28, 22));
                    // Town courtyard walls
                    DXManager.StrokeRect(new Rectangle(inner.X + 38, inner.Y + 34, 104, 108), Color.FromArgb(200, 128, 110, 74), 2);
                    // Main roads
                    DXManager.FillRect(new Rectangle(inner.X + 86, inner.Y + 6, 8, inner.Height - 12), Color.FromArgb(145, 86, 74, 52));
                    DXManager.FillRect(new Rectangle(inner.X + 6, inner.Y + 84, inner.Width - 12, 8), Color.FromArgb(145, 86, 74, 52));
                    // Planned nav path dots
                    for (int k = 0; k < 6; k++)
                        DXManager.FillRect(new Rectangle(inner.X + 90 + k * 9, inner.Y + 86 - k * 8, 4, 4), Color.FromArgb(230, 255, 214, 96));
                    // Player marker (white/gold)
                    DXManager.FillRect(new Rectangle(inner.X + 87, inner.Y + 85, 6, 6), Color.White);
                    // NPC dots (green), Monster dots (red), Quest gold star
                    DXManager.FillRect(new Rectangle(inner.X + 54, inner.Y + 58, 5, 5), Color.FromArgb(255, 92, 232, 118));
                    DXManager.FillRect(new Rectangle(inner.X + 124, inner.Y + 116, 5, 5), Color.FromArgb(255, 92, 232, 118));
                    DXManager.FillRect(new Rectangle(inner.X + 146, inner.Y + 38, 6, 6), Color.FromArgb(255, 255, 218, 68));
                    DXManager.FillRect(new Rectangle(inner.X + 26, inner.Y + 148, 5, 5), Color.FromArgb(255, 236, 72, 66));
                    DXManager.FillRect(new Rectangle(inner.X + 158, inner.Y + 154, 5, 5), Color.FromArgb(255, 236, 72, 66));
                },
            };
            _ = mmCanvas;

            var mmInfo = new MirInsetBox { Parent = mmWin, Theme = T, Location = new Point(mc.X + 4, mc.Y + 208), Size = new Size(mc.Width - 8, 82) };
            Label(mmInfo, "• 安全区：允许摆摊/交易\n• 绿点 NPC · 金点 任务\n• 红点 怪物 · 白点 自己", 8, 8, Color.FromArgb(212, 210, 198), size: 7, width: mmInfo.Size.Width - 16);

            _ = new MirSkinButton { Parent = mmWin, Theme = T, Location = new Point(mf.X + 2, mf.Y + 1), Size = new Size(96, 22), Text = "世界大地图 (B)" };
            _ = new MirSkinButton { Parent = mmWin, Theme = T, Location = new Point(mf.Right - 96, mf.Y + 1), Size = new Size(94, 22), Text = "跨图寻路" };

            // Bottom Full-Width Main HUD Bar (980x192) — Dragon Orb + 10-Slot Skill Bar + EXP + Image #7 Right Cluster
            var hudWin = new MirWindowFrame
            {
                Parent = canvas, Theme = T, Location = new Point(6, 404), Size = new Size(980, 192),
                FooterStyle = WindowFooterStyle.Slim, ShowHeader = false, ShowWatermark = true, Movable = false,
            };
            var hc = hudWin.ContentBounds;

            // Left: Dragon-Crest MirVitalOrb + Level/Name Pill
            var mainOrb = new MirVitalOrb { Parent = hudWin, Theme = T, Location = new Point(hc.X + 6, hc.Y + 2), Size = new Size(104, 124) };
            mainOrb.SetVitals(1280, 1420, 310, 380, hpOnly: false);
            var lvBadge = new MirInsetBox { Parent = hudWin, Theme = T, Location = new Point(hc.X + 4, hc.Y + 128), Size = new Size(34, 22) };
            Label(lvBadge, "42", 2, 2, Color.FromArgb(255, 232, 148), size: 8, width: 30, center: true, bold: true);
            var nameBadge = new MirInsetBox { Parent = hudWin, Theme = T, Location = new Point(hc.X + 40, hc.Y + 128), Size = new Size(74, 22) };
            Label(nameBadge, "战神无双", 2, 2, Color.FromArgb(242, 238, 226), size: 8, width: 70, center: true);

            // Center: Mode Chips + 10-Slot Quick Skill Bar + 6-Slot Belt + Full-Width EXP Bar
            int cx = hc.X + 122;
            int cw = 674;
            Label(hudWin, "比奇省 (332, 268)  ·  安全区", cx, hc.Y + 4, Color.FromArgb(234, 222, 186), size: 8, width: 220, bold: true);
            _ = new MirSkinButton { Parent = hudWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cx + 226, hc.Y + 2), Size = new Size(72, 18), Text = "攻击: 和平" };
            _ = new MirSkinButton { Parent = hudWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cx + 304, hc.Y + 2), Size = new Size(72, 18), Text = "宝宝: 休息" };
            _ = new MirSkinButton { Parent = hudWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cx + 382, hc.Y + 2), Size = new Size(72, 18), Text = "声音: 开启" };
            _ = new MirSkinButton { Parent = hudWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cx + 460, hc.Y + 2), Size = new Size(68, 18), Text = "中文/EN" };
            _ = new MirSkinButton { Parent = hudWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cx + 534, hc.Y + 2), Size = new Size(68, 18), Text = "自动拾取", Selected = true };
            _ = new MirSkinButton { Parent = hudWin, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(cx + 608, hc.Y + 2), Size = new Size(66, 18), Text = "挂机辅助" };

            // 10 Quick Skill Slots (F1..F10) + 4 Quick Potion Slots
            var barInset = new MirInsetBox { Parent = hudWin, Theme = T, Location = new Point(cx, hc.Y + 26), Size = new Size(cw, 90) };
            int[] fIcons = { 50, 48, 22, 52, 12, 6, 42, 34, 18, 26 };
            for (int i = 0; i < 10; i++)
            {
                var qSlot = new MirItemSlot { Parent = barInset, Theme = T, Location = new Point(8 + i * 44, 8), Selected = (i == 0) };
                _ = new SpriteBox { Parent = qSlot, Location = new Point(2, 2), Size = new Size(34, 30), Library = Libraries.MagIcon, Index = fIcons[i] };
                Label(qSlot, $"F{i + 1}", 2, 1, Color.FromArgb(255, 228, 134), size: 7, width: 24);
            }
            // Right of skills: 5 quick belt potion/scroll slots
            _ = new MirDivider { Parent = barInset, Theme = T, Orientation = DividerOrientation.Vertical, Location = new Point(450, 8), Size = new Size(6, 74) };
            for (int i = 0; i < 5; i++)
            {
                var pSlot = new MirItemSlot
                {
                    Parent = barInset, Theme = T, Location = new Point(460 + i * 42, 8),
                    ItemImageIndex = FindItemImage(i < 3 ? ItemType.Potion : ItemType.Scroll, i),
                    Count = i < 3 ? 18 : 6,
                };
                Label(pSlot, $"{i + 1}", 2, 1, Color.FromArgb(204, 232, 255), size: 7, width: 16);
            }
            // Bottom row inside barInset: compact hotkey hints
            Label(barInset, "快捷技能栏 (F1 - F10 · 右键技能绑定)                     快捷腰带 (1 - 5 · 瞬间补给)", 10, 50, Color.FromArgb(164, 166, 176), size: 7, width: cw - 20);
            _ = new MirSkinProgressBar { Parent = barInset, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Gold, Location = new Point(10, 70), Size = new Size(cw - 20, 10), Ratio = 0.72f };

            // Bottom Full-Width EXP Bar
            _ = new MirSkinProgressBar
            {
                Parent = hudWin, Theme = T, Style = MirProgressStyle.Standard, Tone = MirProgressTone.Xp,
                Location = new Point(cx, hc.Y + 126), Size = new Size(cw, 22),
                Ratio = 0.684f, LabelText = "EXP  68.42%   (1,710,500 / 2,500,000)",
            };

            // Right Cluster: Authentic Image #7 Medallions + 5 Sapphire Action Icons + Weight & Gold Badges
            int rx = cx + cw + 12;
            int rw = hc.Right - rx - 4;
            _ = new MirDivider { Parent = hudWin, Theme = T, Orientation = DividerOrientation.Vertical, Location = new Point(rx - 8, hc.Y + 4), Size = new Size(6, 146) };

            _ = new MirHudIconButton { Parent = hudWin, Theme = T, Kind = MirHudIconKind.ShopMedallion, Location = new Point(rx + 20, hc.Y + 6), Size = new Size(44, 42) };
            _ = new MirHudIconButton { Parent = hudWin, Theme = T, Kind = MirHudIconKind.MenuMedallion, Location = new Point(rx + 78, hc.Y + 5), Size = new Size(44, 44) };

            MirHudIconKind[] rIcons = { MirHudIconKind.Character, MirHudIconKind.Inventory, MirHudIconKind.Skills, MirHudIconKind.Quests, MirHudIconKind.Options };
            for (int i = 0; i < rIcons.Length; i++)
                _ = new MirHudIconButton { Parent = hudWin, Theme = T, Kind = rIcons[i], Location = new Point(rx + 2 + i * 28, hc.Y + 58), Size = new Size(26, 26) };

            _ = new MirStatBadge { Parent = hudWin, Theme = T, Kind = MirStatBadgeKind.Weight, Location = new Point(rx + 2, hc.Y + 94), Size = new Size(rw - 4, 22), Text = "61", SecondaryText = "45" };
            _ = new MirStatBadge { Parent = hudWin, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(rx + 2, hc.Y + 124), Size = new Size(rw - 4, 22), Text = "1,284,500" };

            return canvas;
        }

        // ------------------------------------------------------------------
        // 4. NPC Dialog (NPC 对话) & NPC Goods Shop (NPC 商店)
        // ------------------------------------------------------------------

        private static void BuildNpcDialogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 520),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "比奇省 · 铁匠铺老板", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var header = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 22), Text = "武器锻造与修理 · NPC 对话" };
            _ = header;

            var body = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 32), Size = new Size(c.Width - 22, 266) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.Right - 16, c.Y + 32), Size = new Size(12, 266), Maximum = 10, Value = 0 };

            Label(body, "欢迎光临比奇城最好的铁匠铺，勇士！\n近来沃玛森林的魔物越发猖獗，没有一把称手的兵器可不行。\n我可以为你修理磨损的装备，或者锻造更加锋利的武器。", 12, 12, Color.FromArgb(232, 228, 216), size: 8, width: body.Size.Width - 24);

            // Single-pass MirRichTextLine clickable NPC hyperlinks
            void AddLinkRow(int y, string leftLink, string rightLink = null)
            {
                var line = new MirRichTextLine
                {
                    Parent = body, Location = new Point(14, y), Size = new Size(body.Size.Width - 28, 20),
                    Font = new Font(Settings.FontName, 9F, FontStyle.Bold), OutLine = true, NotControl = true,
                };
                if (rightLink == null)
                    line.SetSpans(new[] { new RichTextSpan { Text = leftLink, Color = Color.FromArgb(255, 224, 96) } });
                else
                    line.SetSpans(new[]
                    {
                        new RichTextSpan { Text = leftLink, Color = Color.FromArgb(255, 224, 96) },
                        new RichTextSpan { Text = "          ", Color = Color.White },
                        new RichTextSpan { Text = rightLink, Color = Color.FromArgb(124, 222, 255) },
                    });
            }

            AddLinkRow(92, "<购买武器装备>", "<出售闲置武器>");
            AddLinkRow(120, "<普通修理>", "<特殊精修 (不降持久)>");
            AddLinkRow(148, "<武器升级与炼制>", "<查看强化规则>");
            AddLinkRow(176, "<[任务] 收集黑铁矿石 (可提交)>");
            AddLinkRow(204, "<离开对话>");
            Label(body, "提示：所有超链接使用 MirRichTextLine 单遍渲染，支持悬停高亮与精准点击。", 12, 236, Color.FromArgb(154, 160, 172), size: 7, width: body.Size.Width - 24);

            // Quest reward card at bottom of NPC dialog
            int qy = c.Y + 306;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, qy), Size = new Size(c.Width - 8, 22), Text = "可提交任务奖励预览：收集黑铁矿石" };
            var qBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, qy + 26), Size = new Size(c.Width - 8, 86) };
            for (int i = 0; i < 3; i++)
            {
                _ = new MirItemSlot
                {
                    Parent = qBox, Theme = T, Location = new Point(12 + i * 46, 12),
                    ItemImageIndex = FindItemImage(i == 0 ? ItemType.Weapon : (i == 1 ? ItemType.Ore : ItemType.Potion), i),
                    Count = i == 2 ? 10 : 1, Selected = (i == 0),
                };
            }
            Label(qBox, "经验值 +25,000\n金币 +15,000  ·  声望 +2", 162, 16, Color.FromArgb(255, 224, 134), size: 8, width: qBox.Size.Width - 174);
            Label(qBox, "状态：✓ 已达成目标 (黑铁矿石 5/5)", 12, 56, Color.FromArgb(132, 232, 148), size: 8, width: qBox.Size.Width - 24);

            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(116, 22), Text = "提交任务领奖" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 126, f.Y + 1), Size = new Size(100, 22), Text = "打开商店" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        private static void BuildNpcShopBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 520),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "比奇武器店 · 商店交易", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("购买商品", "出售物品", "装备修理", "特修服务");
            tabs.SelectedIndex = 0;

            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 32), Size = new Size(270, 24), Placeholder = "搜索商品名称..." };
            _ = new MirStatBadge { Parent = win, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(c.X + 282, c.Y + 33), Size = new Size(c.Width - 286, 22), Text = "1,284,500" };

            int listY = c.Y + 62;
            int listH = 266;
            int listW = c.Width - 22;
            var listBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, listY), Size = new Size(listW, listH) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.X + 4 + listW + 2, listY), Size = new Size(12, listH), Maximum = 16, Value = 2 };

            (string Name, string Stat, string Price, ItemType Type, int Skip, bool Sel)[] goods =
            {
                ("炼狱", "攻击 0-25 · 需要等级 26", "185,000", ItemType.Weapon, 0, true),
                ("井中月", "攻击 7-22 · 需要等级 28", "320,000", ItemType.Weapon, 1, false),
                ("修罗", "攻击 0-20 · 需要等级 22", "68,000", ItemType.Weapon, 2, false),
                ("重盔甲 (男)", "防御 4-7 · 魔御 2-3", "42,000", ItemType.Armour, 0, false),
                ("强效太阳水", "瞬间恢复 HP+50 / MP+50", "1,200", ItemType.Potion, 0, false),
                ("随机传送卷", "随机瞬移至当前地图某处", "450", ItemType.Scroll, 0, false),
            };
            for (int i = 0; i < goods.Length; i++)
            {
                var g = goods[i];
                var row = new HighlightCard { Parent = listBox, Theme = T, Selected = g.Sel, Location = new Point(6, 6 + i * 42), Size = new Size(listW - 12, 39) };
                _ = new MirItemSlot { Parent = row, Theme = T, Location = new Point(4, 2), Size = new Size(36, 34), ItemImageIndex = FindItemImage(g.Type, g.Skip) };
                Label(row, g.Name, 48, 3, g.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240), size: 9, width: 150, bold: true);
                Label(row, g.Stat, 48, 21, Color.FromArgb(174, 178, 188), size: 7, width: 220);
                Label(row, $"{g.Price} 金币", row.Size.Width - 118, 10, Color.FromArgb(255, 216, 112), size: 8, width: 108, right: true, bold: true);
            }

            // Selected item detail preview
            int py = listY + listH + 8;
            var det = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, py), Size = new Size(c.Width - 8, 82) };
            Label(det, "已选商品：炼狱   ·   单价 185,000 金币", 10, 8, Color.FromArgb(255, 228, 146), size: 8, width: det.Size.Width - 20, bold: true);
            Label(det, "重量 60 · 持久 28/28 · 战士专属重斧\n当前购买数量：", 10, 28, Color.FromArgb(212, 212, 206), size: 8, width: 240);
            _ = new MirSkinInput { Parent = det, Theme = T, Location = new Point(110, 48), Size = new Size(64, 22), Text = "1" };
            _ = new MirSkinCheckBox { Parent = det, Theme = T, Location = new Point(200, 50), Size = new Size(160, 18), Text = "自动穿戴 / 堆叠放入", Checked = true };

            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(116, 22), Text = "购买选中商品" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 126, f.Y + 1), Size = new Size(110, 22), Text = "全身一键修理" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        // ------------------------------------------------------------------
        // 5. Quest Log (任务日志) & Mail / Parcel (邮件包裹)
        // ------------------------------------------------------------------

        private static void BuildQuestLogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 520),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "任务日志 · 玛法编年史", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("进行中 (5)", "主线剧情", "日常悬赏", "已完成 (48)");
            tabs.SelectedIndex = 0;

            int topY = c.Y + 33;
            int bodyH = c.Height - 40;
            int leftW = 196;

            var qList = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, topY), Size = new Size(leftW - 14, bodyH) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.X + 4 + leftW - 12, topY), Size = new Size(12, bodyH), Maximum = 10, Value = 1 };

            (string Title, string Tag, bool Sel, bool Done)[] quests =
            {
                ("沃玛教主的威胁", "主线 · 7/10", true, false),
                ("收集黑铁矿石", "支线 · ✓可交", false, true),
                ("比奇城防巡逻", "日常 · 2/3", false, false),
                ("毒蛇山谷清剿", "悬赏 · 0/15", false, false),
                ("矿洞深处的异动", "主线 · 1/1", false, true),
            };
            for (int i = 0; i < quests.Length; i++)
            {
                var q = quests[i];
                var card = new HighlightCard { Parent = qList, Theme = T, Selected = q.Sel, Location = new Point(5, 6 + i * 54), Size = new Size(qList.Size.Width - 10, 48) };
                Label(card, q.Title, 8, 6, q.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(234, 234, 238), size: 8, width: card.Size.Width - 16, bold: true);
                Label(card, q.Tag, 8, 26, q.Done ? Color.FromArgb(132, 232, 148) : Color.FromArgb(174, 182, 196), size: 7, width: card.Size.Width - 16);
            }

            int divX = c.X + leftW + 8;
            _ = new MirDivider { Parent = win, Theme = T, Orientation = DividerOrientation.Vertical, Location = new Point(divX, topY), Size = new Size(6, bodyH) };

            int rx = divX + 10;
            int rw = c.Right - rx - 4;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(rx, topY), Size = new Size(rw, 22), Text = "沃玛教主的威胁 (Lv.30)" };

            var desc = new MirInsetBox { Parent = win, Theme = T, Location = new Point(rx, topY + 28), Size = new Size(rw, 114) };
            Label(desc, "比奇城主委托你前往沃玛寺庙，清剿沃玛护卫并带回沃玛号角。\n\n接取 NPC：比奇城主 (332, 268)\n交付 NPC：比奇城主 (332, 268)", 10, 8, Color.FromArgb(228, 224, 212), size: 8, width: rw - 20);

            Label(win, "当前进度：击杀沃玛护卫", rx, topY + 150, Color.FromArgb(238, 218, 162), size: 8, width: rw, bold: true);
            _ = new MirSkinProgressBar { Parent = win, Theme = T, Tone = MirProgressTone.Xp, Location = new Point(rx, topY + 170), Size = new Size(rw, 18), Ratio = 0.70f, LabelText = "7 / 10 (70%)" };

            _ = new MirDivider { Parent = win, Theme = T, Location = new Point(rx, topY + 198), Size = new Size(rw, 6) };
            Label(win, "完成奖励：经验 +80,000  ·  金币 +50,000", rx, topY + 210, Color.FromArgb(255, 224, 128), size: 8, width: rw);
            for (int i = 0; i < 4; i++)
            {
                _ = new MirItemSlot
                {
                    Parent = win, Theme = T, Location = new Point(rx + i * 44, topY + 234),
                    ItemImageIndex = FindItemImage(i == 0 ? ItemType.Weapon : (i == 1 ? ItemType.Ring : ItemType.Potion), i),
                    Count = i >= 2 ? 10 : 1, Selected = (i == 0),
                };
            }
            _ = new MirSkinCheckBox { Parent = win, Theme = T, Location = new Point(rx, topY + 282), Size = new Size(rw, 18), Text = "在右侧追踪栏置顶显示", Checked = true };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Hero, Location = new Point(rx, topY + 314), Size = new Size(rw, 33), Text = "跨图自动寻路前往" };

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(100, 22), Text = "追踪设置" };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 110, f.Y + 1), Size = new Size(94, 22), Text = "放弃任务" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        private static void BuildMailDialogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 520),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "玛法驿站 · 邮件与包裹", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("收件箱 (3 未读)", "发送邮件 / 寄件", "拍卖行回款");
            tabs.SelectedIndex = 0;

            int listY = c.Y + 33;
            int listH = 148;
            var inbox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, listY), Size = new Size(c.Width - 22, listH) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.Right - 16, listY), Size = new Size(12, listH), Maximum = 10, Value = 0 };

            (string From, string Subj, string Date, bool Unread, bool Sel)[] mails =
            {
                ("寄售拍卖行", "【成交】您寄售的「裁决之杖」已售出", "10分钟前", true, true),
                ("沙巴克城主", "攻城战补给包裹发放", "2小时前", true, false),
                ("铁血狂刀", "黑铁矿石已寄出，请查收", "昨天", false, false),
            };
            for (int i = 0; i < mails.Length; i++)
            {
                var m = mails[i];
                var row = new HighlightCard { Parent = inbox, Theme = T, Selected = m.Sel, Location = new Point(6, 6 + i * 44), Size = new Size(inbox.Size.Width - 12, 40) };
                Label(row, (m.Unread ? "● " : "  ") + m.Subj, 8, 4, m.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(234, 234, 238), size: 8, width: row.Size.Width - 96, bold: m.Unread);
                Label(row, $"发件人：{m.From}", 16, 22, Color.FromArgb(170, 176, 188), size: 7, width: 200);
                Label(row, m.Date, row.Size.Width - 82, 11, Color.FromArgb(154, 160, 174), size: 7, width: 74, right: true);
            }

            // Reader & Attachments
            int ry = listY + listH + 8;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, ry), Size = new Size(c.Width - 8, 22), Text = "邮件正文 · 发件人：寄售拍卖行" };
            var reader = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, ry + 26), Size = new Size(c.Width - 8, 100) };
            Label(reader, "尊敬的 战神无双：\n您寄售的物品「裁决之杖 +3」已被玩家「青云道长」拍下！\n扣除 5% 手续费后，实得货款 237,500 金币及赠品包裹已附在下方，请在 30 天内查收。", 10, 10, Color.FromArgb(228, 224, 212), size: 8, width: reader.Size.Width - 20);

            int ay = ry + 134;
            var attach = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, ay), Size = new Size(c.Width - 8, 94) };
            Label(attach, "附件包裹与随附金币：", 10, 6, Color.FromArgb(242, 220, 152), size: 8, width: 200, bold: true);
            _ = new MirStatBadge { Parent = attach, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(attach.Size.Width - 154, 5), Size = new Size(144, 20), Text = "237,500" };
            for (int i = 0; i < 5; i++)
            {
                _ = new MirItemSlot
                {
                    Parent = attach, Theme = T, Location = new Point(12 + i * 48, 36),
                    ItemImageIndex = i < 3 ? FindItemImage(i == 0 ? ItemType.Gem : ItemType.Potion, i) : -1,
                    Count = i == 2 ? 15 : 1, Selected = (i == 0),
                };
            }
            _ = new MirSkinButton { Parent = attach, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(attach.Size.Width - 122, 42), Size = new Size(110, 24), Text = "提取全部附件" };

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(106, 22), Text = "一键收取全部" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 116, f.Y + 1), Size = new Size(88, 22), Text = "删除已读" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        // ------------------------------------------------------------------
        // 6. Guild Management (行会管理) & Group/Friend Social (组队好友)
        // ------------------------------------------------------------------

        private static void BuildGuildDialogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 530),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "行会管理 · 沙巴克荣耀 (Lv.5)", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("行会总览", "成员列表", "行会仓库", "外交宣战", "沙城领地");
            tabs.SelectedIndex = 1;

            // Guild summary banner
            var sum = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 33), Size = new Size(c.Width - 8, 76) };
            Label(sum, "沙巴克荣耀   ·   会长：战神无双", 12, 8, Color.FromArgb(255, 228, 138), size: 9, width: 280, bold: true);
            Label(sum, "在线 24 / 86 人", sum.Size.Width - 120, 9, Color.FromArgb(132, 232, 148), size: 8, width: 108, right: true, bold: true);
            Label(sum, "行会公告：今晚 20:00 全员沙巴克皇宫集合，行会仓库已补充强效太阳水！", 12, 30, Color.FromArgb(224, 220, 208), size: 7, width: sum.Size.Width - 24);
            _ = new MirSkinProgressBar { Parent = sum, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Gold, Location = new Point(12, 54), Size = new Size(256, 10), Ratio = 0.78f };
            _ = new MirStatBadge { Parent = sum, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(sum.Size.Width - 160, 48), Size = new Size(148, 20), Text = "8,450,000" };

            // Member roster table
            int ty = c.Y + 117;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, ty), Size = new Size(c.Width - 8, 22), Text = "成员名称          封号职位        职业等级       状态" };
            int listH = 266;
            var mBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, ty + 26), Size = new Size(c.Width - 22, listH) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.Right - 16, ty + 26), Size = new Size(12, listH), Maximum = 30, Value = 0 };

            (string Name, string Rank, string Cls, string State, bool On, bool Sel)[] members =
            {
                ("战神无双", "沙城城主", "战士 Lv.42", "● 在线", true, true),
                ("青云道长", "副会长", "道士 Lv.39", "● 在线", true, false),
                ("冰霜法神", "护法长老", "法师 Lv.38", "● 在线", true, false),
                ("铁血狂刀", "先锋队长", "战士 Lv.36", "● 在线", true, false),
                ("暗影刺客", "精英成员", "刺客 Lv.34", "● 在线", true, false),
                ("灵韵弓手", "正式成员", "弓手 Lv.31", "○ 2小时前", false, false),
                ("沧海一粟", "正式成员", "道士 Lv.29", "○ 昨天", false, false),
            };
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                var row = new HighlightCard { Parent = mBox, Theme = T, Selected = m.Sel, Location = new Point(6, 6 + i * 36), Size = new Size(mBox.Size.Width - 12, 33) };
                Label(row, m.Name, 8, 7, m.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240), size: 8, width: 108, bold: m.Sel);
                Label(row, m.Rank, 118, 7, Color.FromArgb(224, 198, 146), size: 8, width: 88);
                Label(row, m.Cls, 212, 7, Color.FromArgb(192, 202, 218), size: 8, width: 96);
                Label(row, m.State, row.Size.Width - 90, 7, m.On ? Color.FromArgb(128, 232, 146) : Color.FromArgb(148, 152, 162), size: 8, width: 82, right: true);
            }

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(88, 22), Text = "招收成员" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 98, f.Y + 1), Size = new Size(88, 22), Text = "编辑公告" };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 192, f.Y + 1), Size = new Size(88, 22), Text = "发起行会战" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        private static void BuildSocialDialogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 530),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "社交中心 · 组队与好友", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            // Top Half: Active Party Roster with Live HP Bars
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 22), Text = "当前队伍 (3 / 11)  ·  队长：战神无双" };
            var partyBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 30), Size = new Size(c.Width - 8, 156) };

            (string Name, string Meta, float Hp, float Mp, bool Leader)[] party =
            {
                ("★ 战神无双", "Lv.42 战士 · 比奇省", 0.90f, 0.82f, true),
                ("  青云道长", "Lv.39 道士 · 比奇省", 0.76f, 0.64f, false),
                ("  冰霜法神", "Lv.38 法师 · 沃玛森林", 0.52f, 0.91f, false),
            };
            for (int i = 0; i < party.Length; i++)
            {
                var p = party[i];
                var row = new HighlightCard { Parent = partyBox, Theme = T, Selected = p.Leader, Location = new Point(6, 6 + i * 40), Size = new Size(partyBox.Size.Width - 12, 36) };
                Label(row, p.Name, 8, 3, p.Leader ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240), size: 8, width: 130, bold: p.Leader);
                Label(row, p.Meta, 8, 19, Color.FromArgb(174, 180, 192), size: 7, width: 170);
                _ = new MirSkinProgressBar { Parent = row, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp, Location = new Point(186, 8), Size = new Size(168, 9), Ratio = p.Hp };
                _ = new MirSkinProgressBar { Parent = row, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Mp, Location = new Point(186, 21), Size = new Size(168, 8), Ratio = p.Mp };
                _ = new MirSkinButton { Parent = row, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(row.Size.Width - 58, 9), Size = new Size(50, 18), Text = p.Leader ? "队长" : "私聊" };
            }
            _ = new MirSkinCheckBox { Parent = partyBox, Theme = T, Location = new Point(10, 131), Size = new Size(150, 18), Text = "允许自由组队", Checked = true };
            _ = new MirSkinCheckBox { Parent = partyBox, Theme = T, Location = new Point(176, 131), Size = new Size(160, 18), Text = "经验与掉落队长分配", Checked = false };

            // Bottom Half: Friends & Blacklist
            int fy = c.Y + 194;
            var fTabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, fy), Size = new Size(c.Width - 8, 22) };
            fTabs.SetTabs("好友列表 (4/12)", "师徒情缘", "黑名单 (1)");
            fTabs.SelectedIndex = 0;

            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(c.X + 4, fy + 28), Size = new Size(c.Width - 96, 24), Placeholder = "输入玩家名称添加好友或邀请组队..." };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(c.Right - 88, fy + 28), Size = new Size(84, 24), Text = "+ 添加" };

            var frBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, fy + 58), Size = new Size(c.Width - 22, 162) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.Right - 16, fy + 58), Size = new Size(12, 162), Maximum = 10, Value = 0 };

            (string Name, string Note, bool On, bool Sel)[] friends =
            {
                ("铁血狂刀", "战士 Lv.36 · 盟重省土城", true, true),
                ("青云道长", "道士 Lv.39 · 当前同队", true, false),
                ("冰霜法神", "法师 Lv.38 · 沃玛森林", true, false),
                ("暗影刺客", "刺客 Lv.34 · 离线 (3小时前)", false, false),
            };
            for (int i = 0; i < friends.Length; i++)
            {
                var fr = friends[i];
                var row = new HighlightCard { Parent = frBox, Theme = T, Selected = fr.Sel, Location = new Point(6, 6 + i * 37), Size = new Size(frBox.Size.Width - 12, 34) };
                Label(row, (fr.On ? "● " : "○ ") + fr.Name, 8, 7, fr.On ? Color.FromArgb(148, 232, 164) : Color.FromArgb(152, 156, 166), size: 8, width: 120, bold: fr.On);
                Label(row, fr.Note, 128, 8, Color.FromArgb(196, 200, 210), size: 7, width: 170);
                _ = new MirSkinButton { Parent = row, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(row.Size.Width - 96, 8), Size = new Size(42, 18), Text = "组队" };
                _ = new MirSkinButton { Parent = row, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(row.Size.Width - 50, 8), Size = new Size(42, 18), Text = "私聊" };
            }

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(96, 22), Text = "邀请组队" };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 106, f.Y + 1), Size = new Size(96, 22), Text = "退出队伍" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        // ------------------------------------------------------------------
        // 7. Personal Storage (个人仓库) & TrustMerchant Market (寄售拍卖行)
        // ------------------------------------------------------------------

        private static void BuildStorageDialogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 530),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "比奇仓库保管员 · 个人仓库", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("仓库一页 (1-40)", "仓库二页 (41-80)", "贵重珍品 (81-120)");
            tabs.SelectedIndex = 0;

            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 33), Size = new Size(268, 24), Placeholder = "快速检索仓库物品..." };
            _ = new MirSkinCheckBox { Parent = win, Theme = T, Location = new Point(c.X + 280, c.Y + 36), Size = new Size(160, 18), Text = "仓库密码锁已启用", Checked = true };

            int gridY = c.Y + 63;
            int gridH = 228;
            var gridBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, gridY), Size = new Size(c.Width - 8, gridH) };
            int cellW = 44, cellH = 40;
            int sx = (gridBox.Size.Width - 8 * cellW) / 2 + 3;
            int sy = (gridH - 5 * cellH) / 2 + 3;
            ItemType[] items =
            {
                ItemType.Weapon, ItemType.Weapon, ItemType.Armour, ItemType.Helmet, ItemType.Necklace, ItemType.Ring, ItemType.Ring, ItemType.Bracelet,
                ItemType.Ore, ItemType.Ore, ItemType.Ore, ItemType.Gem, ItemType.Gem, ItemType.Book, ItemType.Book, ItemType.Scroll,
                ItemType.Potion, ItemType.Potion, ItemType.Stone, ItemType.Belt, ItemType.Boots,
            };
            for (int r = 0; r < 5; r++)
            for (int col = 0; col < 8; col++)
            {
                int idx = r * 8 + col;
                _ = new MirItemSlot
                {
                    Parent = gridBox, Theme = T, Location = new Point(sx + col * cellW, sy + r * cellH),
                    ItemImageIndex = idx < items.Length ? FindItemImage(items[idx], idx % 4) : -1,
                    Count = idx is 8 or 9 or 10 or 16 or 17 ? 20 : 1,
                    Selected = (idx == 0), ForceHoverPreview = (idx == 11),
                };
            }

            // Gold Vault Box
            int vy = gridY + gridH + 10;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, vy), Size = new Size(c.Width - 8, 22), Text = "仓库金库 · 安全存取" };
            var vault = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, vy + 26), Size = new Size(c.Width - 8, 84) };
            Label(vault, "已存金币：", 12, 12, Color.FromArgb(204, 200, 190), size: 8, width: 70);
            _ = new MirStatBadge { Parent = vault, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(84, 9), Size = new Size(164, 22), Text = "12,500,000" };
            Label(vault, "容量：21 / 120 格", vault.Size.Width - 134, 12, Color.FromArgb(182, 208, 228), size: 8, width: 124, right: true);

            _ = new MirSkinInput { Parent = vault, Theme = T, Location = new Point(12, 44), Size = new Size(194, 24), Text = "500000" };
            _ = new MirSkinButton { Parent = vault, Theme = T, Location = new Point(214, 44), Size = new Size(106, 24), Text = "存入金币" };
            _ = new MirSkinButton { Parent = vault, Theme = T, Location = new Point(328, 44), Size = new Size(106, 24), Text = "取出金币" };

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(92, 22), Text = "一键整理" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 102, f.Y + 1), Size = new Size(92, 22), Text = "修改密码" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        private static void BuildMarketDialogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 530),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "玛法寄售行 · 全服拍卖", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("全服竞拍", "我的寄售 (2)", "领取货款");
            tabs.SelectedIndex = 0;

            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 33), Size = new Size(228, 24), Placeholder = "搜索极品装备、技能书、矿石..." };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 238, c.Y + 35), Size = new Size(58, 20), Text = "武器 ▾" };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 300, c.Y + 35), Size = new Size(68, 20), Text = "价格升序" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(c.Right - 72, c.Y + 33), Size = new Size(68, 24), Text = "搜 索" };

            int ly = c.Y + 63;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, ly), Size = new Size(c.Width - 8, 22), Text = "物品名称                  卖家             一口价" };
            int listH = 266;
            var listBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, ly + 26), Size = new Size(c.Width - 22, listH) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(c.Right - 16, ly + 26), Size = new Size(12, listH), Maximum = 40, Value = 0 };

            (string Name, string Attr, string Seller, string Price, ItemType Type, int Skip, bool Sel)[] rows =
            {
                ("裁决之杖 +7", "攻击 0-37 · 幸运 +3", "铁血狂刀", "1,850,000", ItemType.Weapon, 2, true),
                ("骨玉权杖 +4", "魔法 2-10 · 持久 18/18", "冰霜法神", "680,000", ItemType.Weapon, 0, false),
                ("天魔神甲", "防御 5-12 · 攻击 1-2", "沙巴克城主", "2,400,000", ItemType.Armour, 1, false),
                ("麻痹戒指", "攻击 0-1 · 麻痹特效", "隐世高人", "9,999,000", ItemType.Ring, 0, false),
                ("烈火剑法秘籍", "战士 35 级高级技能书", "比奇书商", "320,000", ItemType.Book, 0, false),
                ("黑铁矿石 x10", "纯度 18 · 强化必备", "矿洞老矿工", "45,000", ItemType.Ore, 0, false),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                var card = new HighlightCard { Parent = listBox, Theme = T, Selected = r.Sel, Location = new Point(6, 6 + i * 42), Size = new Size(listBox.Size.Width - 12, 39) };
                _ = new MirItemSlot { Parent = card, Theme = T, Location = new Point(4, 2), Size = new Size(36, 34), ItemImageIndex = FindItemImage(r.Type, r.Skip) };
                Label(card, r.Name, 46, 3, r.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240), size: 8, width: 136, bold: true);
                Label(card, r.Attr, 46, 21, Color.FromArgb(164, 174, 188), size: 7, width: 158);
                Label(card, r.Seller, 206, 10, Color.FromArgb(198, 202, 212), size: 8, width: 92);
                Label(card, r.Price, card.Size.Width - 102, 10, Color.FromArgb(255, 222, 112), size: 8, width: 94, right: true, bold: true);
            }

            // Pagination + Gold
            int py = ly + 26 + listH + 10;
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 4, py + 2), Size = new Size(56, 20), Text = "◀ 上页" };
            Label(win, "第 1 / 12 页 (共 72 件在售)", c.X + 66, py + 2, Color.FromArgb(204, 204, 212), size: 8, width: 162, center: true);
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 232, py + 2), Size = new Size(56, 20), Text = "下页 ▶" };
            _ = new MirStatBadge { Parent = win, Theme = T, Kind = MirStatBadgeKind.Gold, Location = new Point(c.Right - 154, py + 1), Size = new Size(150, 22), Text = "1,284,500" };

            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(112, 22), Text = "立即购买" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 122, f.Y + 1), Size = new Size(102, 22), Text = "我要寄售" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        // ------------------------------------------------------------------
        // 8. BigMap & Cross-Map Nav (大地图) + Options & Keybinds (系统设置)
        // ------------------------------------------------------------------

        private static void BuildBigMapBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 520),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "玛法大地图 · 比奇省 (跨图自动寻路)", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("当前地图", "玛法全图总览", "传送点目录", "世界首领");
            tabs.SelectedIndex = 0;

            int topY = c.Y + 33;
            int mapW = 266;
            int bodyH = c.Height - 40;

            // Left: Map Viewport with stylized terrain, cities, portals, and Dijkstra route
            var mapPanel = new StyledCanvasPanel
            {
                Parent = win, Theme = T, Location = new Point(c.X + 4, topY), Size = new Size(mapW, bodyH - 42),
                Painter = r =>
                {
                    var inner = new Rectangle(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
                    DXManager.FillRect(inner, Color.FromArgb(245, 24, 30, 22));
                    // River & terrain patches
                    DXManager.FillRect(new Rectangle(inner.X, inner.Y + 210, inner.Width, 34), Color.FromArgb(180, 24, 52, 74));
                    DXManager.FillRect(new Rectangle(inner.X + 18, inner.Y + 20, 96, 86), Color.FromArgb(145, 36, 48, 30));
                    // Bichon City walls
                    DXManager.StrokeRect(new Rectangle(inner.X + 86, inner.Y + 92, 92, 88), Color.FromArgb(220, 152, 128, 78), 2);
                    // Cross-map Dijkstra route line
                    for (int k = 0; k < 12; k++)
                        DXManager.FillRect(new Rectangle(inner.X + 126 - k * 7, inner.Y + 132 - k * 8, 5, 5), Color.FromArgb(240, 255, 214, 82));
                    // Markers
                    DXManager.FillRect(new Rectangle(inner.X + 124, inner.Y + 130, 7, 7), Color.White);
                    DXManager.FillRect(new Rectangle(inner.X + 42, inner.Y + 36, 8, 8), Color.FromArgb(255, 118, 220, 255));
                    DXManager.FillRect(new Rectangle(inner.X + 150, inner.Y + 114, 6, 6), Color.FromArgb(255, 92, 232, 118));
                    DXManager.FillRect(new Rectangle(inner.X + 204, inner.Y + 178, 7, 7), Color.FromArgb(255, 242, 84, 72));
                },
            };
            Label(mapPanel, "沃玛森林传送门", 18, 18, Color.FromArgb(148, 226, 255), size: 7, width: 100);
            Label(mapPanel, "比奇主城 (332,268)", 88, 186, Color.FromArgb(255, 228, 146), size: 7, width: 118, bold: true);
            Label(mapPanel, "◆尸王殿入口", 160, 160, Color.FromArgb(255, 138, 118), size: 7, width: 88);

            // Coordinate quick-go bar under map
            int cy = topY + bodyH - 34;
            Label(win, "坐标:", c.X + 6, cy + 4, Color.FromArgb(204, 200, 190), size: 8, width: 38);
            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(c.X + 46, cy), Size = new Size(56, 24), Text = "332" };
            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(c.X + 108, cy), Size = new Size(56, 24), Text = "268" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(c.X + 170, cy), Size = new Size(100, 24), Text = "定点寻路" };

            // Right: Searchable Directory
            int rx = c.X + mapW + 12;
            int rw = c.Right - rx - 4;
            _ = new MirSkinInput { Parent = win, Theme = T, Location = new Point(rx, topY), Size = new Size(rw, 24), Placeholder = "搜索 NPC / 传送 / 怪物" };
            var dirBox = new MirInsetBox { Parent = win, Theme = T, Location = new Point(rx, topY + 30), Size = new Size(rw - 14, bodyH - 72) };
            _ = new MirSkinScrollBar { Parent = win, Theme = T, Location = new Point(rx + rw - 12, topY + 30), Size = new Size(12, bodyH - 72), Maximum = 14, Value = 0 };

            string[] pois = { "▶ 沃玛森林入口", "  比奇城主府", "  铁匠铺老板", "  药店掌柜", "  仓库保管员", "  毒蛇山谷传送", "  兽人古墓一层", "  比奇矿区入口" };
            for (int i = 0; i < pois.Length; i++)
                Label(dirBox, pois[i], 8, 8 + i * 28, i == 0 ? Color.FromArgb(255, 228, 134) : Color.FromArgb(222, 220, 212), size: 8, width: dirBox.Size.Width - 16, bold: i == 0);

            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Hero, Location = new Point(rx, topY + bodyH - 36), Size = new Size(rw, 33), Text = "开始跨图寻路" };

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(110, 22), Text = "世界地图总览" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 120, f.Y + 1), Size = new Size(92, 22), Text = "定位自己" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
        }

        private static void BuildOptionDialogBlueprint(MirControl parent, int x0, int y0)
        {
            const UiThemeKind T = UiThemeKind.OrnateBronze;
            var win = new MirWindowFrame
            {
                Parent = parent, Location = new Point(x0, y0), Size = new Size(486, 520),
                Theme = T, FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "系统设置 · 画面 / 音效 / 快捷键", ShowCloseButton = true, Movable = false,
            };
            var c = win.ContentBounds;
            var f = win.FooterBounds;

            var tabs = new MirSkinTabBar { Parent = win, Theme = T, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 23) };
            tabs.SetTabs("基础设置", "画面与音效", "战斗辅助", "快捷键位");
            tabs.SelectedIndex = 0;

            int y = c.Y + 34;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 22), Text = "语言与画面渲染 (macOS 2x Retina)" };
            var g1 = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, y + 26), Size = new Size(c.Width - 8, 86) };
            Label(g1, "实时界面语言：", 12, 12, Color.FromArgb(228, 224, 212), size: 8, width: 100);
            _ = new MirSkinButton { Parent = g1, Theme = T, Location = new Point(114, 9), Size = new Size(86, 22), Text = "简体中文", Selected = true };
            _ = new MirSkinButton { Parent = g1, Theme = T, Location = new Point(208, 9), Size = new Size(86, 22), Text = "English" };
            _ = new MirSkinCheckBox { Parent = g1, Theme = T, Location = new Point(12, 42), Size = new Size(190, 18), Text = "2x Retina 高清图集与文字", Checked = true };
            _ = new MirSkinCheckBox { Parent = g1, Theme = T, Location = new Point(220, 42), Size = new Size(196, 18), Text = "显示场景人物/怪物头顶名", Checked = true };
            _ = new MirSkinCheckBox { Parent = g1, Theme = T, Location = new Point(12, 62), Size = new Size(190, 18), Text = "始终显示地面掉落物品名", Checked = true };
            _ = new MirSkinCheckBox { Parent = g1, Theme = T, Location = new Point(220, 62), Size = new Size(196, 18), Text = "开启技能光效与昼夜光照", Checked = true };

            y += 120;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 22), Text = "Opus 音频音量" };
            var g2 = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, y + 26), Size = new Size(c.Width - 8, 66) };
            Label(g2, "背景音乐", 12, 11, Color.FromArgb(220, 216, 206), size: 8, width: 68);
            _ = new MirSkinProgressBar { Parent = g2, Theme = T, Tone = MirProgressTone.Gold, Location = new Point(84, 11), Size = new Size(256, 16), Ratio = 0.65f, LabelText = "65%" };
            _ = new MirSkinCheckBox { Parent = g2, Theme = T, Location = new Point(352, 10), Size = new Size(84, 18), Text = "静音", Checked = false };
            Label(g2, "技能音效", 12, 38, Color.FromArgb(220, 216, 206), size: 8, width: 68);
            _ = new MirSkinProgressBar { Parent = g2, Theme = T, Tone = MirProgressTone.Mp, Location = new Point(84, 38), Size = new Size(256, 16), Ratio = 0.85f, LabelText = "85%" };
            _ = new MirSkinCheckBox { Parent = g2, Theme = T, Location = new Point(352, 37), Size = new Size(84, 18), Text = "静音", Checked = false };

            y += 100;
            _ = new MirSectionHeader { Parent = win, Theme = T, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 22), Text = "常用快捷键总览" };
            var g3 = new MirInsetBox { Parent = win, Theme = T, Location = new Point(c.X + 4, y + 26), Size = new Size(c.Width - 8, 126) };
            (string Action, string Key)[] binds =
            {
                ("打开随身背包", "F9"), ("打开角色属性", "F10"),
                ("打开武学技能", "F11"), ("打开任务日志", "J"),
                ("打开世界大地图", "B"), ("切换迷你地图", "M"),
                ("附近目标锁定", "Tab"), ("快捷拾取物品", "Space"),
            };
            for (int i = 0; i < binds.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                int bx = 12 + col * 220;
                int by = 10 + row * 28;
                Label(g3, binds[i].Action, bx, by + 2, Color.FromArgb(222, 218, 208), size: 8, width: 120);
                _ = new MirSkinButton { Parent = g3, Theme = T, Variant = MirButtonVariant.Slim, Location = new Point(bx + 126, by), Size = new Size(68, 20), Text = binds[i].Key };
            }

            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(92, 22), Text = "恢复默认" };
            _ = new MirSkinButton { Parent = win, Theme = T, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 102, f.Y + 1), Size = new Size(92, 22), Text = "切换角色" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 178, f.Y + 1), Size = new Size(88, 22), Text = "保存设置" };
            _ = new MirSkinButton { Parent = win, Theme = T, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = "关 闭" };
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

            var qCard1 = new HighlightCard { Parent = qPanel, Theme = T, Selected = true, Location = new Point(8, 32), Size = new Size(200, 48) };
            Label(qCard1, "★ 沃玛教主的威胁", 6, 4, Color.FromArgb(255, 228, 134), size: 8, width: 134, bold: true);
            Label(qCard1, "寻路▸", qCard1.Size.Width - 44, 5, Color.FromArgb(124, 228, 255), size: 7, width: 38, right: true, bold: true);
            Label(qCard1, "击杀沃玛护卫 7/10", 6, 21, Color.FromArgb(206, 210, 218), size: 7, width: 120);
            _ = new MirSkinProgressBar { Parent = qCard1, Theme = T, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Xp, Location = new Point(6, 37), Size = new Size(qCard1.Size.Width - 12, 6), Ratio = 0.70f };

            var qCard2 = new HighlightCard { Parent = qPanel, Theme = T, Selected = false, Location = new Point(8, 84), Size = new Size(200, 30) };
            Label(qCard2, "✓ 收集黑铁矿石  (可交付)", 6, 6, Color.FromArgb(136, 232, 152), size: 7, width: qCard2.Size.Width - 12);

            var qCard3 = new HighlightCard { Parent = qPanel, Theme = T, Selected = false, Location = new Point(8, 118), Size = new Size(200, 26) };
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
            _ = new SpriteBox { Parent = mainPad, Location = new Point(3, 3), Size = new Size(56, 50), Library = Libraries.MagIcon, Index = 50, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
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
                _ = new SpriteBox { Parent = sPad, Location = new Point(2, 2), Size = new Size(40, 36), Library = Libraries.MagIcon, Index = ninePads[i].Icon, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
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
                var row = new HighlightCard { Parent = poolBox, Theme = T, Selected = sk.Sel, Location = new Point(6, 6 + i * 44), Size = new Size(poolBox.Size.Width - 12, 40) };
                var ic = new MirItemSlot { Parent = row, Theme = T, Location = new Point(4, 3), Size = new Size(36, 34) };
                _ = new SpriteBox { Parent = ic, Location = new Point(2, 2), Size = new Size(32, 30), Library = Libraries.MagIcon, Index = sk.Icon, ScaleToFit = true, AllowUpscale = true, Pad = 1f };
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
            _ = new SpriteBox { Parent = primSlot, Location = new Point(3, 3), Size = new Size(58, 52), Library = Libraries.MagIcon, Index = 50, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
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
                _ = new SpriteBox { Parent = slot, Location = new Point(2, 2), Size = new Size(44, 38), Library = Libraries.MagIcon, Index = w.Icon, ScaleToFit = true, AllowUpscale = true, Pad = 2f };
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
            _ = new SpriteBox { Parent = skTip, Library = Libraries.MagIcon, Index = 25, ScaleToFit = true, AllowUpscale = true, Pad = 2f, DrawInsetBg = true, Location = new Point(12, 12), Size = new Size(40, 40) };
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
                var cell = new HighlightCard { Parent = sGrid, Theme = T, Selected = (i == 0), Location = new Point(8 + col * (cw + 8), 8 + row * 92), Size = new Size(cw, 84) };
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
