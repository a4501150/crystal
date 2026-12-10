using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirObjects;
using Client.MirScenes.Dialogs;
using Font = System.Drawing.Font;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// Mir2-style target head frame docked top-center: shows the current target's
    /// name, HP/MP bars, poison status dots, its last known victim (目标的目标) and,
    /// for owned mobs, the owner name (归属). Follows the engaged attack target and
    /// falls back to the panel selection when nothing is being attacked.
    /// </summary>
    public sealed class TargetPortraitDialog : MirControl
    {
        private const int PanelWidth = 232;
        private const int HeaderHeight = 18;
        private const int PanelHeight = 64;

        private readonly MirLabel _nameLabel;
        private readonly MirLabel _subLabel;
        private readonly TargetSelectorDialog _selector;

        private long _nextUpdateTime;

        private static bool IsChinese() =>
            string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);

        public TargetPortraitDialog(TargetSelectorDialog selector)
        {
            _selector = selector;

            Size = new Size(PanelWidth, PanelHeight);
            Location = new Point((Settings.ScreenWidth - PanelWidth) / 2, 2);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Sort = false;
            NotControl = true;

            _nameLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(8, 2),
                Size = new Size(PanelWidth - 16, HeaderHeight),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = Color.FromArgb(240, 224, 176),
                BackColour = Color.Transparent,
                OutLine = true,
                NotControl = true,
                Visible = true,
            };

            _subLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(8, PanelHeight - 18),
                Size = new Size(PanelWidth - 16, 16),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(168, 172, 184),
                BackColour = Color.Transparent,
                OutLine = true,
                NotControl = true,
                Visible = true,
            };
        }

        public void Tick()
        {
            if (CMain.Time < _nextUpdateTime)
                return;
            _nextUpdateTime = CMain.Time + 200;

            MapObject ob = MapObject.TargetObject;
            if (ob == null && _selector?.SelectedTargetId != 0 &&
                MapControl.Objects.TryGetValue(_selector.SelectedTargetId, out MapObject sel) && !sel.Dead)
                ob = sel;

            if (ob == null || ob == MapObject.User)
            {
                Visible = false;
                return;
            }

            bool zh = IsChinese();

            bool isPlayer = ob.Race == ObjectType.Player || ob.Race == ObjectType.Hero;
            _nameLabel.Text = isPlayer ? ob.Name : TruncateName(ob.Name, 14);
            _nameLabel.ForeColour = isPlayer
                ? Color.FromArgb(150, 200, 255)
                : Color.FromArgb(255, 216, 132);

            // Sub line: last known victim (目标的目标) + ownership (归属).
            string victim = "-";
            if (ob.CombatTargetID != 0 && MapControl.Objects.TryGetValue(ob.CombatTargetID, out MapObject victimOb) && victimOb != null)
                victim = victimOb == MapObject.User
                    ? (zh ? "你" : "You")
                    : TruncateName(victimOb.Name, 8);

            string owner = null;
            if (!isPlayer)
            {
                string name = ob.Name ?? string.Empty;
                int open = name.LastIndexOf('(');
                if (open >= 0 && name.EndsWith(")"))
                    owner = name.Substring(open + 1, name.Length - open - 2);
            }

            string ownerPart = owner != null
                ? (zh ? $"归属: {TruncateName(owner, 8)}" : $"Owner: {TruncateName(owner, 8)}")
                : (isPlayer ? string.Empty : (zh ? "野生" : "Wild"));
            string victimPart = zh ? $"目标的目标: {victim}" : $"Target-of-target: {victim}";
            _subLabel.Text = ownerPart.Length > 0 ? $"{ownerPart} · {victimPart}" : victimPart;

            Visible = true;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;

            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;

            // Obsidian backdrop + Smoked-Gold border (matches the other panels).
            DXManager.FillRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(204, 13, 15, 21));
            DXManager.StrokeRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(220, 166, 132, 68), 1);

            MapObject ob = MapObject.TargetObject;
            if (ob == null && _selector?.SelectedTargetId != 0 &&
                MapControl.Objects.TryGetValue(_selector.SelectedTargetId, out MapObject sel) && !sel.Dead)
                ob = sel;
            if (ob == null) return;

            bool isPlayer = ob.Race == ObjectType.Player || ob.Race == ObjectType.Hero;
            int barX = x + 8;
            int barW = Size.Width - 16;
            int barY = y + HeaderHeight + 2;

            // HP bar (red) with percent readout.
            int hpPct = ob.PercentHealth;
            DXManager.FillRect(new Rectangle(barX, barY, barW, 10), Color.FromArgb(200, 40, 16, 16));
            int hpW = Math.Clamp(barW * hpPct / 100, 0, barW);
            if (hpW > 0)
                DXManager.FillRect(new Rectangle(barX, barY, hpW, 10), Color.FromArgb(235, 206, 62, 54));
            DXManager.StrokeRect(new Rectangle(barX, barY, barW, 10), Color.FromArgb(190, 120, 96, 60), 1);

            // MP bar (blue) — only shown for targets that expose client-side MP
            // (the local hero); other players' MP is not replicated.
            int mpY = barY + 12;
            if (ob is UserObject uo && uo.Stats != null && uo.Stats[Stat.MP] > 0)
            {
                int mpPct = Math.Clamp(uo.MP * 100 / uo.Stats[Stat.MP], 0, 100);
                DXManager.FillRect(new Rectangle(barX, mpY, barW, 6), Color.FromArgb(200, 14, 22, 44));
                int mpW = barW * mpPct / 100;
                if (mpW > 0)
                    DXManager.FillRect(new Rectangle(barX, mpY, mpW, 6), Color.FromArgb(235, 72, 140, 240));
                DXManager.StrokeRect(new Rectangle(barX, mpY, barW, 6), Color.FromArgb(190, 96, 110, 150), 1);
            }

            // Poison/status dots between the bars and the sub label.
            int dotX = barX;
            int dotY = mpY + 10;
            const int maxDots = 6;
            int drawn = 0;
            for (int bit = 0; bit < 12 && drawn < maxDots; bit++)
            {
                var flag = (PoisonType)(1 << bit);
                if ((ob.Poison & flag) == 0) continue;

                Color c = flag == PoisonType.Green
                    ? Color.FromArgb(255, 108, 220, 96)
                    : flag == PoisonType.Red
                        ? Color.FromArgb(255, 230, 80, 60)
                        : flag == PoisonType.Bleeding
                            ? Color.FromArgb(255, 200, 60, 60)
                            : flag == PoisonType.Slow
                                ? Color.FromArgb(255, 120, 160, 250)
                                : flag == PoisonType.Blindness
                                    ? Color.FromArgb(255, 40, 40, 40)
                                    : Color.FromArgb(255, 200, 180, 120);
                DXManager.FillRect(new Rectangle(dotX, dotY, 6, 6), c);
                DXManager.StrokeRect(new Rectangle(dotX, dotY, 6, 6), Color.FromArgb(160, 20, 20, 26), 1);
                dotX += 9;
                drawn++;
            }
        }

        private static string TruncateName(string name, int maxChars)
        {
            if (string.IsNullOrEmpty(name) || name.Length <= maxChars)
                return name ?? string.Empty;
            return name.Substring(0, maxChars - 1) + "…";
        }
    }
}
