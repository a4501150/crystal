using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirUi;
using C = ClientPackets;
using Font = System.Drawing.Font;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// Target head frame docked top-center (<c>272x134</c> <see cref="MirWindowFrame"/> matching
    /// <c>component-uikit-hud-chat</c> 1:1): crest slot, target name/meta, glossy HP bar, poison
    /// dots, and working Lock / Drops / Switch buttons.
    /// </summary>
    public sealed class TargetPortraitDialog : MirWindowFrame
    {
        private const int PanelWidth = 272;
        private const int PanelHeight = 134;

        private readonly TargetSelectorDialog _selector;
        private readonly MirItemSlot _crestSlot;
        private readonly MirSpriteBox _crestIcon;
        private readonly MirLabel _nameLabel;
        private readonly MirLabel _subLabel;
        private readonly MirSkinProgressBar _hpBar;
        private readonly MirSkinButton _lockBtn;
        private readonly MirSkinButton _dropBtn;
        private readonly MirSkinButton _switchBtn;

        private long _nextUpdateTime;
        private bool _previewMode;
        private uint _currentTargetId;

        public TargetPortraitDialog(TargetSelectorDialog selector)
        {
            _selector = selector;

            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Movable = true;
            Sort = false;
            Title = UiKit.L("当前目标 · 目标头像框", "Current Target");
            Size = new Size(PanelWidth, PanelHeight);
            Location = new Point((Settings.ScreenWidth - PanelWidth) / 2, 6);
            CloseClicked += (o, e) =>
            {
                MapObject.TargetObject = null;
                Visible = false;
            };

            var tpc = ContentBounds;

            _crestSlot = new MirItemSlot
            {
                Parent = this,
                Location = new Point(tpc.X + 6, tpc.Y + 6),
                Size = new Size(48, 48),
                Selected = true,
                NotControl = true,
            };
            _crestIcon = new MirSpriteBox
            {
                Parent = _crestSlot,
                Location = new Point(4, 4),
                Size = new Size(40, 40),
                Library = Libraries.MagIcon,
                Index = 50,
                ScaleToFit = true,
            };

            _nameLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(tpc.X + 62, tpc.Y + 4),
                Size = new Size(tpc.Width - 68, 18),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 168, 102),
                OutLine = true,
                NotControl = true,
            };

            _subLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(tpc.X + 62, tpc.Y + 22),
                Size = new Size(tpc.Width - 68, 16),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F),
                ForeColour = Color.FromArgb(192, 194, 204),
                OutLine = true,
                NotControl = true,
            };

            _hpBar = new MirSkinProgressBar
            {
                Parent = this,
                Style = MirProgressStyle.Standard,
                Tone = MirProgressTone.Hp,
                Location = new Point(tpc.X + 62, tpc.Y + 40),
                Size = new Size(tpc.Width - 68, 16),
                Ratio = 1f,
                LabelText = "HP 100%",
            };

            _lockBtn = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(tpc.X + 6, tpc.Y + 62),
                Size = new Size(74, 18),
                Text = UiKit.L("锁定目标", "Lock"),
            };
            _lockBtn.Click += (o, e) =>
            {
                if (_selector == null || _currentTargetId == 0) return;
                _selector.SelectTarget(_currentTargetId);
                _selector.ToggleLock();
                RefreshButtons();
            };

            _dropBtn = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(tpc.X + 86, tpc.Y + 62),
                Size = new Size(74, 18),
                Text = UiKit.L("查看掉落", "Drops"),
            };
            _dropBtn.Click += (o, e) =>
            {
                var ob = ResolveTarget();
                if (ob == null) return;
                if (ob.Race == ObjectType.Player || ob.Race == ObjectType.Hero)
                {
                    Network.Enqueue(new C.Inspect { ObjectID = ob.ObjectID });
                }
                else
                {
                    GameScene.Scene?.ChatDialog?.ReceiveChat(
                        UiKit.L($"[目标信息] {ob.Name} · 生命 {ob.PercentHealth}% · 距离 {DistanceTo(ob)}m",
                                $"[Target] {ob.Name} · HP {ob.PercentHealth}% · Dist {DistanceTo(ob)}m"),
                        ChatType.Hint);
                }
            };

            _switchBtn = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(tpc.X + 166, tpc.Y + 62),
                Size = new Size(tpc.Width - 172, 18),
                Text = UiKit.L("切换目标", "Switch"),
            };
            _switchBtn.Click += (o, e) => _selector?.CycleNextTarget();
        }

        public void ApplyPreviewData(string title, string name, string sub, float hpRatio, string hpText, bool locked = true, int crestIconIndex = 50)
        {
            _previewMode = true;
            Title = title;
            _nameLabel.Text = name;
            _nameLabel.ForeColour = Color.FromArgb(255, 168, 102);
            _subLabel.Text = sub;
            _hpBar.Ratio = hpRatio;
            _hpBar.LabelText = hpText;
            _crestIcon.Index = crestIconIndex;
            _lockBtn.Active = locked;
            _lockBtn.Text = locked ? UiKit.L("★ 已锁定", "★ Locked") : UiKit.L("锁定目标", "Lock");
            Visible = true;
        }

        private MapObject ResolveTarget()
        {
            MapObject ob = MapObject.TargetObject;
            if (ob == null && _selector?.SelectedTargetId != 0 &&
                MapControl.Objects.TryGetValue(_selector.SelectedTargetId, out MapObject sel) && !sel.Dead)
                ob = sel;
            return ob;
        }

        private static int DistanceTo(MapObject ob)
        {
            if (ob == null || MapObject.User == null) return 0;
            return Functions.MaxDistance(MapObject.User.CurrentLocation, ob.CurrentLocation);
        }

        private void RefreshButtons()
        {
            bool locked = _selector != null && _selector.IsLocked && _selector.LockedTargetId == _currentTargetId;
            _lockBtn.Active = locked;
            _lockBtn.Text = locked ? UiKit.L("★ 已锁定", "★ Locked") : UiKit.L("锁定目标", "Lock");
        }

        public void Tick()
        {
            if (_previewMode) return;
            if (CMain.Time < _nextUpdateTime)
                return;
            _nextUpdateTime = CMain.Time + 200;

            MapObject ob = ResolveTarget();
            if (ob == null || ob == MapObject.User)
            {
                _currentTargetId = 0;
                Visible = false;
                return;
            }

            _currentTargetId = ob.ObjectID;
            bool isPlayer = ob.Race == ObjectType.Player || ob.Race == ObjectType.Hero;
            Title = isPlayer
                ? UiKit.L("当前目标 · 玩家头像框", "Target · Player")
                : UiKit.L("当前目标 · 目标头像框", "Target · Monster");

            _nameLabel.Text = isPlayer ? ob.Name : TruncateName(ob.Name, 16);
            _nameLabel.ForeColour = ob.NameColour != Color.Empty && ob.NameColour.A > 0
                ? ob.NameColour
                : (isPlayer ? Color.FromArgb(150, 200, 255) : Color.FromArgb(255, 168, 102));

            int dist = DistanceTo(ob);
            string victim = "-";
            if (ob.CombatTargetID != 0 && MapControl.Objects.TryGetValue(ob.CombatTargetID, out MapObject victimOb) && victimOb != null)
                victim = victimOb == MapObject.User ? UiKit.L("你", "You") : TruncateName(victimOb.Name, 8);

            _subLabel.Text = isPlayer
                ? UiKit.L($"玩家 · 距离 {dist}m · 目标:{victim}", $"Player · {dist}m · Tgt:{victim}")
                : UiKit.L($"怪物 · 距离 {dist}m · 仇恨:{victim}", $"Mob · {dist}m · Aggro:{victim}");

            _dropBtn.Text = isPlayer ? UiKit.L("查看装备", "Inspect") : UiKit.L("查看掉落", "Drops");

            int hpPct = Math.Clamp((int)ob.PercentHealth, 0, 100);
            _hpBar.Ratio = hpPct / 100f;
            _hpBar.LabelText = $"HP {hpPct}%";

            RefreshButtons();
            Visible = true;
        }

        private static string TruncateName(string name, int maxChars)
        {
            if (string.IsNullOrEmpty(name) || name.Length <= maxChars)
                return name ?? string.Empty;
            return name.Substring(0, maxChars - 1) + "…";
        }
    }
}
