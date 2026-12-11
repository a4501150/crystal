using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using SlimDX.Direct3D9;
using C = ClientPackets;
using Font = System.Drawing.Font;

using Client.MirUi;
namespace Client.MirScenes.Dialogs
{
    public sealed class QuestListDialog : MirImageControl
    {
        private const int CornerSourceIndex = 950; // Prguse frame the corners come from
    
        private readonly MirButton _acceptButton, _finishButton;
        private MirLabel _availableQuestLabel;

        public List<ClientQuestProgress> Quests = new List<ClientQuestProgress>();

        public int SelectedIndex = 0;

        public ClientQuestProgress SelectedQuest;
        public QuestMessage Message;
        public QuestRewards Reward;

        public QuestRow[] Rows = new QuestRow[5];

        public int StartIndex = 0;

        public uint CurrentNPCID = 0;

        public QuestListDialog()
        {
            // code-drawn ornate container (shared visual language with the
            // world overview) — replaces the Prguse#950 texture frame
            Size = new Size(315, 466);
            Movable = true;
            Sort = true;
            Location = new Point(GameScene.Scene.NPCDialog.Size.Width + 47, 0);

            #region QuestSelection

            MirButton upQuestButton = new MirButton
            {
                Index = 951,
                HoverIndex = 952,
                PressedIndex = 953,
                Library = Libraries.Prguse,
                Parent = this,
                Location = new Point(291, 35),
                Sound = SoundList.ButtonA,
            };
            upQuestButton.Click += (o, e) =>
            {
                if (SelectedQuest != null)
                {
                    SelectedIndex = FindSelectedIndex();

                    if (SelectedIndex > 0)
                        SelectedIndex--;
                    else
                        StartIndex--;
                }

                RefreshInterface();
            };

            MirButton downQuestButton = new MirButton
            {
                Index = 957,
                HoverIndex = 958,
                PressedIndex = 959,
                Library = Libraries.Prguse,
                Parent = this,
                Location = new Point(291, 83),
                Sound = SoundList.ButtonA,
            };
            downQuestButton.Click += (o, e) =>
            {
                if (SelectedQuest != null)
                {
                    SelectedIndex = FindSelectedIndex();

                    if (SelectedIndex < Rows.Length - 1)
                        SelectedIndex++;
                    else
                        StartIndex++;
                }

                RefreshInterface();
            };
            #endregion

            #region Buttons

            _acceptButton = new MirButton
            {
                Index = 270,
                HoverIndex = 271,
                PressedIndex = 272,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(40, 436),
                Sound = SoundList.ButtonA,
            };
            _acceptButton.Click += (o, e) =>
            {
                if (Reward == null || SelectedQuest.Taken) return;

                Network.Enqueue(new C.AcceptQuest { NPCIndex = SelectedQuest.QuestInfo.NPCIndex, QuestIndex = SelectedQuest.QuestInfo.Index });
                //Hide();
            };

            _finishButton = new MirButton
            {
                Index = 273,
                HoverIndex = 274,
                PressedIndex = 275,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(40, 436),
                Sound = SoundList.ButtonA,
                Visible = false
            };
            _finishButton.Click += (o, e) =>
            {
                if (Reward == null || !SelectedQuest.Completed) return;

                if (Reward.SelectedItemIndex < 0 && SelectedQuest.QuestInfo.RewardsSelectItem.Count > 0)
                {
                    MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouMustSelectRewardItem));
                    messageBox.Show();
                    return;
                }

                Network.Enqueue(new C.FinishQuest { QuestIndex = SelectedQuest.QuestInfo.Index, SelectedItemIndex = Reward.SelectedItemIndex });
                //Hide();
            };

            MirButton leaveButton = new MirButton
            {
                Index = 276,
                HoverIndex = 277,
                PressedIndex = 278,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(205, 436),
                Sound = SoundList.ButtonA,
            };
            leaveButton.Click += (o, e) => Hide();

            #endregion

            #region Message Area

            MirButton upButton = new MirButton
            {
                Index = 197,
                HoverIndex = 198,
                PressedIndex = 199,
                Library = Libraries.Prguse2,
                Parent = this,
                Size = new Size(16, 14),
                Location = new Point(292, 136),
                Sound = SoundList.ButtonA,
                Visible = true
            };

            MirButton downButton = new MirButton
            {
                Index = 207,
                HoverIndex = 208,
                Library = Libraries.Prguse2,
                PressedIndex = 209,
                Parent = this,
                Size = new Size(16, 14),
                Location = new Point(292, 282),
                Sound = SoundList.ButtonA,
                Visible = true
            };

            MirButton positionBar = new MirButton
            {
                Index = 205,
                HoverIndex = 206,
                PressedIndex = 206,
                Library = Libraries.Prguse2,
                Location = new Point(292, 149),
                Parent = this,
                Movable = true,
                Sound = SoundList.None,
                Visible = false
            };

            Message = new QuestMessage(upButton, downButton, positionBar, 10)
            {
                Font = new Font(Settings.FontName, 9F),
                Parent = this,
                Size = new Size(280, 160),
                Location = new Point(10, 135),
                PosMinY = 149,
                PosMaxY = 263
            };

            #endregion

            #region Rewards

            Reward = new QuestRewards
            {
                Parent = this,
                Visible = false,
                Size = new Size(313, 130),
                Location = new Point(5, 307)
            };

            #endregion

