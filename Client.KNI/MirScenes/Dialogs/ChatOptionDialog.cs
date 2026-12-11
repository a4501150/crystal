using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public class ChatOptionDialog : MirWindowFrame
    {
        public MirSkinButton FilterTabButton, ChatTabButton;
        public MirSkinButton CloseButton;

        public MirSkinButton AllButton, GeneralButton, WhisperButton, ShoutButton, SystemButton, LoverButton, MentorButton, GroupButton, GuildButton;
        public MirSkinButton TransparencyOnButton, TransparencyOffButton;

        public bool AllFiltersOff = true;

        public ChatOptionDialog()
        {
            const int w = 264, h = 232;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("聊天过滤设置", "Chat Settings");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            BeforeDraw += ChatFilterPanel_BeforeDraw;
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            MirSkinButton MakeBtn(int x, int y, int width, int height, string text, MirButtonVariant variant, Action onClick)
            {
                var btn = new MirSkinButton { Parent = this, Variant = variant, Location = new Point(x, y), Size = new Size(width, height), Text = text };
                btn.Click += (o, e) => onClick();
                return btn;
            }

            int tw = (c.Width - 12) / 2;
            FilterTabButton = MakeBtn(c.X + 4, c.Y + 4, tw, 22, UiKit.L("频道过滤", "Filters"), MirButtonVariant.Slim, () => SwitchTab(0));
            ChatTabButton = MakeBtn(c.X + 8 + tw, c.Y + 4, c.Width - 12 - tw, 22, UiKit.L("背景透明", "Opacity"), MirButtonVariant.Slim, () => SwitchTab(1));

            var box = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 30), Size = new Size(c.Width - 8, c.Height - 34), NotControl = true };

            int bw = (box.Size.Width - 20) / 2;
            AllButton = MakeBtn(c.X + 10, c.Y + 36, box.Size.Width - 12, 22, UiKit.L("全部显示 / 屏蔽", "Toggle All"), MirButtonVariant.Slim, ToggleAllFilters);

            GeneralButton = MakeBtn(c.X + 10, c.Y + 62, bw, 22, UiKit.L("综合聊天", "Normal"), MirButtonVariant.Slim, () => { Settings.FilterNormalChat = !Settings.FilterNormalChat; CheckAllFilters(); });
            WhisperButton = MakeBtn(c.X + 10, c.Y + 88, bw, 22, UiKit.L("私聊消息", "Whisper"), MirButtonVariant.Slim, () => { Settings.FilterWhisperChat = !Settings.FilterWhisperChat; CheckAllFilters(); });
            ShoutButton = MakeBtn(c.X + 10, c.Y + 114, bw, 22, UiKit.L("区域喊话", "Shout"), MirButtonVariant.Slim, () => { Settings.FilterShoutChat = !Settings.FilterShoutChat; CheckAllFilters(); });
            SystemButton = MakeBtn(c.X + 10, c.Y + 140, bw, 22, UiKit.L("系统提示", "System"), MirButtonVariant.Slim, () => { Settings.FilterSystemChat = !Settings.FilterSystemChat; CheckAllFilters(); });

            int col2X = c.X + 16 + bw;
            LoverButton = MakeBtn(col2X, c.Y + 62, bw, 22, UiKit.L("伴侣频道", "Lover"), MirButtonVariant.Slim, () => { Settings.FilterLoverChat = !Settings.FilterLoverChat; CheckAllFilters(); });
            MentorButton = MakeBtn(col2X, c.Y + 88, bw, 22, UiKit.L("师徒频道", "Mentor"), MirButtonVariant.Slim, () => { Settings.FilterMentorChat = !Settings.FilterMentorChat; CheckAllFilters(); });
            GroupButton = MakeBtn(col2X, c.Y + 114, bw, 22, UiKit.L("队伍频道", "Group"), MirButtonVariant.Slim, () => { Settings.FilterGroupChat = !Settings.FilterGroupChat; CheckAllFilters(); });
            GuildButton = MakeBtn(col2X, c.Y + 140, bw, 22, UiKit.L("行会频道", "Guild"), MirButtonVariant.Slim, () => { Settings.FilterGuildChat = !Settings.FilterGuildChat; CheckAllFilters(); });

            TransparencyOffButton = MakeBtn(c.X + 18, c.Y + 82, bw - 8, 26, UiKit.L("标准不透明", "Solid"), MirButtonVariant.Standard, () => { Settings.TransparentChat = false; UpdateTransparency(); });
            TransparencyOffButton.Visible = false;

            TransparencyOnButton = MakeBtn(col2X + 4, c.Y + 82, bw - 8, 26, UiKit.L("半透明背景", "Translucent"), MirButtonVariant.Standard, () => { Settings.TransparentChat = true; UpdateTransparency(); });
            TransparencyOnButton.Visible = false;

            _ = MakeBtn(f.Right - 82, f.Y + 1, 78, 22, UiKit.L("关 闭", "Close"), MirButtonVariant.Standard, Hide);

            SwitchTab(0);
            CheckAllFilters();
            UpdateTransparency();
        }

        private void ChatFilterPanel_BeforeDraw(object sender, EventArgs e)
        {
            AllButton.Selected = AllFiltersOff;
            GeneralButton.Selected = !Settings.FilterNormalChat;
            WhisperButton.Selected = !Settings.FilterWhisperChat;
            ShoutButton.Selected = !Settings.FilterShoutChat;
            SystemButton.Selected = !Settings.FilterSystemChat;
            LoverButton.Selected = !Settings.FilterLoverChat;
            MentorButton.Selected = !Settings.FilterMentorChat;
            GroupButton.Selected = !Settings.FilterGroupChat;
            GuildButton.Selected = !Settings.FilterGuildChat;
            TransparencyOnButton.Selected = Settings.TransparentChat;
            TransparencyOffButton.Selected = !Settings.TransparentChat;
        }

        private void SwitchTab(int tab = 0)
        {
            bool showFilters = tab == 0;
            FilterTabButton.Selected = showFilters;
            ChatTabButton.Selected = !showFilters;

            AllButton.Visible = showFilters;
            GeneralButton.Visible = showFilters;
            WhisperButton.Visible = showFilters;
            ShoutButton.Visible = showFilters;
            SystemButton.Visible = showFilters;
            LoverButton.Visible = showFilters;
            MentorButton.Visible = showFilters;
            GroupButton.Visible = showFilters;
            GuildButton.Visible = showFilters;

            TransparencyOffButton.Visible = !showFilters;
            TransparencyOnButton.Visible = !showFilters;
        }

        private void CheckAllFilters()
        {
            AllFiltersOff = !Settings.FilterNormalChat && !Settings.FilterWhisperChat
                && !Settings.FilterShoutChat && !Settings.FilterSystemChat
                && !Settings.FilterLoverChat && !Settings.FilterMentorChat
                && !Settings.FilterGroupChat && !Settings.FilterGuildChat;
            GameScene.Scene.ChatDialog.Update();
        }

        private void ToggleAllFilters()
        {
            bool setFilter = AllFiltersOff;
            Settings.FilterNormalChat = setFilter;
            Settings.FilterWhisperChat = setFilter;
            Settings.FilterShoutChat = setFilter;
            Settings.FilterSystemChat = setFilter;
            Settings.FilterLoverChat = setFilter;
            Settings.FilterMentorChat = setFilter;
            Settings.FilterGroupChat = setFilter;
            Settings.FilterGuildChat = setFilter;
            AllFiltersOff = !AllFiltersOff;
            GameScene.Scene.ChatDialog.Update();
        }

        private void UpdateTransparency()
        {
            GameScene.Scene.ChatDialog.Transparent = Settings.TransparentChat;
            GameScene.Scene.ChatDialog.UpdateBackground();
        }

        public void Toggle()
        {
            if (!Visible) Show();
            else Hide();
        }
    }
}
