using System;
using System.Collections.Generic;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class GroupDialog : MirImageControl
    {
        public static bool AllowGroup;
        public static List<string> GroupList = new List<string>();
        public static Dictionary<string, string> GroupMembersMap = new Dictionary<string, string>();

        public MirImageControl TitleLabel;
        public MirButton SwitchButton, CloseButton, AddButton, DelButton;
        public MirLabel[] GroupMembers;

        private MirSectionHeader _partyHeader;
        private MirHighlightCard[] _memberCards;

        public GroupDialog()
        {
            const int w = 360, h = 346;
            Movable = true;
            Sort = true;
            Visible = false;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("队伍成员", "Group"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _partyHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 22),
                Text = UiKitSkin.L("当前队伍 (0 / 11)", "Party (0 / 11)"),
            };

            var membersBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 30), Size = new Size(c.Width - 8, c.Height - 36), NotControl = true };

            GroupMembers = new MirLabel[Globals.MaxGroup];
            _memberCards = new MirHighlightCard[Globals.MaxGroup];
            int colW = (membersBox.Size.Width - 18) / 2;

            for (int i = 0; i < GroupMembers.Length; i++)
            {
                int cx, cy, cw;
                if (i == 0)
                {
                    cx = 6; cy = 6; cw = membersBox.Size.Width - 12;
                }
                else
                {
                    int idx = i - 1;
                    cx = 6 + (idx % 2) * (colW + 6);
                    cy = 44 + (idx / 2) * 36;
                    cw = colW;
                }

                var card = new MirHighlightCard
                {
                    Parent = membersBox,
                    Location = new Point(cx, cy),
                    Size = new Size(cw, 32),
                    Selected = i == 0,
                    Visible = i == 0,
                };
                _memberCards[i] = card;

                GroupMembers[i] = new MirLabel
                {
                    AutoSize = false,
                    Location = new Point(10, 6),
                    Size = new Size(cw - 20, 20),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8.5F, i == 0 ? FontStyle.Bold : FontStyle.Regular),
                    ForeColour = i == 0 ? UiKitSkin.GoldValueColour : UiKitSkin.WarmBodyColour,
                    OutLine = true,
                    Parent = card,
                    NotControl = false,
                };
            }

            SwitchButton = UiKitSkin.CreateButton(this, new Point(f.X + 4, f.Y + 1), new Size(92, 22),
                UiKitSkin.L("允许组队", "Allow"), MirButtonVariant.Slim, () => Network.Enqueue(new C.SwitchGroup { AllowGroup = !AllowGroup }));
            SwitchButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupSwitch);

            AddButton = UiKitSkin.CreateButton(this, new Point(f.X + 102, f.Y + 1), new Size(88, 22),
                UiKitSkin.L("邀请成员", "Invite"), MirButtonVariant.Standard, AddMember);
            AddButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupAdd);

            DelButton = UiKitSkin.CreateButton(this, new Point(f.X + 196, f.Y + 1), new Size(76, 22),
                UiKitSkin.L("踢出", "Kick"), MirButtonVariant.Slim, DelMember);
            DelButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupRemove);

            _ = UiKitSkin.CreateButton(this, new Point(f.Right - 68, f.Y + 1), new Size(64, 22),
                UiKitSkin.L("关闭", "Close"), MirButtonVariant.Standard, Hide);

            BeforeDraw += GroupPanel_BeforeDraw;
            GroupList.Clear();
        }

        private void GroupPanel_BeforeDraw(object sender, EventArgs e)
        {
            string leaderStr = GroupList.Count > 0 ? $"  ·  {UiKitSkin.L("队长", "Lead")}：{GroupList[0]}" : string.Empty;
            _partyHeader.Text = UiKitSkin.L($"当前队伍 ({GroupList.Count} / {Globals.MaxGroup}){leaderStr}", $"Party ({GroupList.Count} / {Globals.MaxGroup}){leaderStr}");

            AddButton.Text = GroupList.Count == 0
                ? UiKitSkin.L("创建队伍", "Create")
                : UiKitSkin.L("邀请成员", "Invite");

            bool canManage = GroupList.Count == 0 || GroupList[0] == MapObject.User.Name;
            AddButton.Visible = canManage;
            DelButton.Visible = canManage;

            SwitchButton.UiKitActive = AllowGroup;
            SwitchButton.UiKitSelected = AllowGroup;
            SwitchButton.Text = AllowGroup ? UiKitSkin.L("✓ 允许组队", "✓ Allowed") : UiKitSkin.L("拒绝组队", "Blocked");

            for (int i = 0; i < GroupMembers.Length; i++)
            {
                bool has = i < GroupList.Count;
                _memberCards[i].Visible = has || i == 0;
                _memberCards[i].Selected = has && i == 0;
                _memberCards[i].Empty = !has;
                GroupMembers[i].Text = has ? (i == 0 ? "★ " + GroupList[i] : GroupList[i]) : (i == 0 ? UiKitSkin.L("尚未加入队伍", "Not in a party") : string.Empty);
                GroupMembers[i].Hint = has && GroupMembersMap.TryGetValue(GroupList[i], out var map) ? map : string.Empty;
            }
        }

        public void AddMember(string name)
        {
            if (GroupList.Count >= Globals.MaxGroup)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupHasMaxMembers), ChatType.System);
                return;
            }
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User.Name)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotGroupLeader), ChatType.System);
                return;
            }

            Network.Enqueue(new C.AddMember { Name = name });
        }

        private void AddMember()
        {
            if (GroupList.Count >= Globals.MaxGroup)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupHasMaxMembers), ChatType.System);
                return;
            }
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User.Name)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotGroupLeader), ChatType.System);
                return;
            }

            MirInputBox inputBox = new MirInputBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupAddEnterName));
            inputBox.OKButton.Click += (o, e) =>
            {
                Network.Enqueue(new C.AddMember { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }

        private void DelMember()
        {
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User.Name)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotGroupLeader), ChatType.System);
                return;
            }

            MirInputBox inputBox = new MirInputBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupRemoveEnterName));
            inputBox.OKButton.Click += (o, e) =>
            {
                Network.Enqueue(new C.DelMember { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }
    }
}
