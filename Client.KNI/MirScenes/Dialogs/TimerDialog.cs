using S = ServerPackets;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class TimerDialog : MirControl
    {
        private bool _timerStarted = false;
        private int _timerCounter = 0;
        private long _timerTime = 0;

        private readonly MirAnimatedControl _eggTimer = null;
        private readonly MirLabel _timeLabel = null;

        private readonly List<ClientTimer> ActiveTimers = new List<ClientTimer>();
        private ClientTimer CurrentTimer = null;

        public TimerDialog()
        {
            Location = new Point(Settings.ScreenWidth - 134, Settings.ScreenHeight - 234);
            NotControl = true;
            Size = new Size(124, 102);
            Movable = false;
            Sort = true;

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            };

            _eggTimer = new MirAnimatedControl
            {
                Index = 960,
                AnimationCount = 6,
                AnimationDelay = 333,
                Library = Libraries.Prguse2,
                Parent = this,
                Location = new Point(26, 6),
                NotControl = true,
                UseOffSet = true,
                Animated = true,
                Loop = false,
                Opacity = 1F
            };

            _timeLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(6, 72),
                Size = new Size(112, 24),
                Font = new Font(Settings.FontName, 12F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                NotControl = true,
                Text = "00:00",
                Visible = false
            };
        }

        public void Process()
        {
            var timer = GetBestTimer();

            if (timer != null)
            {
                if (timer != CurrentTimer || timer.Refresh)
                {
                    CurrentTimer = timer;
                    CurrentTimer.Refresh = false;

                    _timerStarted = true;
                    _timerTime = CMain.Time + 1000;
                    _timerCounter = (int)(CurrentTimer.RelativeTime - (CMain.Time / 1000));

                    UpdateTimeGraphic();
                }
            }

            if (CurrentTimer == null || _timerStarted == false || CMain.Time < _timerTime) return;

            _timerCounter--;
            _timerTime = CMain.Time + 1000;

            if (_timerCounter < 0 && _eggTimer != null)
            {
                Visible = false;
                _timeLabel.Visible = false;
                _eggTimer.Loop = false;
                _timerStarted = false;

                ActiveTimers.Remove(CurrentTimer);
                return;
            }

            UpdateTimeGraphic();
        }

        private ClientTimer GetBestTimer()
        {
            return ActiveTimers.OrderBy(x => x.RelativeTime).FirstOrDefault();
        }

        public ClientTimer GetTimer(string key)
        {
            return ActiveTimers.FirstOrDefault(x => x.Key == key);
        }

        public void AddTimer(S.SetTimer p)
        {
            var currentTimer = GetTimer(p.Key);

            if (currentTimer != null)
            {
                currentTimer.Update(p.Seconds, p.Type);
                return;
            }

            ActiveTimers.Add(new ClientTimer(p.Key, p.Seconds, p.Type));
        }

        public void ExpireTimer(string key)
        {
            var timer = ActiveTimers.FirstOrDefault(x => x.Key == key);

            if (timer != null)
            {
                timer.RelativeTime = 0;

                if (timer == CurrentTimer)
                {
                    _timerCounter = 0;
                }
            }
        }

        private void UpdateTimeGraphic()
        {
            TimeSpan ts = new TimeSpan(0, 0, Math.Max(0, _timerCounter));

            if (ts.Hours > 0)
                _timeLabel.Text = $"{ts.Hours:00}:{ts.Minutes:00}";
            else
                _timeLabel.Text = $"{ts.Minutes:00}:{ts.Seconds:00}";

            Visible = true;
            _timeLabel.Visible = true;

            switch (CurrentTimer.Type)
            {
                default:
                case 0:
                    _eggTimer.Visible = false;
                    _eggTimer.Index = 960;
                    Size = new Size(124, 38);
                    _timeLabel.Location = new Point(6, 7);
                    break;
                case 1:
                    _eggTimer.Visible = true;
                    _eggTimer.Index = 960;
                    Size = new Size(124, 102);
                    _timeLabel.Location = new Point(6, 72);
                    break;
                case 2:
                    _eggTimer.Visible = true;
                    _eggTimer.Index = 440;
                    Size = new Size(124, 102);
                    _timeLabel.Location = new Point(6, 72);
                    break;
            }

            _eggTimer.Loop = true;
        }
    }

    public class ClientTimer
    {
        public string Key;
        public byte Type;
        public int Seconds;

        public long RelativeTime;
        public bool Refresh;

        public ClientTimer(string key, int time, byte type)
        {
            Key = key;
            Update(time, type);
        }

        public void Update(int time, byte type)
        {
            Seconds = time;
            Type = type;

            RelativeTime = Seconds + (CMain.Time / 1000);
            Refresh = true;
        }
    }
}