            _availableQuestLabel = new MirLabel
            {
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 222, 184, 116),
                NotControl = true,
                OutLine = true,
                Parent = this,
                AutoSize = true,
                Location = new Point(18, OrnateFrame.HeaderInset)
            };

            MirButton closeButton = new MirButton
            {
                Index = 360,
                HoverIndex = 361,
                PressedIndex = 362,
                Library = Libraries.Prguse2,
                Parent = this,
                Location = new Point(289, 3),
                Sound = SoundList.ButtonA,
            };
            closeButton.Click += (o, e) => Hide();

            MirButton helpButton = new MirButton
            {
                Index = 257,
                HoverIndex = 258,
                PressedIndex = 259,
                Library = Libraries.Prguse2,
                Parent = this,
                Location = new Point(266, 3),
                Sound = SoundList.ButtonA,
            };
            helpButton.Click += (o, e) => GameScene.Scene.HelpDialog.DisplayPage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Quests));

        }

        protected internal override void DrawControl()
        {
            // shared code-drawn container: ornate frame + footer band that
            // hosts the ACCEPT/FINISH/CLOSE buttons
            OrnateFrame.Draw(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, 46, Libraries.Prguse, CornerSourceIndex);
        }

        public override void Show()
        {
            if (Visible) return;
            Visible = true;

            CurrentNPCID = GameScene.NPCID;

            Reset();

            DisplayInfo();
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;

            GameScene.Scene.NPCDialog.Hide();
        }

        public void Toggle()
        {
            if (!Visible)
                Show();
            else
                Hide();
        }

        public void DisplayInfo()
        {
            if (!GetAvailableQuests())
            {
                Hide();
                return;
            }
            Reset();
            RefreshInterface();
        }

        public void Reset()
        {
            StartIndex = 0;
            SelectedIndex = 0;
            SelectedQuest = null;

            Message.Visible = false;
            Reward.Visible = false;

            for (int i = 0; i < Rows.Length; i++)
            {
                if(Rows[i] != null) Rows[i].Dispose();

                Rows[i] = null;
            }
        }

        public bool GetAvailableQuests()
        {
            NPCObject npc = (NPCObject)MapControl.GetObject(CurrentNPCID);
            if (npc != null)
            {
                Quests = npc.GetAvailableQuests();
            }

            return Quests.Count >= 1 && npc != null;
        }

        public void RefreshInterface()
        {
            _availableQuestLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AvailableQuestList), Quests.Count);

            int maxIndex = Quests.Count - Rows.Length;

            if (StartIndex > maxIndex) StartIndex = maxIndex;
            if (StartIndex < 0) StartIndex = 0;

            for (int i = 0; i < Rows.Length; i++)
            {
                if (i >= Quests.Count) break;

                if (Rows[i] != null)
                    Rows[i].Dispose();

                Rows[i] = new QuestRow
                {
                    Quest = Quests[i + StartIndex],
                    Location = new Point(9, 36 + i * 19),
                    Parent = this,
                };
                Rows[i].Click += (o, e) =>
                {
                    QuestRow row = (QuestRow) o;

                    if (row.Quest != SelectedQuest)
                    {
                        SelectedQuest = row.Quest;
                        Reward.UpdateRewards(SelectedQuest);
                        Message.UpdateQuest(SelectedQuest);
                        SelectedIndex = FindSelectedIndex();
                        UpdateRows();

                        ReDisplayButtons();
                    }
                };

                if (SelectedQuest != null)
                {
                    if (SelectedIndex == i)
                    {
                        SelectedQuest = Rows[i].Quest;
                        Reward.UpdateRewards(SelectedQuest);
                        Message.UpdateQuest(SelectedQuest);
                    }
                }
            }

            UpdateRows();

            ReDisplayButtons();
        }

        public void UpdateRows()
        {
            if (SelectedQuest == null)
            {
                if (Rows[0] == null) return;

                SelectedQuest = Rows[0].Quest;
                Reward.UpdateRewards(SelectedQuest);
                Message.UpdateQuest(SelectedQuest);
            }

            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i] == null) continue;

                Rows[i].Selected = false;

                if (Rows[i].Quest == SelectedQuest)
                {
                    Rows[i].Selected = true;
                }

                Rows[i].UpdateInterface();
            }
        }

        public void ReDisplayButtons()
        {
            _acceptButton.Visible = false;
            _finishButton.Visible = false;

            if (Reward != null)
            {
                Reward.Visible = true;
                Message.Visible = true;
            }

            if (SelectedQuest != null)
            {
                if (!SelectedQuest.Taken && MapControl.User.CurrentQuests.Count < Globals.MaxConcurrentQuests)
                    _acceptButton.Visible = true;

                if (SelectedQuest.Completed && Reward != null)
                    _finishButton.Visible = true;
            }
        }

        public int FindSelectedIndex()
        {
            int selectedIndex = 0;
            if (SelectedQuest != null)
            {
                for (int i = 0; i < Rows.Length; i++)
                {
                    if (Rows[i] == null || SelectedQuest != Rows[i].Quest) continue;

                    selectedIndex = i;
                }
            }

            return selectedIndex;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            
            Quests.Clear();

            SelectedQuest = null;
            Message = null;
            Reward = null;

            foreach (QuestRow row in Rows.Where(row => row != null && !row.IsDisposed))
            {
                row.Dispose();
            }
        }

    }
    public sealed class QuestDetailDialog : MirImageControl
    {
        private const int CornerSourceIndex = 960; // Prguse frame the corners come from
    
        private readonly MirButton _shareButton, _pauseButton, _cancelButton;
        private MirLabel _titleLabel;

        public ClientQuestProgress Quest;
        public QuestMessage Message;
        public QuestRewards Reward;

        public QuestDetailDialog()
        {
            // code-drawn ornate container — replaces the Prguse#960 texture frame
            Size = new Size(315, 466);
            Movable = true;
            Sort = true;
            Location = new Point(Settings.ScreenWidth / 2 + 20, 60);

            _titleLabel = new MirLabel
            {
                AutoSize = true,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 222, 184, 116),
                NotControl = true,
                OutLine = true,
                Parent = this,
                Location = new Point(18, OrnateFrame.HeaderInset),
            };

            #region Message Area

            MirButton upButton = new MirButton
            {
                Index = 197,
                HoverIndex = 198,
                PressedIndex = 199,
                Library = Libraries.Prguse2,
                Parent = this,
                Size = new Size(16, 14),
                Location = new Point(293, 33),
                Sound = SoundList.ButtonA,
                Visible = true
            };

            MirButton downButton = new MirButton
            {
                Index = 207,
                HoverIndex = 208,
                Library = Libraries.Prguse2,
                PressedIndex = 209,
                Parent = this,
                Size = new Size(16, 14),
                Location = new Point(293, 280),
                Sound = SoundList.ButtonA,
                Visible = true
            };

            MirButton positionBar = new MirButton
            {
                Index = 205,
                HoverIndex = 206,
                PressedIndex = 206,
                Library = Libraries.Prguse2,
                Location = new Point(293, 48),
                Parent = this,
                Movable = true,
                Sound = SoundList.None,
                Visible = false
            };

            Message = new QuestMessage(upButton, downButton, positionBar, 16, true)
            {
                Font = new Font(Settings.FontName, 9F),
                Parent = this,
                Size = new Size(280, 320),
                Location = new Point(10, 35),
                PosMinY = 46,
                PosMaxY = 261
            };

            #endregion

            #region Rewards

            Reward = new QuestRewards
            {
                Parent = this,
                Size = new Size(315, 130),
                Location = new Point(5, 307)
            };

            #endregion

            #region Buttons

            _shareButton = new MirButton
            {
                Index = 616,
                HoverIndex = 617,
                PressedIndex = 618,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(40, 436),
                Sound = SoundList.ButtonA
            };
            _shareButton.Click += (o, e) =>
            {
                Network.Enqueue(new C.ShareQuest { QuestIndex = Quest.Id });
            };

            _pauseButton = new MirButton
            {
                Index = 270,
                HoverIndex = 271,
                PressedIndex = 272,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(120, 436),
                Sound = SoundList.ButtonA,
                Visible = false
            };

            _cancelButton = new MirButton
            {
                Index = 203,
                HoverIndex = 204,
                PressedIndex = 205,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(200, 436),
                Sound = SoundList.ButtonA,
            };
            _cancelButton.Click += (o, e) =>
            {
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AskCancelQuest), MirMessageBoxButtons.YesNo);

                messageBox.YesButton.Click += (o1, a) =>
                {
                    Network.Enqueue(new C.AbandonQuest { QuestIndex = Quest.Id });
                    Hide();
                };
                messageBox.Show();
            };

            #endregion

            MirButton closeButton = new MirButton
            {
                Index = 360,
                HoverIndex = 361,
                PressedIndex = 362,
                Library = Libraries.Prguse2,
                Parent = this,
                Location = new Point(289, 3),
                Sound = SoundList.ButtonA,
            };
            closeButton.Click += (o, e) => Hide();

            //MirButton helpButton = new MirButton
            //{
            //    Index = 257,
            //    HoverIndex = 258,
            //    PressedIndex = 259,
            //    Library = Libraries.Prguse2,
            //    Parent = this,
            //    Location = new Point(266, 3),
            //    Sound = SoundList.ButtonA,
            //};
            //helpButton.Click += (o, e) => GameScene.Scene.HelpDialog.DisplayPage("Quests");

        }

        protected internal override void DrawControl()
        {
            // shared code-drawn container: ornate frame + footer band that
            // hosts the SHARE/CANCEL buttons
            OrnateFrame.Draw(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, 46, Libraries.Prguse, CornerSourceIndex);
        }

        public void DisplayQuestDetails(ClientQuestProgress quest)
        {
            if (quest == null) return;

            Quest = quest;
            Reward.UpdateRewards(Quest);
            Message.UpdateQuest(Quest);
            if (_titleLabel != null)
                _titleLabel.Text = Quest.QuestInfo.Name;

            Show();
        }

    }
    public sealed class QuestDiaryDialog : MirImageControl
    {
        private const int CornerSourceIndex = 961; // Prguse frame the corners come from
    
        public List<ClientQuestProgress> Quests = new List<ClientQuestProgress>();
        public List<QuestGroupQuestItem> TaskGroups = new List<QuestGroupQuestItem>();

        public List<string> ExpandedGroups = new List<string>();

        private MirButton _closeButton;
        private MirLabel _takenQuestsLabel;

        public QuestDiaryDialog()
        {
            // code-drawn ornate container — replaces the Prguse#961 texture frame
            Size = new Size(315, 466);
            Movable = true;
            Sort = true;
            Location = new Point(Settings.ScreenWidth / 2 - 300 - 20, 60);

            _takenQuestsLabel = new MirLabel
            {
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 222, 184, 116),
                NotControl = true,
                OutLine = true,
                Parent = this,
                AutoSize = true,
                Location = new Point(18, OrnateFrame.HeaderInset)
            };

            _closeButton = new MirButton
            {
                Index = 193,
                HoverIndex = 194,
                PressedIndex = 195,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(200, 436),
                Sound = SoundList.ButtonA,
            };
            _closeButton.Click += (o, e) => Hide();

            MirButton closeButton = new MirButton
            {
                Index = 360,
                HoverIndex = 361,
                PressedIndex = 362,
                Library = Libraries.Prguse2,
                Parent = this,
                Location = new Point(289, 3),
                Sound = SoundList.ButtonA,
            };
            closeButton.Click += (o, e) => Hide();

        }

        public void DisplayQuests()
        {
            ClearLog();

            Quests = GameScene.User.CurrentQuests;

            _takenQuestsLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TakenQuestsList), Quests.Count, Globals.MaxConcurrentQuests);

            var groupedQuests = Quests.GroupBy(d => d.QuestInfo.Group).ToList();

            int nextY = 40;

            foreach (var group in groupedQuests)
            {
                List<ClientQuestProgress> singleGroup = @group.ToList();

                bool expanded = ExpandedGroups.Count <= 0 || ExpandedGroups.Contains(@group.Key);

                QuestGroupQuestItem groupQuest = new QuestGroupQuestItem(group.Key, singleGroup, expanded)
                {
                    Parent = this,
                    Visible = true,
                    Location = new Point(15, nextY),
                };
                groupQuest.ExpandedChanged += (o, e) =>
                {
                    nextY = 40;

                    foreach (QuestGroupQuestItem task in TaskGroups)
                    {
                        task.Location = new Point(15, nextY);
                        nextY += task.SizeY;

                        if (task.Expanded)
                        {
                            if (!ExpandedGroups.Contains(task.Group))
                                ExpandedGroups.Add(task.Group);
                        }
                        else
                            ExpandedGroups.Remove(task.Group);
                    }
                };
                groupQuest.SelectedQuestChanged += (o, e) =>
                {
                    QuestSingleQuestItem singleQuestItem = (QuestSingleQuestItem)o;

                    if (singleQuestItem == null) return;

                    foreach (QuestGroupQuestItem item in TaskGroups)
                    {
                        item.DeselectQuests();
                    }

                    singleQuestItem.Selected = true;
                };

                nextY += groupQuest.SizeY;

                TaskGroups.Add(groupQuest);
            }
        }

        public void ClearLog()
        {
            foreach (QuestGroupQuestItem taskGroupItem in TaskGroups)
            {
                taskGroupItem.Dispose();
            }
            TaskGroups.Clear();
        }
        protected internal override void DrawControl()
        {
            // shared code-drawn container: ornate frame + footer band that
            // hosts the CLOSE button
            OrnateFrame.Draw(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, 46, Libraries.Prguse, CornerSourceIndex);
        }

        public override void Show()
        {
            if (Visible) return;
            Visible = true;

            DisplayQuests();
        }

        public void Toggle()
        {
            if (!Visible)
                Show();
            else
                Hide();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Quests.Clear();
            ClearLog();
        }
    }
    public sealed class QuestTrackingDialog : MirImageControl
    {
        public List<int> TrackedQuestsIds = new List<int>();
        public List<MirLabel> TaskLines = new List<MirLabel>();

        public Font QuestFont = new Font(Settings.FontName, 8F);

        private const int HeaderHeight = 20;
        private const int PanelWidth = 220;

        private readonly MirLabel _titleLabel;
        private readonly MirLabel _advancedButton;

        public QuestTrackingDialog()
        {
            Movable = true;
            Location = new Point(4, 100);
            Sort = false;
            Size = new Size(PanelWidth, HeaderHeight);
            BackColour = Color.Transparent;

            _titleLabel = new MirLabel
            {
                Text = "任务追踪",
                AutoSize = true,
                BackColour = Color.Transparent,
                Font = QuestFont,
                ForeColour = Color.FromArgb(222, 202, 146),
                Location = new Point(8, 2),
                OutLine = true,
                Parent = this,
                Visible = true,
            };

            _advancedButton = new MirLabel
            {
                Text = "进阶",
                AutoSize = true,
                BackColour = Color.Transparent,
                Font = QuestFont,
                ForeColour = Color.FromArgb(128, 132, 144),
                Location = new Point(PanelWidth - 36, 2),
                OutLine = true,
                Parent = this,
                Visible = true,
            };
            _advancedButton.Click += (o, e) =>
            {
                CrossMapAutoPilot.AdvancedMode = !CrossMapAutoPilot.AdvancedMode;
                UpdateAdvancedButton();
                GameScene.Scene?.ChatDialog?.ReceiveChat(
                    CrossMapAutoPilot.AdvancedMode
                        ? (string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase)
                            ? "进阶模式已开启：自动顺序完成每个任务目标。"
                            : "Advanced mode ON: auto-pilots each remaining task target in sequence.")
                        : (string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase)
                            ? "进阶模式已关闭。"
                            : "Advanced mode OFF."),
                    ChatType.Hint);
            };
            _advancedButton.MouseEnter += (o, e) => _advancedButton.ForeColour = Color.Gold;
            _advancedButton.MouseLeave += (o, e) => UpdateAdvancedButton();
        }

        private void UpdateAdvancedButton()
        {
            _advancedButton.ForeColour = CrossMapAutoPilot.AdvancedMode
                ? Color.FromArgb(255, 226, 148)
                : Color.FromArgb(128, 132, 144);
        }

        // Cache of finish-NPC id -> map title, resolved via the nav graph.
        private static readonly Dictionary<uint, string> _finishMapTitleCache = new Dictionary<uint, string>();

        /// <summary>Map title of the quest's finish NPC (fallback: giver NPC).</summary>
        internal static string ResolveFinishMapTitle(ClientQuestProgress quest)
        {
            var info = quest?.QuestInfo;
            if (info == null) return null;

            uint npcId = info.FinishNPCIndex != 0 ? info.FinishNPCIndex : info.NPCIndex;
            if (npcId == 0) return null;

            if (_finishMapTitleCache.TryGetValue(npcId, out string cached)) return cached;

            string title = null;
            var scene = GameScene.Scene;
            if (scene?.AutoPilot != null && scene.AutoPilot.TryLocateNpcByObjectId(npcId, out int mapIndex, out _, out _))
            {
                var node = scene.WorldNavGraph?.Maps?.FirstOrDefault(m => m.MapIndex == mapIndex);
                title = node?.Title;
            }
            _finishMapTitleCache[npcId] = title;
            return title;
        }

        /// <summary>
        /// Rewrites "返回293:603找到屠夫约翰" as "返回 比奇省 293:603 找到 屠夫约翰"
        /// (map name inserted, spacing normalized).
        /// </summary>
        internal static string FormatTaskLine(string line, ClientQuestProgress quest)
        {
            if (string.IsNullOrEmpty(line)) return line;

            var m = Regex.Match(line, @"^返回\s*(\d+):(\d+)\s*找到\s*(.+)$");
            if (!m.Success) return line;

            string mapTitle = ResolveFinishMapTitle(quest);
            if (string.IsNullOrEmpty(mapTitle)) return line;

            return $"返回 {mapTitle} {m.Groups[1].Value}:{m.Groups[2].Value} 找到 {m.Groups[3].Value}";
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;

            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;

            // Obsidian backdrop + Smoked-Gold border (matches TargetSelectorDialog)
            DXManager.FillRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(204, 13, 15, 21));
            DXManager.StrokeRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(220, 166, 132, 68), 1);
            DXManager.FillRect(new Rectangle(x + 1, y + 1, Size.Width - 2, HeaderHeight - 1), Color.FromArgb(225, 24, 21, 18));
            DXManager.FillRect(new Rectangle(x + 1, y + HeaderHeight - 1, Size.Width - 2, 1), Color.FromArgb(180, 140, 108, 54));

            base.DrawControl();
        }

        public void DisplayQuests()
        {
            // WorldNavGraph can arrive before UserInformation during login.
            if (MapObject.User == null)
            {
                Hide();
                return;
            }

            foreach (MirLabel label in TaskLines)
                label.Dispose();

            TaskLines.Clear();

            List<ClientQuestProgress> questsToTrack = new List<ClientQuestProgress>();

            questsToTrack.AddRange(from quest in MapObject.User.CurrentQuests from id in TrackedQuestsIds.Where(id => quest.Id == id) select quest);

            List<ClientQuestInfo> available = GetAvailableQuestInfos();

            if (questsToTrack.Count < 1 && available.Count < 1)
            {
                Hide();
                return;
            }

            bool zh = string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);
            string goCue = zh ? " [寻路]" : " [Go]";
            string detailCue = zh ? "详情" : "Info";
            Color detailColour = Color.FromArgb(222, 202, 146);

            _titleLabel.Text = zh ? "任务追踪" : "Quest Tracking";
            _advancedButton.Text = zh ? "进阶" : "Adv";
            UpdateAdvancedButton();

            int y = 0;

            for (int i = 0; i < questsToTrack.Count; i++)
            {
                ClientQuestProgress tracked = questsToTrack[i];
                var questRef = tracked;

                MirLabel questNameLabel = new MirLabel
                {
                    Text = tracked.QuestInfo.Name + goCue,
                    AutoSize = true,
                    BackColour = Color.Transparent,
                    Font = QuestFont,
                    ForeColour = Color.LimeGreen,
                    Location = new Point(5, HeaderHeight + 2 + y),
                    OutLine = true,
                    Parent = this,
                    Visible = true,
                };
                questNameLabel.Click += (o, e) => GameScene.Scene?.AutoPilot?.StartQuestAutoPilot(questRef);
                questNameLabel.MouseEnter += (o, e) => questNameLabel.ForeColour = Color.Gold;
                questNameLabel.MouseLeave += (o, e) => questNameLabel.ForeColour = Color.LimeGreen;

                TaskLines.Add(questNameLabel);

                // Per-quest pill that opens the full quest detail panel.
                MirLabel detailButton = new MirLabel
                {
                    Text = detailCue,
                    AutoSize = true,
                    BackColour = Color.Transparent,
                    Font = QuestFont,
                    ForeColour = detailColour,
                    Location = new Point(PanelWidth - 36, HeaderHeight + 2 + y),
                    OutLine = true,
                    Parent = this,
                    Visible = true,
                };
                detailButton.Click += (o, e) => GameScene.Scene?.QuestDetailDialog?.DisplayQuestDetails(questRef);
                detailButton.MouseEnter += (o, e) => detailButton.ForeColour = Color.Gold;
                detailButton.MouseLeave += (o, e) => detailButton.ForeColour = detailColour;

                TaskLines.Add(detailButton);

                foreach (string questToTrack in tracked.TaskList)
                {
                    y += 17;

                    string trackedQuest = questToTrack;
                    MirLabel questTaskLabel = new MirLabel
                    {
                        Text = FormatTaskLine(trackedQuest, tracked),
                        AutoSize = true,
                        BackColour = Color.Transparent,
                        Font = QuestFont,
                        ForeColour = Color.White,
                        Location = new Point(25, HeaderHeight + 2 + y),
                        OutLine = true,
                        Parent = this,
                        Visible = true,
                    };
                    questTaskLabel.Click += (o, e) => GameScene.Scene?.AutoPilot?.StartQuestTaskAutoPilot(questRef, trackedQuest);
                    questTaskLabel.MouseEnter += (o, e) => questTaskLabel.ForeColour = Color.Gold;
                    questTaskLabel.MouseLeave += (o, e) => questTaskLabel.ForeColour = Color.White;

                    TaskLines.Add(questTaskLabel);
                }

                if (i >= 5) break;

                y += 32;
            }

            // 可接任务 section: level/class-appropriate quests that can be picked
            // up. Clicking routes to the quest's NPC (accept happens at the NPC).
            if (available.Count > 0)
            {
                y += 4;

                MirLabel availHeader = new MirLabel
                {
                    Text = zh ? "可接任务" : "Available Quests",
                    AutoSize = true,
                    BackColour = Color.Transparent,
                    Font = QuestFont,
                    ForeColour = Color.FromArgb(250, 216, 120),
                    Location = new Point(5, HeaderHeight + 2 + y),
                    OutLine = true,
                    Parent = this,
                    Visible = true,
                };
                TaskLines.Add(availHeader);

                int shown = 0;
                // Keep the panel on-screen: rows must fit above the bottom edge.
                int maxBottom = Settings.ScreenHeight - 8;
                foreach (ClientQuestInfo info in available)
                {
                    if (shown >= 6) break;
                    if (HeaderHeight + 2 + y + 24 > maxBottom) break;
                    y += 17;

                    ClientQuestInfo captured = info;
                    MirLabel availRow = new MirLabel
                    {
                        Text = $"Lv{info.MinLevelNeeded} {info.Name}",
                        AutoSize = true,
                        BackColour = Color.Transparent,
                        Font = QuestFont,
                        ForeColour = Color.FromArgb(255, 196, 120),
                        Location = new Point(25, HeaderHeight + 2 + y),
                        OutLine = true,
                        Parent = this,
                        Visible = true,
                    };
                    availRow.Click += (o, e) =>
                    {
                        var progress = new ClientQuestProgress { Id = captured.Index, QuestInfo = captured };
                        GameScene.Scene?.AutoPilot?.StartQuestAutoPilot(progress);
                    };
                    availRow.MouseEnter += (o, e) => availRow.ForeColour = Color.Gold;
                    availRow.MouseLeave += (o, e) => availRow.ForeColour = Color.FromArgb(255, 196, 120);

                    TaskLines.Add(availRow);
                    shown++;
                }

                if (available.Count > shown)
                {
                    y += 17;
                    TaskLines.Add(new MirLabel
                    {
                        Text = zh ? $"…还有 {available.Count - shown} 个" : $"…{available.Count - shown} more",
                        AutoSize = true,
                        BackColour = Color.Transparent,
                        Font = QuestFont,
                        ForeColour = Color.FromArgb(150, 150, 150),
                        Location = new Point(25, HeaderHeight + 2 + y),
                        OutLine = true,
                        Parent = this,
                        Visible = true,
                    });
                }
            }

            // Pad the bottom for the last label (~16px) and clamp to the screen.
            Size = new Size(PanelWidth, Math.Min(HeaderHeight + 2 + y + 20, Settings.ScreenHeight - 8 - Location.Y));

            Show();
        }

        /// <summary>
        /// Quests the character can currently accept: right level/class, not
        /// taken, not completed, its prerequisite quest done, and bound to an
        /// NPC we can route to. Shared with the big-map quest markers.
        /// </summary>
        internal static List<ClientQuestInfo> GetAvailableQuestInfos()
        {
            var result = new List<ClientQuestInfo>();
            var user = MapObject.User;
            if (user == null) return result;

            var taken = new HashSet<int>();
            foreach (ClientQuestProgress q in user.CurrentQuests) taken.Add(q.Id);
            List<int> completed = user.CompletedQuests;

            foreach (ClientQuestInfo info in GameScene.QuestInfoList)
            {
                if (info == null || info.NPCIndex == 0) continue;
                if (taken.Contains(info.Index) || completed.Contains(info.Index)) continue;
                if (!CanAcceptQuest(info)) continue;
                result.Add(info);
            }

            result.Sort((a, b) => a.MinLevelNeeded.CompareTo(b.MinLevelNeeded));
            return result;
        }

        /// <summary>Level/class/prerequisite gate, mirroring NPCObject.CanAccept.</summary>
        internal static bool CanAcceptQuest(ClientQuestInfo quest)
        {
            var user = MapObject.User;
            if (user == null) return false;

            if (quest.MinLevelNeeded > user.Level || quest.MaxLevelNeeded < user.Level)
                return false;

            if (!quest.ClassNeeded.HasFlag(RequiredClass.None))
            {
                RequiredClass needed;
                switch (user.Class)
                {
                    case MirClass.Warrior: needed = RequiredClass.Warrior; break;
                    case MirClass.Wizard: needed = RequiredClass.Wizard; break;
                    case MirClass.Taoist: needed = RequiredClass.Taoist; break;
                    case MirClass.Assassin: needed = RequiredClass.Assassin; break;
                    case MirClass.Archer: needed = RequiredClass.Archer; break;
                    default: return false;
                }
                if (!quest.ClassNeeded.HasFlag(needed)) return false;
            }

            return quest.QuestNeeded <= 0 || user.CompletedQuests.Contains(quest.QuestNeeded);
        }

        public void AddQuest(ClientQuestProgress quest, bool New = false)
        {
            if (TrackedQuestsIds.Any(d => d == quest.Id) || TrackedQuestsIds.Count >= 5) return;

            TrackedQuestsIds.Add(quest.Id);

            DisplayQuests();
            if (!New)
                UpdateTrackedQuests();
        }

        public void RemoveQuest(ClientQuestProgress quest)
        {
            TrackedQuestsIds.Remove(quest.Id);

            DisplayQuests();
            UpdateTrackedQuests();
        }

        public void UpdateTrackedQuests()
        {
            for (int j = 0; j < Settings.TrackedQuests.Length; j++)
            {
                if (TrackedQuestsIds.Count > 0 && j < TrackedQuestsIds.Count)
                {
                    Settings.TrackedQuests[j] = TrackedQuestsIds[j];
                    continue;
                }
                Settings.TrackedQuests[j] = -1;
            }

            Settings.SaveTrackedQuests(GameScene.User.Name);
        }

    }

    //Sub controls
    public sealed class QuestRow : MirControl
    {
        public ClientQuestProgress Quest;
        public MirLabel NameLabel, RequirementLabel;
        public MirImageControl SelectedImage, IconImage;

        public bool Selected = false;

        public QuestRow()
        {
            Sound = SoundList.ButtonA;
            Size = new Size(200, 17);

            BeforeDraw += QuestRow_BeforeDraw;

            SelectedImage = new MirImageControl
            {
                Index = 956,
                Library = Libraries.Prguse,
                Location = new Point(25, 0),
                Parent = this,
                Visible = false
            };

            IconImage = new MirImageControl
            {
                Index = 0,
                Library = Libraries.Prguse,
                Location = new Point(3, 0),
                Parent = this,
                Visible = false
            };

            RequirementLabel = new MirLabel
            {
                Location = new Point(20, 0),
                Size = new Size(178, 17),
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
            };

            NameLabel = new MirLabel
            {
                Location = new Point(60, 0),
                Size = new Size(140, 17),
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
            };

            UpdateInterface();
        }

        void QuestRow_BeforeDraw(object sender, EventArgs e)
        {
            UpdateInterface();
        }

        public void UpdateInterface()
        {
            if (Quest == null) return;

            int iconTypeOffset = (int)Quest.Icon > 3 ? 15 : 0;

            IconImage.Index = 961 + (int)Quest.Icon + iconTypeOffset;
            IconImage.Visible = true;

            NameLabel.Text = Quest.QuestInfo.Name;
            RequirementLabel.Text = Quest.QuestInfo.MinLevelNeeded > 0 ? "Lv " + Quest.QuestInfo.MinLevelNeeded : "";

            SelectedImage.Visible = Selected;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Quest = null;
            NameLabel = null;
            RequirementLabel = null;
            SelectedImage = null;
            IconImage = null;

            Selected = false;
        }
    }
    public sealed class QuestMessage : MirControl
    {
        public ClientQuestProgress Quest;
        public MirButton ScrollUpButton, ScrollDownButton, PositionBar;

        private static readonly Regex C = new Regex(@"{(.*?/.*?)}");

        private readonly List<MirRichTextLine> _richLines = new List<MirRichTextLine>();

        public int TopLine;
        public int BottomLine;
        public int LineCount = 10;
        public bool DisplayProgress;

        public int PosX, PosMinY, PosMaxY;

        public Font Font = new Font(Settings.FontName, 8F);
        public List<string> CurrentLines = new List<string>();

        private const string AutoPilotLinePrefix = "\u0001AUTOPILOT:";

        private static string TaskTitle => GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Tasks);
        private static string ProgressTitle => GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Progress);
        private static string ReturnTitle => GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.QuestReturn);
        private static string TimeLimitTitle => GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.TimeLimit);

        public QuestMessage(MirButton scrollUpButton, MirButton scrollDownButton, MirButton positionBar, int lineCount, bool displayProgress = false)
        {
            ScrollUpButton = scrollUpButton;
            ScrollDownButton = scrollDownButton;
            PositionBar = positionBar;
            DisplayProgress = displayProgress;

            MouseWheel += QuestMessage_MouseWheel;
            PositionBar.OnMoving += PositionBar_OnMoving;

            LineCount = lineCount;

            PosX = PositionBar.Location.X;
            PosMinY = PositionBar.Location.Y;
            PosMaxY = PositionBar.Location.Y;

            ScrollUpButton.Click += (o, e) =>
            {
                if (TopLine <= 0) return;

                TopLine--;

                NewText(CurrentLines, false);
                UpdatePositionBar();
            };

            ScrollDownButton.Click += (o, e) =>
            {
                if (TopLine + LineCount >= CurrentLines.Count) return;

                TopLine++;

                NewText(CurrentLines, false);
                UpdatePositionBar();
            };

            AfterDraw += QuestMessage_AfterDraw;

        }

        private void QuestMessage_AfterDraw(object sender, EventArgs e)
        {
            if (Quest == null || CurrentLines.Count < 1) return;

            int adjust = 0;

            for (int i = TopLine; i < BottomLine; i++)
            {
                if (i != 0 && CurrentLines[i] != TaskTitle && CurrentLines[i] != ProgressTitle && CurrentLines[i] != ReturnTitle && CurrentLines[i]  != TimeLimitTitle) continue;

                Libraries.Prguse.Draw(919, new Point(DisplayLocation.X + 5, DisplayLocation.Y + 5 + (i - TopLine) * 15 + adjust), Color.White);

                adjust += 5;
            }
        }

        private void QuestMessage_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (TopLine == 0 && count >= 0) return;
            if (TopLine == CurrentLines.Count - 1 && count <= 0) return;
            if (CurrentLines.Count <= LineCount) return;

            TopLine -= count;

            if (TopLine < 0) TopLine = 0;
            if (TopLine + LineCount > CurrentLines.Count - 1) TopLine = CurrentLines.Count - LineCount;

            NewText(CurrentLines, false);

            UpdatePositionBar();
        }

        private void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int x = PosX;
            int y = PositionBar.Location.Y;

            if (y >= PosMaxY) y = PosMaxY;
            if (y <= PosMinY) y = PosMinY;

            int location = y - PosMinY;
            int interval = (PosMaxY - PosMinY) / (CurrentLines.Count - LineCount);

            double yPoint = (double)location / interval;

            TopLine = Convert.ToInt16(Math.Floor(yPoint));

            PositionBar.Location = new Point(x, y);

            NewText(CurrentLines, false);
        }

        private void UpdatePositionBar()
        {
            if (CurrentLines.Count <= LineCount)
            {
                PositionBar.Visible = false;
                return;
            }

            PositionBar.Visible = true;

            int interval = (PosMaxY - PosMinY) / (CurrentLines.Count - LineCount);

            int x = PosX;
            int y = PosMinY + (TopLine * interval);

            if (y >= PosMaxY) y = PosMaxY;
            if (y <= PosMinY) y = PosMinY;


            PositionBar.Location = new Point(x, y);
        }

        public void UpdateQuest(ClientQuestProgress quest)
        {
            Quest = quest;

            CurrentLines.Clear();

            //add quest title at the beginning
            CurrentLines.Insert(0, Quest.QuestInfo.Name);

            if (Quest.Taken && !Quest.QuestInfo.SameFinishNPC && Quest.QuestInfo.CompletionDescription.Count > 0 && GameScene.Scene.QuestListDialog.CurrentNPCID == Quest.QuestInfo.FinishNPCIndex)
            {
                foreach (var line in Quest.QuestInfo.CompletionDescription)
                {
                    CurrentLines.Add(line);
                }
            }
            else
            {
                foreach (var line in Quest.QuestInfo.Description)
                {
                    CurrentLines.Add(line);
                }

                AdjustDescription();
            }

            NewText(CurrentLines);
        }

        private void AdjustDescription()
        {
            if (Quest.QuestInfo.TaskDescription.Count > 0)
            {
                CurrentLines.Add(" ");
                CurrentLines.Add(TaskTitle);
                foreach (string task in Quest.QuestInfo.TaskDescription)
                {
                    CurrentLines.Add(task);
                }
            }

            if (Quest.QuestInfo.ReturnDescription.Count > 0)
            {
                CurrentLines.Add(" ");

                CurrentLines.Add(ReturnTitle);

                foreach (string questgiver in Quest.QuestInfo.ReturnDescription)
                {
                    CurrentLines.Add(QuestTrackingDialog.FormatTaskLine(questgiver, Quest));
                }
            }

            if (Quest.QuestInfo.TimeLimitInSeconds > 0)
            {
                CurrentLines.Add(" ");
                CurrentLines.Add(TimeLimitTitle);
                CurrentLines.Add(Functions.PrintTimeSpanFromSeconds(Quest.QuestInfo.TimeLimitInSeconds, true));
            }

            if (Quest.Taken && Quest.TaskList.Count > 0 && DisplayProgress)
            {
                CurrentLines.Add(" ");

                CurrentLines.Add(ProgressTitle);

                foreach (string task in Quest.TaskList)
                {
                    CurrentLines.Add(task);
                }
            }

            if (Quest?.QuestInfo != null &&
                GameScene.Scene?.AutoPilot != null &&
                GameScene.Scene.AutoPilot.TryGetQuestActionSummary(Quest, out string actionTarget))
            {
                bool zh = string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);
                string label = zh ? $"[前往] {actionTarget}" : $"[Go] {actionTarget}";
                CurrentLines.Add(" ");
                CurrentLines.Add(AutoPilotLinePrefix + label);
            }
        }

        private void NewText(List<string> lines, bool resetIndex = true)
        {
            if (resetIndex)
            {
                TopLine = 0;
                CurrentLines = lines;
                UpdatePositionBar();
            }

            foreach (MirRichTextLine line in _richLines)
                line.Dispose();
            _richLines.Clear();

            int adjust = 0;

            BottomLine = lines.Count > LineCount ? ((LineCount + TopLine) > lines.Count ? lines.Count : (LineCount + TopLine)) : lines.Count;

            int progressHeaderIndex = lines.IndexOf(ProgressTitle);

            for (int i = TopLine; i < BottomLine; i++)
            {
                Font font = Font;
                Color fontColor = Color.White;
                bool title = false;

                if (i == 0 || lines[i] == TaskTitle || lines[i] == ProgressTitle || lines[i] == ReturnTitle || lines[i] == TimeLimitTitle)
                {
                    font = new Font(Settings.FontName, 10F, FontStyle.Bold);
                    title = true;

                    if (i == 0)
                    {
                        fontColor = Color.Yellow;
                    }
                }

                int lineY = (i - TopLine) * 15 + adjust;
                int lineX = title ? 15 : 0;

                if (title)
                    adjust += 5;

                if (i >= lines.Count || string.IsNullOrEmpty(lines[i]))
                    continue;

                string currentLine = lines[i];

                // Direct one-click quest auto-pilot action line
                if (currentLine.StartsWith(AutoPilotLinePrefix, StringComparison.Ordinal))
                {
                    string actionLabel = currentLine.Substring(AutoPilotLinePrefix.Length);
                    var capturedQuest = Quest;
                    var actionLineControl = new MirRichTextLine
                    {
                        Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                        OutLine = true,
                        Visible = true,
                        Parent = this,
                        Size = new Size(Math.Max(1, Size.Width - lineX), 20),
                        Location = new Point(lineX, lineY),
                    };
                    actionLineControl.MouseWheel += QuestMessage_MouseWheel;
                    actionLineControl.SetSpans(new List<RichTextSpan>
                    {
                        new RichTextSpan
                        {
                            Text = actionLabel,
                            Color = Color.LimeGreen,
                            HoverColor = Color.Yellow,
                            PressedColor = Color.Orange,
                            Sound = SoundList.ButtonC,
                            LinkTag = "AUTOPILOT:QUEST",
                            OnClick = () =>
                            {
                                if (capturedQuest != null)
                                    GameScene.Scene?.AutoPilot?.StartQuestAutoPilot(capturedQuest);
                            },
                        }
                    });
                    _richLines.Add(actionLineControl);
                    continue;
                }

                bool isProgressTaskLine = progressHeaderIndex >= 0 && i > progressHeaderIndex &&
                    !string.IsNullOrWhiteSpace(currentLine) && !title;

                var matchList = new List<Match>();
                matchList.AddRange(C.Matches(currentLine).Cast<Match>());
                matchList.AddRange(NPCDialog.MonsterLink.Matches(currentLine).Cast<Match>());
                matchList.AddRange(NPCDialog.NPCLink.Matches(currentLine).Cast<Match>());
                matchList.AddRange(NPCDialog.ItemLink.Matches(currentLine).Cast<Match>());

                var spans = new List<RichTextSpan>();
                int cursor = 0;

                foreach (Match match in matchList.OrderBy(o => o.Index))
                {
                    if (match.Index < cursor)
                        continue;

                    if (match.Index > cursor)
                        spans.Add(new RichTextSpan { Text = currentLine.Substring(cursor, match.Index - cursor), Color = fontColor });

                    string linkType = null;
                    if (NPCDialog.MonsterLink.IsMatch(match.Value))
                        linkType = "MONSTER";
                    else if (NPCDialog.NPCLink.IsMatch(match.Value))
                        linkType = "NPC";
                    else if (NPCDialog.ItemLink.IsMatch(match.Value))
                        linkType = "ITEM";

                    if (linkType != null)
                    {
                        string linkIdx = match.Groups["idx"].Captures.Count > 0 ? match.Groups["idx"].Captures[0].Value : match.Groups["idx"].Value;
                        string providedName = match.Groups["name"].Success ? match.Groups["name"].Captures[0].Value : null;
                        string displayName = NPCDialog.GetDisplayNameForLink(linkType, linkIdx, providedName);
                        if (string.IsNullOrEmpty(displayName))
                            displayName = $"LINK_{linkIdx}";

                        string capturedType = linkType;
                        string capturedIdx = linkIdx;
                        string capturedDisplay = displayName;
                        Action linkClick = null;
                        if (capturedType == "NPC" && int.TryParse(capturedIdx, out int parsedNpcIdx))
                        {
                            linkClick = () => GameScene.Scene?.AutoPilot?.StartRouteToNpc(parsedNpcIdx, capturedDisplay);
                        }
                        else if (capturedType == "MONSTER" && int.TryParse(capturedIdx, out int parsedMobIdx))
                        {
                            linkClick = () => GameScene.Scene?.AutoPilot?.StartRouteToMonster(parsedMobIdx, capturedDisplay);
                        }

                        spans.Add(new RichTextSpan
                        {
                            Text = displayName,
                            Color = Color.Cyan,
                            HoverColor = Color.Yellow,
                            PressedColor = Color.Orange,
                            Sound = linkClick != null ? SoundList.ButtonC : SoundList.None,
                            LinkTag = $"{capturedType}:{capturedIdx}",
                            OnClick = linkClick,
                            OnMouseEnter = anchor => NPCDialog.ShowTooltipForLink(capturedType, capturedIdx, anchor),
                            OnMouseLeave = NPCDialog.HideTooltipForLink,
                        });
                    }
                    else if (C.IsMatch(match.Value))
                    {
                        string[] values = match.Groups[1].Captures[0].Value.Split('/');
                        string spanText = values[0];
                        string colorName = values.Length > 1 ? values[1].Trim() : string.Empty;
                        Color spanColor = !string.IsNullOrEmpty(colorName) ? ColorCompat.FromName(colorName) : fontColor;

                        Action spanClick = null;
                        string linkTag = null;
                        var autoPilot = GameScene.Scene?.AutoPilot;

                        if (autoPilot != null)
                        {
                            bool isNpcTag = colorName.Equals("LimeGreen", StringComparison.OrdinalIgnoreCase);
                            bool isMobTag = colorName.Equals("Crimson", StringComparison.OrdinalIgnoreCase);

                            if (isNpcTag && autoPilot.TryResolveNpcTarget(spanText, Quest, out int npcMap, out Point npcLoc, out uint npcObjId, out string npcDisplay))
                            {
                                int cMap = npcMap;
                                Point cLoc = npcLoc;
                                uint cObjId = npcObjId;
                                string cName = npcDisplay;
                                linkTag = $"AUTOPILOT_NPC:{spanText}";
                                spanClick = () => GameScene.Scene?.AutoPilot?.StartRouteToNpcAt(cMap, cLoc, cObjId, cName);
                            }
                            else if (isNpcTag && Quest?.QuestInfo != null)
                            {
                                uint fallbackNpcId = Quest.QuestInfo.FinishNPCIndex != 0 ? Quest.QuestInfo.FinishNPCIndex : Quest.QuestInfo.NPCIndex;
                                if (fallbackNpcId != 0)
                                {
                                    uint cObjId = fallbackNpcId;
                                    string cName = spanText;
                                    linkTag = $"AUTOPILOT_NPC:{spanText}";
                                    spanClick = () => GameScene.Scene?.AutoPilot?.StartRouteToNpcByObjectId(cObjId, cName);
                                }
                            }
                            else if (isMobTag && autoPilot.TryResolveMonsterTarget(spanText, out int mobIdx, out string mobName))
                            {
                                int cMobIdx = mobIdx;
                                string cMobName = mobName;
                                linkTag = $"AUTOPILOT_MONSTER:{spanText}";
                                spanClick = () => GameScene.Scene?.AutoPilot?.StartRouteToMonster(cMobIdx, cMobName);
                            }
                        }

                        spans.Add(new RichTextSpan
                        {
                            Text = spanText,
                            Color = spanColor,
                            HoverColor = spanClick != null ? Color.Yellow : (Color?)null,
                            PressedColor = spanClick != null ? Color.Orange : (Color?)null,
                            Sound = spanClick != null ? SoundList.ButtonC : SoundList.None,
                            LinkTag = linkTag,
                            OnClick = spanClick,
                        });
                    }

                    cursor = match.Index + match.Length;
                }

                if (cursor < currentLine.Length)
                {
                    string tailText = currentLine.Substring(cursor);
                    if (isProgressTaskLine && spans.Count == 0 && Quest != null)
                    {
                        var capturedQuest = Quest;
                        spans.Add(new RichTextSpan
                        {
                            Text = tailText,
                            Color = Color.LimeGreen,
                            HoverColor = Color.Yellow,
                            PressedColor = Color.Orange,
                            Sound = SoundList.ButtonC,
                            LinkTag = "AUTOPILOT:PROGRESS",
                            OnClick = () => GameScene.Scene?.AutoPilot?.StartQuestAutoPilot(capturedQuest),
                        });
                    }
                    else
                    {
                        spans.Add(new RichTextSpan { Text = tailText, Color = fontColor });
                    }
                }

                var lineControl = new MirRichTextLine
                {
                    Font = font,
                    OutLine = true,
                    Visible = true,
                    Parent = this,
                    Size = new Size(Math.Max(1, Size.Width - lineX), 20),
                    Location = new Point(lineX, lineY),
                };
                lineControl.MouseWheel += QuestMessage_MouseWheel;
                lineControl.SetSpans(spans);
                _richLines.Add(lineControl);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Quest = null;
            ScrollUpButton = null;
            ScrollDownButton = null;
            PositionBar = null;

            CurrentLines.Clear();
        }
    }
    public sealed class QuestRewards : MirControl
    {
        private readonly MirLabel _goldLabel,  _expLabel, _creditLabel;

        public ClientQuestProgress Quest;

        public int SelectedItemIndex = -1;
        public ItemInfo SelectedItem = null;

        public static QuestCell[] FixedItems = new QuestCell[5];
        public static QuestCell[] SelectItems = new QuestCell[5];

        public QuestRewards()
        {
            _expLabel = new MirLabel
            {
                Size = new Size(75, 20),
                Location = new Point(40, 0),
                Parent = this
            };

            _goldLabel = new MirLabel
            {
                Size = new Size(75, 20),
                Parent = this
            };

            _creditLabel = new MirLabel
            {
                Size = new Size(75, 20),
                Location = new Point(60, 0),
                Parent = this
            };

            BeforeDraw += QuestReward_BeforeDraw;
        }

        public void UpdateRewards(ClientQuestProgress quest)
        {
            Quest = quest;

            CleanRewards();
            UpdateInterface();
            Redraw();
        }

        void QuestReward_BeforeDraw(object sender, EventArgs e)
        {

            if (Quest == null) return;

            ClientQuestInfo quest = Quest.QuestInfo;

            int goldXOffset = 0;
            int creditXOffset = 0;

            if (quest.RewardExp > 0)
                Libraries.Prguse.Draw(966, DisplayLocation.X + 10, DisplayLocation.Y + 2);
            else
            {
                goldXOffset = -90;
                creditXOffset -= 90;
            }
                

            if (quest.RewardGold > 0)
                Libraries.Prguse.Draw(965, DisplayLocation.X + 100 + goldXOffset, DisplayLocation.Y + 2);
            else
            {
                creditXOffset -= 90;
            }

            if (quest.RewardCredit > 0)
                Libraries.Prguse.Draw(2447, DisplayLocation.X + 190 + creditXOffset, DisplayLocation.Y + 2);

            Libraries.Title.Draw(17, DisplayLocation.X + 20, DisplayLocation.Y + 66);
        }


        public void CleanRewards()
        {
            foreach (QuestCell item in SelectItems.Where(item => item != null))
            {
                item.Dispose();
            }

            foreach (QuestCell item in FixedItems.Where(item => item != null))
            {
                item.Dispose();
            }

            SelectedItemIndex = -1;
            SelectedItem = null;
        }

        public void UpdateInterface()
        {
            ClientQuestInfo quest = Quest.QuestInfo;

            _goldLabel.Visible = false;
            _expLabel.Visible = false;
            _creditLabel.Visible = false;

            int goldXOffset = 0;
            int creditXOffset = 0;

            if (quest.RewardExp > 0)
            {
                _expLabel.Text = quest.RewardExp.ToString();
                _expLabel.Visible = true;
            }
            else
            {
                goldXOffset = -90;
                creditXOffset -= 90;
            }

            if (quest.RewardGold > 0)
            {
                _goldLabel.Text = quest.RewardGold.ToString();
                _goldLabel.Location = new Point(120 + goldXOffset, 0);
                _goldLabel.Visible = true;
            }
            else
            {
                creditXOffset -= 90;
            }

            if (quest.RewardCredit > 0)
            {
                _creditLabel.Text = quest.RewardCredit.ToString();
                _creditLabel.Location = new Point(210 + creditXOffset, 0);
                _creditLabel.Visible = true;
            }


            if (quest.RewardsFixedItem.Count > 0)
            {
                //var fixedRewards = FilterRewards(quest.RewardsFixedItem);

                for (int i = 0; i < FixedItems.Length; i++)
                {
                    if (i >= quest.RewardsFixedItem.Count) break;

                    FixedItems[i] = new QuestCell
                    {
                        Item = quest.RewardsFixedItem[i].Item,
                        Count = quest.RewardsFixedItem[i].Count,
                        Parent = this,
                        Location = new Point(i * 45 + 15, 24),
                        Fixed = true
                    };
                }
            }

            if (quest.RewardsSelectItem.Count > 0)
            {
                var selRewards = FilterRewards(quest.RewardsSelectItem);

                for (int i = 0; i < SelectItems.Length; i++)
                {
                    if (i >= selRewards.Count) break;

                    SelectItems[i] = new QuestCell
                    {
                        Item = selRewards[i].Item,
                        Count = selRewards[i].Count,
                        Parent = this,
                        Location = new Point(i * 45 + 15, 89),
                    };
                    SelectItems[i].Click += (o, e) =>
                    {
                        foreach (var itm in SelectItems)
                        {
                            if (itm == null) continue;

                            if (itm == o)
                            {
                                itm.Selected = true;
                                SelectedItem = itm.Item;
                                SelectedItemIndex = FindSelectedItemIndex();
                            }
                            else
                                itm.Selected = false;
                        }

                        Redraw();
                    };
                }
            }
        }

        public List<QuestItemReward> FilterRewards(List<QuestItemReward> rewardItems)
        {
            List<QuestItemReward> filteredRewards = new List<QuestItemReward>();

            //Only display same sex items
            foreach (var reward in rewardItems)
            {
                ItemInfo item = reward.Item;

                switch (MapObject.User.Gender)
                {
                    case MirGender.Male:
                        if (!item.RequiredGender.HasFlag(RequiredGender.Male)) continue;
                        break;
                    case MirGender.Female:
                        if (!item.RequiredGender.HasFlag(RequiredGender.Female)) continue;
                        break;
                }

                filteredRewards.Add(reward);
            }

            return filteredRewards;
        }

        public int FindSelectedItemIndex()
        {
            int selectedItemIndex = 0;
            if (SelectedItem == null) return selectedItemIndex;

            for (int i = 0; i < Quest.QuestInfo.RewardsSelectItem.Count; i++)
            {
                ItemInfo item = Quest.QuestInfo.RewardsSelectItem[i].Item;

                if (item == null || SelectedItem != item) continue;

                selectedItemIndex = i;
            }

            return selectedItemIndex;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Quest = null;

            foreach (QuestCell cell in FixedItems.Where(cell => cell != null && !cell.IsDisposed))
            {
                cell.Dispose();
            }

            foreach (QuestCell cell in SelectItems.Where(cell => cell != null && !cell.IsDisposed))
            {
                cell.Dispose();
            }
        }

    }
    public sealed class QuestCell : MirControl
    {
        public ItemInfo Item;
        public UserItem ShowItem;
        public ushort Count;

        public bool Selected;
        public bool Fixed;

        private MirLabel CountLabel { get; set; }

        public QuestCell()
        {
            Size = new Size(32, 32);
        }

        protected override void OnMouseEnter()
        {
            base.OnMouseEnter();

            if (ShowItem == null) ShowItem = new UserItem(Item) { MaxDura = Item.Durability, CurrentDura = Item.Durability };

            GameScene.Scene.CreateItemLabel(ShowItem);
        }
        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            GameScene.Scene.DisposeItemLabel();
            GameScene.HoverItem = null;
            ShowItem = null;
        }

        protected internal override void DrawControl()
        {
            if (Item == null) return;

            Size size = Libraries.Items.GetTrueSize(Item.Image);
            Point offSet = new Point((40 - size.Width) / 2, (32 - size.Height) / 2);

            CreateDisposeLabel();

            if (Fixed)
            {
                Libraries.Prguse.Draw(989, DisplayLocation.X, DisplayLocation.Y - 1);
            }
            else if (Selected)
            {
                Libraries.Prguse.Draw(979, DisplayLocation.X, DisplayLocation.Y - 5);
            }

            Libraries.Items.Draw(Item.Image, offSet.X + DisplayLocation.X, offSet.Y + DisplayLocation.Y);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Item = null;
            ShowItem = null;

            DisposeCountLabel();
        }

        private void CreateDisposeLabel()
        {
            if (Count <= 1)
            {
                DisposeCountLabel();
                return;
            }

            if (CountLabel == null || CountLabel.IsDisposed)
            {
                CountLabel = new MirLabel
                {
                    AutoSize = true,
                    ForeColour = Color.Yellow,
                    NotControl = true,
                    OutLine = false,
                    Parent = this,
                };
            }

            CountLabel.Text = Count.ToString("###0");
            CountLabel.Location = new Point(Size.Width - CountLabel.Size.Width + 8, Size.Height - CountLabel.Size.Height);
        }
        private void DisposeCountLabel()
        {
            if (CountLabel != null && !CountLabel.IsDisposed)
                CountLabel.Dispose();
            CountLabel = null;
        }
    }


    public sealed class QuestGroupQuestItem : MirControl
    {
        public string Group = string.Empty;
        public List<ClientQuestProgress> Quests = new List<ClientQuestProgress>();

        public bool Expanded = true;
        public int SizeY = 15;

        private readonly MirButton _expandButton;
        private readonly MirLabel _groupLabel;
        private readonly List<QuestSingleQuestItem> _tasks = new List<QuestSingleQuestItem>();

        public event EventHandler ExpandedChanged;
        private void OnExpandedChanged()
        {
            if (ExpandedChanged != null)
                ExpandedChanged.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler SelectedQuestChanged;
        private void OnSelectedQuestChanged(object ob)
        {
            if (SelectedQuestChanged != null)
                SelectedQuestChanged.Invoke(ob, EventArgs.Empty);
        }

        public QuestGroupQuestItem(string group, List<ClientQuestProgress> quests, bool expanded)
        {
            Group = group;
            Quests = quests;
            Expanded = expanded;

            _expandButton = new MirButton
            {
                Index = Expanded ? 917 : 918,
                Library = Libraries.Prguse,
                Parent = this,
                Size = new Size(16, 14),
                Location = new Point(0, 0),
                Sound = SoundList.ButtonA
            };
            _expandButton.Click += (o, e) => ChangeExpand();

            _groupLabel = new MirLabel
            {
                Text = Group,
                AutoSize = true,
                Parent = this,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.LimeGreen,
                Location = new Point(18, 0),
                Visible = true,
            };

            for (int i = 0; i < Quests.Count; i++)
            {
                bool Track = Settings.TrackedQuests.Contains(Quests[i].Id) ? true : false;
                QuestSingleQuestItem singleQuest = new QuestSingleQuestItem(Quests[i])
                {
                    Parent = this,
                    Location = new Point(18, (15 * (i + 1))),
                    Size = new Size(280, 15),
                    Visible = Expanded
                };
                singleQuest.SelectedQuestChanged += (o, e) => OnSelectedQuestChanged(o);

                _tasks.Add(singleQuest);

                if (Expanded)
                    SizeY += 15;
            }

            Size = new Size(280, SizeY);
        }

        public void UpdatePositions()
        {
            SizeY = 15;

            foreach (var singleTask in _tasks)
            {
                singleTask.Visible = Expanded;

                if (Expanded) SizeY += 15;
            }

            Size = new Size(280, SizeY);
        }

        public void ClearTasks()
        {
            foreach (QuestSingleQuestItem task in _tasks)
            {
                task.Dispose();
            }
            _tasks.Clear();
        }

        public void DeselectQuests()
        {
            foreach (QuestSingleQuestItem task in _tasks)
            {
                task.Selected = false;
            }
        }

        private void ChangeExpand()
        {
            Expanded = !Expanded;

            _expandButton.Index = Expanded ? 917 : 918;

            UpdatePositions();

            OnExpandedChanged();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Group = string.Empty;
            Quests.Clear();

            _expandButton.Dispose();
            _groupLabel.Dispose();

            ClearTasks();
        }
    }
    public sealed class QuestSingleQuestItem : MirControl
    {
        private MirLabel _questLabel, _stateLabel;
        private readonly MirImageControl _selectedImage;

        public ClientQuestProgress Quest;

        public bool Selected;
        public bool TrackQuest;

        public event EventHandler SelectedQuestChanged;
        private void OnSelectedQuestChanged()
        {
            if (SelectedQuestChanged != null)
                SelectedQuestChanged.Invoke(this, EventArgs.Empty);
        }

        public QuestSingleQuestItem(ClientQuestProgress quest)
        {
            Quest = quest;
            Size = new Size(250, 15);
            TrackQuest = GameScene.Scene.QuestTrackingDialog.TrackedQuestsIds.Contains(quest.Id);

            string name = Quest.QuestInfo.Name;
            string level = string.Format("Lv{0}", Quest.QuestInfo.MinLevelNeeded);
            string state = quest.Completed ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Complete) : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InProgress);

            bool lowLevelQuest = (MapObject.User.Level - quest.QuestInfo.MinLevelNeeded) > 10;

            BeforeDraw += QuestTaskSingleItem_BeforeDraw;
            AfterDraw += QuestTaskSingleItem_AfterDraw;

            _selectedImage = new MirImageControl
            {
                Index = 956,
                Library = Libraries.Prguse,
                Location = new Point(-10, 0),
                Parent = this,
                Visible = false
            };

            _questLabel = new MirLabel
            {
                Text = string.Format("{0,-4} {1}", level, name),
                AutoSize = true,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = lowLevelQuest ? Color.Gray : quest.New ? Color.Yellow : Color.White,
                Parent = this,
                Location = new Point(0, 0),
                Sound = SoundList.ButtonA
            };

            _questLabel.Click += (o, e) =>
            {
                MouseEventArgs me = e as MouseEventArgs;

                if (me == null) return;

                switch (me.Button)
                {
                    case MouseButtons.Left:
                        GameScene.Scene.QuestDetailDialog.DisplayQuestDetails(Quest);
                        break;
                    case MouseButtons.Right:
                        {
                            if (TrackQuest)
                            {
                                GameScene.Scene.QuestTrackingDialog.RemoveQuest(Quest);
                            }
                            else
                            {
                                if (GameScene.Scene.QuestTrackingDialog.TrackedQuestsIds.Count >= 5) return;

                                GameScene.Scene.QuestTrackingDialog.AddQuest(Quest);
                            }

                            TrackQuest = !TrackQuest;
                        }
                        break;
                }

                OnSelectedQuestChanged();
            };

            _stateLabel = new MirLabel
            {
                Text = string.Format("{0}", state),
                AutoSize = true,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = lowLevelQuest ? Color.Gray : quest.New ? Color.Yellow : Color.White,
                Parent = this,
                Location = new Point(185, 0),
                Sound = SoundList.ButtonA
            };
        }

        void QuestTaskSingleItem_BeforeDraw(object sender, EventArgs e)
        {
            _selectedImage.Visible = Selected;
        }

        void QuestTaskSingleItem_AfterDraw(object sender, EventArgs e)
        {
            if (TrackQuest)
            {
                Libraries.Prguse.Draw(997, new Point(DisplayLocation.X - 15, DisplayLocation.Y), Color.White);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Quest = null;
            _questLabel.Dispose();
            _questLabel = null;
        }
    }

}
