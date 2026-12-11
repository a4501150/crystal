using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public class ChatOptionDialog : MirImageControl
    {
        public MirButton FilterTabButton, ChatTabButton;
        public MirButton CloseButton;

        public MirButton AllButton, GeneralButton, WhisperButton, ShoutButton, SystemButton, LoverButton, MentorButton, GroupButton, GuildButton;
        public MirButton TransparencyOnButton, TransparencyOffButton;

        public bool AllFiltersOff = true;

        public ChatOptionDialog()
        {
            const int w = 264, h = 232;
            Movable = true;
            Sort = true;
            Visible = false;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("聊天过滤设置", "Chat Settings"), out _, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            BeforeDraw += ChatFilterPanel_BeforeDraw;
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            int tw = (c.Width - 12) / 2;
            FilterTabButton = UiKitSkin.CreateButton(this, new Point(c.X + 4, c.Y + 4), new Size(tw, 22), UiKitSkin.L("频道过滤", "Filters"), MirButtonVariant.Slim, () => SwitchTab(0));
            ChatTabButton = UiKitSkin.CreateButton(this, new Point(c.X + 8 + tw, c.Y + 4), new Size(c.Width - 12 - tw, 22), UiKitSkin.L("背景透明", "Opacity"), MirButtonVariant.Slim, () => SwitchTab(1));

            var box = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 30), Size = new Size(c.Width - 8, c.Height - 34), NotControl = true };

            int bw = (box.Size.Width - 20) / 2;
            AllButton = UiKitSkin.CreateButton(this, new Point(c.X + 10, c.Y + 36), new Size(box.Size.Width - 12, 22), UiKitSkin.L("全部显示 / 屏蔽", "Toggle All"), MirButtonVariant.Slim, ToggleAllFilters);

            GeneralButton = UiKitSkin.CreateButton(this, new Point(c.X + 10, c.Y + 62), new Size(bw, 22), UiKitSkin.L("综合聊天", "Normal"), MirButtonVariant.Slim, () => { Settings.FilterNormalChat = !Settings.FilterNormalChat; CheckAllFilters(); });
            WhisperButton = UiKitSkin.CreateButton(this, new Point(c.X + 10, c.Y + 88), new Size(bw, 22), UiKitSkin.L("私聊消息", "Whisper"), MirButtonVariant.Slim, () => { Settings.FilterWhisperChat = !Settings.FilterWhisperChat; CheckAllFilters(); });
            ShoutButton = UiKitSkin.CreateButton(this, new Point(c.X + 10, c.Y + 114), new Size(bw, 22), UiKitSkin.L("区域喊话", "Shout"), MirButtonVariant.Slim, () => { Settings.FilterShoutChat = !Settings.FilterShoutChat; CheckAllFilters(); });
            SystemButton = UiKitSkin.CreateButton(this, new Point(c.X + 10, c.Y + 140), new Size(bw, 22), UiKitSkin.L("系统提示", "System"), MirButtonVariant.Slim, () => { Settings.FilterSystemChat = !Settings.FilterSystemChat; CheckAllFilters(); });

            int col2X = c.X + 16 + bw;
            LoverButton = UiKitSkin.CreateButton(this, new Point(col2X, c.Y + 62), new Size(bw, 22), UiKitSkin.L("伴侣频道", "Lover"), MirButtonVariant.Slim, () => { Settings.FilterLoverChat = !Settings.FilterLoverChat; CheckAllFilters(); });
            MentorButton = UiKitSkin.CreateButton(this, new Point(col2X, c.Y + 88), new Size(bw, 22), UiKitSkin.L("师徒频道", "Mentor"), MirButtonVariant.Slim, () => { Settings.FilterMentorChat = !Settings.FilterMentorChat; CheckAllFilters(); });
            GroupButton = UiKitSkin.CreateButton(this, new Point(col2X, c.Y + 114), new Size(bw, 22), UiKitSkin.L("队伍频道", "Group"), MirButtonVariant.Slim, () => { Settings.FilterGroupChat = !Settings.FilterGroupChat; CheckAllFilters(); });
            GuildButton = UiKitSkin.CreateButton(this, new Point(col2X, c.Y + 140), new Size(bw, 22), UiKitSkin.L("行会频道", "Guild"), MirButtonVariant.Slim, () => { Settings.FilterGuildChat = !Settings.FilterGuildChat; CheckAllFilters(); });

            TransparencyOffButton = UiKitSkin.CreateButton(this, new Point(c.X + 18, c.Y + 82), new Size(bw - 8, 26), UiKitSkin.L("标准不透明", "Solid"), MirButtonVariant.Standard, () => { Settings.TransparentChat = false; UpdateTransparency(); });
            TransparencyOffButton.Visible = false;

            TransparencyOnButton = UiKitSkin.CreateButton(this, new Point(col2X + 4, c.Y + 82), new Size(bw - 8, 26), UiKitSkin.L("半透明背景", "Translucent"), MirButtonVariant.Standard, () => { Settings.TransparentChat = true; UpdateTransparency(); });
            TransparencyOnButton.Visible = false;

            _ = UiKitSkin.CreateButton(this, new Point(f.Right - 82, f.Y + 1), new Size(78, 22), UiKitSkin.L("关 闭", "Close"), MirButtonVariant.Standard, Hide);

            SwitchTab(0);
            CheckAllFilters();
            UpdateTransparency();
        }

        private void ChatFilterPanel_BeforeDraw(object sender, EventArgs e)
        {
            AllButton.UiKitSelected = AllFiltersOff;
            GeneralButton.UiKitSelected = !Settings.FilterNormalChat;
            WhisperButton.UiKitSelected = !Settings.FilterWhisperChat;
            ShoutButton.UiKitSelected = !Settings.FilterShoutChat;
            SystemButton.UiKitSelected = !Settings.FilterSystemChat;
            LoverButton.UiKitSelected = !Settings.FilterLoverChat;
            MentorButton.UiKitSelected = !Settings.FilterMentorChat;
            GroupButton.UiKitSelected = !Settings.FilterGroupChat;
            GuildButton.UiKitSelected = !Settings.FilterGuildChat;
            TransparencyOnButton.UiKitSelected = Settings.TransparentChat;
            TransparencyOffButton.UiKitSelected = !Settings.TransparentChat;
        }

        private void SwitchTab(int tab = 0)
        {
            bool showFilters = tab == 0;
            FilterTabButton.UiKitSelected = showFilters;
            ChatTabButton.UiKitSelected = !showFilters;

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
