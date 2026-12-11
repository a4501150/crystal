using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using Font = System.Drawing.Font;
using C = ClientPackets;
using S = ServerPackets;
using System.Diagnostics;

namespace Client.MirScenes.Dialogs
{
    public sealed class NPCDialog : MirWindowFrame
    {
        // @ is optional: scripts like BorderVillage/Pedlar.txt write
        // <Candle/candle> and expect the [@candle] section
        public static Regex R = new Regex(@"<((.*?)\/(\@?.*?))>");
        public static Regex C = new Regex(@"{((.*?)\/(.*?))}");
        public static Regex L = new Regex(@"\(((.*?)\/(.*?))\)");
        public static Regex B = new Regex(@"<<((.*?)\/(\@.*?))>>");

        // New regex patterns for NPC/Monster/Item linking (using IDX)
        public static Regex MonsterLink = new Regex(@"\[MONSTER:(?<idx>\d+)(\|(?<name>[^\]]+))?\]|<\$MONSTER:(?<idx>\d+)>", RegexOptions.IgnoreCase);
        public static Regex NPCLink = new Regex(@"\[NPC:(?<idx>\d+)(\|(?<name>[^\]]+))?\]|<\$NPC:(?<idx>\d+)>", RegexOptions.IgnoreCase);
        public static Regex ItemLink = new Regex(@"\[ITEM:(?<idx>\d+)(\|(?<name>[^\]]+))?\]|<\$ITEM:(?<idx>\d+)>", RegexOptions.IgnoreCase);

        public MirSkinButton CloseButton, UpButton, DownButton, PositionBar, QuestButton, HelpButton;
        public List<MirRichTextLine> RichLines;
        public List<BigButton> BigButtons;
        public BigButtonDialog BigButtonDialog;

        public MirLabel NameLabel;

        Font font = new Font(Settings.FontName, 9F);

        private static readonly HashSet<int> PendingMapInfoRequests = new HashSet<int>();

        public List<string> CurrentLines = new List<string>();
        private int _index = 0;
        public int MaximumLines = 12;

        // Tooltip control for linked objects
        private MirTooltipFrame _tooltipPanel;
        private MirImageControl _tooltipImage;
        private MirLabel _tooltipTitle;
        private MirLabel _tooltipContent;
        private MirSectionHeader _dialogSectionHeader;
        private MirSkinScrollBar _scrollBar;
        private MirInsetBox _bodyBox;
        private MirSectionHeader _questRewardHeader;
        private MirInsetBox _questRewardBox;
        private readonly MirItemSlot[] _rewardSlots = new MirItemSlot[3];
        private MirLabel _rewardSummaryLabel;
        private MirLabel _rewardStatusLabel;
        private MirSkinButton _openShopButton;
        private MirSkinButton _closeFooterButton;

        private const int BaseWidth = 486;
        private const int BaseHeight = 520;

        public NPCDialog()
        {
            Location = new Point(16, 24);
            Movable = true;
            Sort = true;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Title = UiKit.L("NPC 对话", "NPC Dialog");
            Size = new Size(BaseWidth, BaseHeight);
            CloseClicked += (o, e) => Hide();

            NameLabel = new MirLabel { Parent = this, Visible = false, NotControl = true, Text = Title };
            BeforeDraw += (o, e) =>
            {
                if (!string.IsNullOrEmpty(NameLabel.Text) && Title != NameLabel.Text)
                    Title = NameLabel.Text;
            };

            var c = ContentBounds;
            var f = FooterBounds;

            _dialogSectionHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L("对话内容 · NPC 对话", "NPC Dialog · Click Highlighted Links"),
            };

            // Recessed text inset + MirSkinScrollBar (1:1 BuildNpcDialogBlueprint)
            int bodyY = c.Y + 32;
            const int bodyH = 266;
            _bodyBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, bodyY),
                Size = new Size(c.Width - 22, bodyH),
                NotControl = true,
            };

            _scrollBar = new MirSkinScrollBar
            {
                Parent = this,
                Location = new Point(c.Right - 16, bodyY),
                Size = new Size(12, bodyH),
                Maximum = 10,
                Value = 0,
            };
            _scrollBar.ValueChanged += (o, val) =>
            {
                if (_index == val) return;
                _index = val;
                NewText(CurrentLines, false);
            };

            // Bottom Quest Reward Preview Card (1:1 BuildNpcDialogBlueprint)
            int qy = c.Y + 306;
            _questRewardHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, qy),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L("可提交任务奖励预览", "NPC Quest & Reward Preview"),
            };
            _questRewardBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, qy + 26),
                Size = new Size(c.Width - 8, 86),
                NotControl = true,
            };
            for (int i = 0; i < _rewardSlots.Length; i++)
            {
                _rewardSlots[i] = new MirItemSlot
                {
                    Parent = _questRewardBox,
                    Location = new Point(12 + i * 46, 12),
                    Selected = (i == 0),
                    NotControl = true,
                };
            }
            _rewardSummaryLabel = new MirLabel
            {
                Parent = _questRewardBox,
                AutoSize = false,
                Location = new Point(162, 16),
                Size = new Size(_questRewardBox.Size.Width - 174, 34),
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(255, 224, 134),
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("与 NPC 交互以查看可接或可提交任务奖励", "Talk to this NPC to check available quests"),
            };
            _rewardStatusLabel = new MirLabel
            {
                Parent = _questRewardBox,
                AutoSize = false,
                Location = new Point(12, 56),
                Size = new Size(_questRewardBox.Size.Width - 24, 20),
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(132, 232, 148),
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("状态：当前无待提交任务", "Status: No quests pending"),
            };

            this.MouseDown += (o, e) => HideTooltip();

            RichLines = new List<MirRichTextLine>();
            BigButtons = new List<BigButton>();
            MouseWheel += NPCDialog_MouseWheel;

            // Hidden legacy proxies
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            UpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            DownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            PositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            HelpButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(BaseWidth - 54, 6),
                Size = new Size(20, 19),
                Text = "?",
            };
            HelpButton.Click += (o, e) => GameScene.Scene?.HelpDialog?.DisplayPage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Purchasing));

            BigButtonDialog = new BigButtonDialog
            {
                Parent = this,
            };

            QuestButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Accent,
                Location = new Point(f.X + 4, f.Y + 1),
                Size = new Size(116, 22),
                Text = UiKit.L("提交任务领奖", "Quests"),
            };
            QuestButton.Click += (o, e) => GameScene.Scene?.QuestListDialog?.Toggle();

            _openShopButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 126, f.Y + 1),
                Size = new Size(100, 22),
                Text = UiKit.L("打开商店", "Open Shop"),
            };
            _openShopButton.Click += (o, e) =>
            {
                if (GameScene.NPCID != 0)
                    Network.Enqueue(new C.CallNPC { ObjectID = GameScene.NPCID, Key = "[@buy]" });
            };

            _closeFooterButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.Right - 86, f.Y + 1),
                Size = new Size(82, 22),
                Text = UiKit.L("关 闭", "Close"),
            };
            _closeFooterButton.Click += (o, e) => Hide();

            InitializeTooltipPanel();
        }

        public void ApplyPreviewData(string npcTitle, string sectionTitle, List<string> scriptLines,
            string questHeader, int[] rewardImages, int[] rewardCounts, string rewardSummary, string rewardStatus)
        {
            Visible = true;
            Title = npcTitle;
            NameLabel.Text = npcTitle;
            _dialogSectionHeader.Text = sectionTitle;
            HelpButton.Visible = false;
            NewText(scriptLines, resetIndex: true);
            _scrollBar.Visible = true;
            _scrollBar.Maximum = 10;
            _scrollBar.Value = 0;

            _questRewardHeader.Text = questHeader;
            for (int i = 0; i < _rewardSlots.Length; i++)
            {
                _rewardSlots[i].ItemImageIndex = (rewardImages != null && i < rewardImages.Length) ? rewardImages[i] : -1;
                _rewardSlots[i].Count = (rewardCounts != null && i < rewardCounts.Length) ? rewardCounts[i] : 0;
                _rewardSlots[i].Selected = (i == 0);
            }
            _rewardSummaryLabel.Text = rewardSummary;
            _rewardStatusLabel.Text = rewardStatus;
            QuestButton.Visible = true;
            QuestButton.Text = UiKit.L("提交任务领奖", "Turn In Quest");
        }

        private void InitializeTooltipPanel()
        {
            _tooltipPanel = new MirTooltipFrame
            {
                Parent = GameScene.Scene,
                Visible = false,
                NotControl = true,
                Sort = true,
                Modal = false
            };

            _tooltipImage = new MirImageControl
            {
                Parent = _tooltipPanel,
                Visible = false,
                NotControl = true,
                Size = new Size(48, 48),
                Location = new Point(10, 10),
                DrawImage = true
            };

            _tooltipTitle = new MirLabel
            {
                Parent = _tooltipPanel,
                AutoSize = true,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = UiKit.GoldTitleColour,
                Location = new Point(70, 6),
                NotControl = true,
                OutLine = true
            };

            _tooltipContent = new MirLabel
            {
                Parent = _tooltipPanel,
                AutoSize = true,
                ForeColour = UiKit.WarmBodyColour,
                Location = new Point(70, 26),
                NotControl = true,
                DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.ExpandTabs,
                OutLine = true
            };
        }

        void NPCDialog_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (_index == 0 && count >= 0) return;
            if (_index == CurrentLines.Count - 1 && count <= 0) return;
            if (CurrentLines.Count <= MaximumLines) return;

            _index -= count;

            if (_index < 0) _index = 0;
            if (_index + MaximumLines > CurrentLines.Count - 1) _index = CurrentLines.Count - MaximumLines;

            NewText(CurrentLines, false);

            UpdatePositionBar();
        }

        void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int x = 417;
            int y = PositionBar.Location.Y;

            if (y >= 155) y = 155;
            if (y <= 47) y = 47;

            int location = y - 47;
            int interval = 108 / (CurrentLines.Count - MaximumLines);

            double yPoint = location / interval;

            _index = Convert.ToInt16(Math.Floor(yPoint));

            NewText(CurrentLines, false);

            PositionBar.Location = new Point(x, y);
        }

        private void UpdatePositionBar()
        {
            if (_scrollBar == null) return;
            int maxScroll = Math.Max(0, CurrentLines.Count - MaximumLines);
            _scrollBar.Maximum = maxScroll;
            _scrollBar.Visible = maxScroll > 0;
            if (_scrollBar.Value != Math.Clamp(_index, 0, maxScroll))
                _scrollBar.Value = Math.Clamp(_index, 0, maxScroll);
        }

        private void ButtonClicked(string action)
        {
            if (action == "@Exit")
            {
                Hide();
                return;
            }

            if (CMain.Time <= GameScene.NPCTime) return;

            GameScene.NPCTime = CMain.Time + 5000;
            Network.Enqueue(new C.CallNPC { ObjectID = GameScene.NPCID, Key = $"[{action}]" });
        }


        public void NewText(List<string> lines, bool resetIndex = true)
        {
            Size = new Size(BaseWidth, BaseHeight);

            if (resetIndex)
            {
                _index = 0;
                CurrentLines = lines;
                UpdatePositionBar();
                for (int i = lines.Count - 1; i >= 0; i--)
                {
                    string currentLine = lines[i];

                    List<Match> bigButtonSortedList = B.Matches(currentLine).Cast<Match>().OrderBy(o => o.Index).ToList();

                    for (int j = 0; j < bigButtonSortedList.Count; j++)
                    {
                        Match match = bigButtonSortedList[j];
                        Capture capture = match.Groups[1].Captures[0];
                        string txt = match.Groups[2].Captures[0].Value;
                        string action = match.Groups[3].Captures[0].Value;
                        string colourString = "RoyalBlue";

                        string[] actionSplit = action.Split('/');

                        action = actionSplit[0];
                        if (actionSplit.Length > 1)
                            colourString = actionSplit[1];

                        Color color = ColorCompat.FromName(colourString);

                        BigButton button = new BigButton
                        {
                            Sound = SoundList.ButtonA,
                            Text = txt,
                            FontColour = Color.White,
                            ForeColour = color
                        };

                        button.Click += (o, e) =>
                        {
                            ButtonClicked(action);
                        };
                        BigButtons.Insert(0, button);
                    }

                    var bigButtonString = B.ToString();

                    var oldCurrentLine = currentLine;

                    currentLine = Regex.Replace(currentLine, bigButtonString, "");

                    if (string.IsNullOrWhiteSpace(currentLine) && oldCurrentLine != currentLine)
                        lines.RemoveAt(i);
                }

                if (BigButtons.Count > 0)
                {
                    int minimumButtons = 0;
                    if (string.IsNullOrWhiteSpace(string.Concat(lines)))
                    {
                        BigButtonDialog.Location = new Point(1, 27);
                        minimumButtons = 4;
                    }
                    else
                        BigButtonDialog.Location = new Point(1, Size.Height - 33);

                    BigButtonDialog.Show(BigButtons, minimumButtons);
                    Size = new Size(Size.Width, BigButtonDialog.Location.Y + BigButtonDialog.Size.Height);
                }
            }                
            
            UpdatePositionBar();

            for (int i = 0; i < RichLines.Count; i++)
                RichLines[i].Dispose();
            RichLines.Clear();

            int lastLine = lines.Count > MaximumLines ? ((MaximumLines + _index) > lines.Count ? lines.Count : (MaximumLines + _index)) : lines.Count;

            for (int i = _index; i < lastLine; i++)
            {
                if (i >= lines.Count)
                    continue;

                string currentLine = lines[i];
                if (string.IsNullOrEmpty(currentLine))
                    continue;

                var matchList = new List<Match>();
                matchList.AddRange(R.Matches(currentLine).Cast<Match>());
                matchList.AddRange(C.Matches(currentLine).Cast<Match>());
                matchList.AddRange(L.Matches(currentLine).Cast<Match>());
                matchList.AddRange(MonsterLink.Matches(currentLine).Cast<Match>());
                matchList.AddRange(NPCLink.Matches(currentLine).Cast<Match>());
                matchList.AddRange(ItemLink.Matches(currentLine).Cast<Match>());

                var spans = new List<RichTextSpan>();
                int cursor = 0;

                foreach (Match match in matchList.OrderBy(o => o.Index))
                {
                    if (match.Index < cursor)
                        continue;

                    if (match.Index > cursor)
                    {
                        spans.Add(new RichTextSpan
                        {
                            Text = currentLine.Substring(cursor, match.Index - cursor),
                            Color = Color.White,
                        });
                    }

                    bool isMonsterLink = MonsterLink.IsMatch(match.Value);
                    bool isNPCLink = NPCLink.IsMatch(match.Value);
                    bool isItemLink = ItemLink.IsMatch(match.Value);

                    if (isMonsterLink || isNPCLink || isItemLink)
                    {
                        string linkIdx = match.Groups["idx"].Captures.Count > 0 ? match.Groups["idx"].Captures[0].Value : match.Groups["idx"].Value;
                        string providedName = match.Groups["name"].Success ? match.Groups["name"].Captures[0].Value : null;
                        string linkType = isMonsterLink ? "MONSTER" : isNPCLink ? "NPC" : "ITEM";
                        string displayName = GetDisplayNameForLink(linkType, linkIdx, providedName);
                        if (string.IsNullOrEmpty(displayName)) displayName = $"LINK_{linkIdx}";

                        string capturedType = linkType;
                        string capturedIdx = linkIdx;
                        spans.Add(new RichTextSpan
                        {
                            Text = displayName,
                            Color = Color.Cyan,
                            HoverColor = Color.Orange,
                            LinkTag = $"{capturedType}:{capturedIdx}",
                            OnMouseEnter = anchor => ShowTooltip(capturedType, capturedIdx, anchor),
                            OnMouseLeave = HideTooltip,
                            OnClick = HideTooltip,
                        });
                        cursor = match.Index + match.Length;
                        continue;
                    }

                    bool hasMultipleGroups = match.Groups.Count > 3 && match.Groups[2].Captures.Count > 0 && match.Groups[3].Captures.Count > 0;
                    if (hasMultipleGroups)
                    {
                        string txt = match.Groups[2].Captures[0].Value;
                        string action = match.Groups[3].Captures[0].Value;

                        if (R.IsMatch(match.Value))
                        {
                            // scripts may omit the @ (<Candle/candle>); server sections are always [@name].
                            if (!action.StartsWith("@")) action = "@" + action;
                            string capturedKey = action;
                            spans.Add(new RichTextSpan
                            {
                                Text = txt,
                                Color = Color.Yellow,
                                HoverColor = Color.Red,
                                PressedColor = Color.Orange,
                                Sound = SoundList.ButtonC,
                                LinkTag = capturedKey,
                                OnClick = () => ButtonClicked(capturedKey),
                            });
                        }
                        else if (C.IsMatch(match.Value))
                        {
                            spans.Add(new RichTextSpan
                            {
                                Text = txt,
                                Color = ColorCompat.FromName(action),
                            });
                        }
                        else if (L.IsMatch(match.Value))
                        {
                            string capturedUrl = action;
                            spans.Add(new RichTextSpan
                            {
                                Text = txt,
                                Color = Color.Yellow,
                                HoverColor = Color.Red,
                                PressedColor = Color.Orange,
                                Sound = SoundList.ButtonC,
                                LinkTag = capturedUrl,
                                OnClick = () =>
                                {
                                    if (capturedUrl.StartsWith("http://", true, CultureInfo.InvariantCulture) ||
                                        capturedUrl.StartsWith("https://", true, CultureInfo.InvariantCulture))
                                    {
                                        Process.Start(new ProcessStartInfo { FileName = capturedUrl, UseShellExecute = true });
                                    }
                                },
                            });
                        }
                        cursor = match.Index + match.Length;
                    }
                }

                if (cursor < currentLine.Length)
                {
                    spans.Add(new RichTextSpan
                    {
                        Text = currentLine.Substring(cursor),
                        Color = Color.White,
                    });
                }

                var lineControl = new MirRichTextLine
                {
                    Font = font,
                    OutLine = true,
                    Visible = true,
                    Parent = this,
                    Size = new Size(_bodyBox.Size.Width - 20, 20),
                    Location = new Point(_bodyBox.Location.X + 10, _bodyBox.Location.Y + 8 + (i - _index) * 20),
                };
                lineControl.MouseWheel += NPCDialog_MouseWheel;
                lineControl.SetSpans(spans);
                RichLines.Add(lineControl);
            }
        }

        private void ShowTooltip(string linkType, string linkName, Point anchor)
        {
            if (_tooltipPanel == null) return;

            string title = "";
            string content = "";
            bool showImage = false;

            switch (linkType)
            {
                case "MONSTER":
                    // Get monster name instead of index
                    if (int.TryParse(linkName, out int monsterIdx))
                    {
                        var monsterInfo = GameScene.MonsterInfoList.FirstOrDefault(x => x.Index == monsterIdx);
                        if (monsterInfo != null)
                        {
                            string monsterName = string.IsNullOrEmpty(monsterInfo.GameName) ? monsterInfo.Name : monsterInfo.GameName;
                            title = monsterName;
                            content = GetMonsterInfo(linkName);

                            // Show monster image
                            if ((ushort)monsterInfo.Image < Libraries.Monsters.Length)
                            {
                                _tooltipImage.Library = Libraries.Monsters[(ushort)monsterInfo.Image];
                                _tooltipImage.Index = 20;
                                _tooltipImage.Location = new Point(10, 10);
                                showImage = true;
                            }
                        }
                        else
                        {
                            GameScene.RequestMonsterInfo(monsterIdx);
                            title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterIndexTitle, linkName);
                            content = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterInfoLoading);
                        }
                    }
                    else
                    {
                        title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterIndexTitle, linkName);
                        content = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InvalidLinkIndex);
                    }
                    break;
                case "NPC":
                    // Get NPC name instead of index
                    if (int.TryParse(linkName, out int npcIdx))
                    {
                        var npcInfo = GameScene.NPCInfoList.FirstOrDefault(x => x.Index == npcIdx);
                        if (npcInfo != null)
                        {
                            title = npcInfo.Name;
                            content = GetNPCInfo(linkName);

                            // Show NPC image
                            if (npcInfo.Image < Libraries.NPCs.Length)
                            {
                                _tooltipImage.Library = Libraries.NPCs[npcInfo.Image];
                                _tooltipImage.Index = 0;
                                _tooltipImage.Location = new Point(10, 10);
                                showImage = true;
                            }
                        }
                        else
                        {
                            GameScene.RequestNPCInfo(npcIdx);
                            title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCIndexTitle, linkName);
                            content = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCInfoLoading);
                        }
                    }
                    else
                    {
                        title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCIndexTitle, linkName);
                        content = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InvalidLinkIndex);
                    }
                    break;
                case "ITEM":
                    // Get item name instead of index
                    if (int.TryParse(linkName, out int itemIdx))
                    {
                        var item = GameScene.ItemInfoList.FirstOrDefault(x => x.Index == itemIdx);
                        if (item != null)
                        {
                            title = item.FriendlyName ?? item.Name;
                            content = GetItemInfo(linkName);

                            // Show item image using Items_Tooltip_32bit library for KR style
                            _tooltipImage.Library = Libraries.Items_Tooltip_32bit;
                            _tooltipImage.Index = item.Image;
                            _tooltipImage.Location = new Point(10, 10);
                            showImage = true;
                        }
                        else
                        {
                            GameScene.RequestItemInfo(itemIdx);
                            title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemIndexTitle, linkName);
                            content = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemInfoLoading);
                        }
                    }
                    else
                    {
                        title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemIndexTitle, linkName);
                        content = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InvalidLinkIndex);
                    }
                    break;
            }

            // Set image size BEFORE setting text and calculating panel size
            int imageWidth = 0;
            int imageHeight = 0;

            if (showImage && _tooltipImage.Library != null)
            {
                // Get actual size from library
                Size libSize = _tooltipImage.Library.GetSize(_tooltipImage.Index);
                if (!libSize.IsEmpty)
                {
                    imageWidth = libSize.Width;
                    imageHeight = libSize.Height;
                    _tooltipImage.Size = new Size(imageWidth, imageHeight);
                }
                else
                {
                    // Fallback to Items library if Items_Tooltip_32bit image not found
                    if (_tooltipImage.Library == Libraries.Items_Tooltip_32bit && linkType == "ITEM")
                    {
                        Size fallbackSize = Libraries.Items.GetSize(_tooltipImage.Index);
                        if (!fallbackSize.IsEmpty)
                        {
                            _tooltipImage.Library = Libraries.Items;
                            imageWidth = fallbackSize.Width;
                            imageHeight = fallbackSize.Height;
                            _tooltipImage.Size = new Size(imageWidth, imageHeight);
                        }
                    }
                }
            }

            // Now set text and position
            _tooltipTitle.Text = title;
            _tooltipContent.Text = content;

            if (showImage)
            {
                _tooltipTitle.Location = new Point(imageWidth + 20, 5);
                _tooltipContent.Location = new Point(imageWidth + 20, 27);
            }
            else
            {
                _tooltipTitle.Location = new Point(10, 5);
                _tooltipContent.Location = new Point(10, 27);
            }

            _tooltipImage.Visible = showImage;

            // Calculate panel size based on content
            int imageOffset = showImage ? imageWidth + 20 : 10;
            int contentHeight = _tooltipTitle.Size.Height + _tooltipContent.Size.Height + 30;

            // Panel height should be at least as tall as the image + padding at top and bottom
            int minPanelHeight = showImage ? imageHeight + 20 : contentHeight;
            int panelHeight = Math.Max(minPanelHeight, contentHeight);

            _tooltipPanel.Size = new Size(Math.Max(200, Math.Max(_tooltipTitle.Size.Width, _tooltipContent.Size.Width) + imageOffset + 20),
                                         panelHeight);

            _tooltipPanel.Location = new Point(anchor.X + 20, anchor.Y + 20);

            _tooltipPanel.BringToFront();
            _tooltipPanel.Sort = true;

            if (_tooltipPanel.Parent != null)
            {
                var parent = _tooltipPanel.Parent as MirControl;
                if (parent != null)
                {
                    parent.InsertControl(parent.Controls.Count, _tooltipPanel);
                }
            }

            _tooltipPanel.Visible = true;
        }

        private void HideTooltip()
        {
            if (_tooltipPanel != null)
                _tooltipPanel.Visible = false;
        }

        private string GetMonsterInfo(string monsterIdx)
        {
            if (int.TryParse(monsterIdx, out int idx))
            {
                var monster = GameScene.MonsterInfoList.FirstOrDefault(x => x.Index == idx);
                if (monster != null)
                {
                    return string.Join("\n", new[]
                    {
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterTooltipLevel, monster.Level),
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterTooltipHealth, monster.Stats[Stat.HP]),
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterTooltipExperience, monster.Experience),
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterTooltipDC, monster.Stats[Stat.MinDC], monster.Stats[Stat.MaxDC]),
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterTooltipMC, monster.Stats[Stat.MinMC], monster.Stats[Stat.MaxMC]),
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterTooltipAC, monster.Stats[Stat.MinAC], monster.Stats[Stat.MaxAC]),
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterTooltipMAC, monster.Stats[Stat.MinMAC], monster.Stats[Stat.MaxMAC])
                    });
                }
                GameScene.RequestMonsterInfo(idx);
                return GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MonsterIndexLoading, idx);
            }
            return GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InvalidMonsterIndex);
        }

        private string GetNPCInfo(string npcIdx)
        {
            if (int.TryParse(npcIdx, out int idx))
            {
                var npc = GameScene.NPCInfoList.FirstOrDefault(x => x.Index == idx);
                if (npc != null)
                {
                    string mapName = string.Empty;

                    // Try to get from current map if we're on that map
                    if (GameScene.Scene.MapControl != null && GameScene.Scene.MapControl.Index == npc.MapIndex)
                    {
                        mapName = GameScene.Scene.MapControl.Title;
                    }
                    // Otherwise try MapInfoList
                    else if (npc.MapIndex > 0 && GameScene.MapInfoList.TryGetValue(npc.MapIndex, out var mapInfo))
                    {
                        if (mapInfo?.MapInfo != null && !string.IsNullOrEmpty(mapInfo.MapInfo.Title))
                        {
                            mapName = mapInfo.MapInfo.Title;
                        }
                    }
                    // Otherwise no map info yet; we will request it below if needed

                    List<string> npcInfoLines = new List<string>
                    {
                        GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCTooltipName, npc.Name)
                    };

                    if (!string.IsNullOrWhiteSpace(mapName))
                    {
                        npcInfoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCTooltipLocation, mapName));
                    }
                    else if (npc.MapIndex > 0)
                    {
                        if (!PendingMapInfoRequests.Contains(npc.MapIndex) && !GameScene.MapInfoList.ContainsKey(npc.MapIndex))
                        {
                            PendingMapInfoRequests.Add(npc.MapIndex);
                            Network.Enqueue(new C.RequestMapInfo() { MapIndex = npc.MapIndex });
                        }

                        // Show a loading placeholder while we wait for the map title to arrive.
                        npcInfoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCTooltipLocation, GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCTooltipMapLoading)));
                    }
                    else
                    {
                        npcInfoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCTooltipLocation, GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCTooltipUnknownMap)));
                    }

                    npcInfoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCTooltipCoordinates, npc.Location.X, npc.Location.Y));

                    return string.Join("\n", npcInfoLines);
                }
                GameScene.RequestNPCInfo(idx);
                return GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NPCIndexLoading, idx);
            }
            return GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InvalidNPCIndex);
        }

        private string GetItemInfo(string itemIdx)
        {
            if (int.TryParse(itemIdx, out int idx))
            {
                var item = GameScene.ItemInfoList.FirstOrDefault(x => x.Index == idx);

                if (item != null)
                {
                    List<string> infoLines = new List<string>();

                    string localizedType = item.Type.ToLocalizedString();
                    if (!string.IsNullOrEmpty(localizedType))
                    {
                        infoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemTooltipType, localizedType));
                    }

                    if (item.RequiredType == RequiredType.Level && item.RequiredAmount > 0)
                    {
                        infoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RequiredLevel, item.RequiredAmount));
                    }

                    if (item.ClassBased)
                    {
                        infoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ClassRequired, item.RequiredClass.ToLocalizedString()));
                    }

                    if (item.Weight > 0)
                    {
                        infoLines.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemTooltipWeight, item.Weight));
                    }

                    return string.Join("\n", infoLines);
                }

                GameScene.RequestItemInfo(idx);
                return GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemIndexLoading, idx);
            }

            return GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InvalidItemIndex);
        }

        public static string GetDisplayNameForLink(string linkType, string linkIdx, string providedName = null)
        {
            if (!string.IsNullOrEmpty(providedName))
                return providedName;

            if (int.TryParse(linkIdx, out int idx))
            {
                switch (linkType)
                {
                    case "ITEM":
                        var item = GameScene.ItemInfoList.FirstOrDefault(x => x.Index == idx);
                        if (item != null)
                        return item.FriendlyName ?? item.Name ?? $"Item {idx}";

                        GameScene.RequestItemInfo(idx);
                        return $"Item {idx}";
                    case "MONSTER":
                        var monster = GameScene.MonsterInfoList.FirstOrDefault(x => x.Index == idx);
                        if (monster != null)
                        return string.IsNullOrEmpty(monster.GameName) ? monster.Name : monster.GameName;

                        GameScene.RequestMonsterInfo(idx);
                        return $"Monster {idx}";
                    case "NPC":
                        var npc = GameScene.NPCInfoList.FirstOrDefault(x => x.Index == idx);
                        if (npc != null)
                        return npc.Name;

                        GameScene.RequestNPCInfo(idx);
                        return $"NPC {idx}";
                    default:
                        return linkIdx;
                }
            }
            return linkIdx;
        }

        public static void ShowTooltipForLink(string linkType, string linkIdx, Point anchor)
        {
            if (GameScene.Scene.NPCDialog == null) return;
            GameScene.Scene.NPCDialog.ShowTooltip(linkType, linkIdx, anchor);
        }

        public static void HideTooltipForLink()
        {
            if (GameScene.Scene.NPCDialog == null) return;
            GameScene.Scene.NPCDialog.HideTooltip();
        }

        public void CheckQuestButtonDisplay()
        {
            NameLabel.Text = string.Empty;
            QuestButton.Visible = false;

            for (int i = 0; i < _rewardSlots.Length; i++)
            {
                _rewardSlots[i].ItemImageIndex = -1;
                _rewardSlots[i].Count = 0;
                _rewardSlots[i].Selected = false;
            }

            NPCObject npc = (NPCObject)MapControl.GetObject(GameScene.NPCID);
            if (npc != null)
            {
                string[] nameSplit = npc.Name.Split('_');
                string mapTitle = GameScene.Scene?.MapControl?.Title;
                string fullTitle = string.IsNullOrEmpty(mapTitle) ? nameSplit[0] : $"{mapTitle} · {nameSplit[0]}";
                NameLabel.Text = fullTitle;
                Title = fullTitle;
                _dialogSectionHeader.Text = UiKit.L($"{nameSplit[0]} · NPC 对话", $"{nameSplit[0]} · NPC Dialog");

                var quests = npc.GetAvailableQuests();
                if (quests.Any())
                {
                    QuestButton.Visible = true;
                    // Prefer a completable quest for the reward preview card
                    ClientQuestProgress featuredProg = quests.FirstOrDefault(q => q.Completed) ?? quests[0];
                    ClientQuestInfo featured = featuredProg.QuestInfo;
                    if (featured == null) return;

                    bool ready = featuredProg.Completed;
                    QuestButton.Text = ready
                        ? UiKit.L("提交任务领奖", "Turn In Quest")
                        : UiKit.L("查看可接任务", "View Quests");
                    _questRewardHeader.Text = ready
                        ? UiKit.L($"可提交任务奖励预览：{featured.Name}", $"Ready Quest Reward: {featured.Name}")
                        : UiKit.L($"任务奖励预览：{featured.Name}", $"Quest Reward: {featured.Name}");

                    var itemRewards = new List<QuestItemReward>();
                    if (featured.RewardsFixedItem != null) itemRewards.AddRange(featured.RewardsFixedItem);
                    if (featured.RewardsSelectItem != null) itemRewards.AddRange(featured.RewardsSelectItem);
                    for (int i = 0; i < _rewardSlots.Length && i < itemRewards.Count; i++)
                    {
                        _rewardSlots[i].ItemImageIndex = itemRewards[i].Item?.Image ?? -1;
                        _rewardSlots[i].Count = itemRewards[i].Count;
                        _rewardSlots[i].Selected = (i == 0);
                    }

                    _rewardSummaryLabel.Text = UiKit.L(
                        $"经验值 +{featured.RewardExp:N0}\n金币 +{featured.RewardGold:N0}" + (featured.RewardCredit > 0 ? $"  ·  元宝 +{featured.RewardCredit:N0}" : ""),
                        $"EXP +{featured.RewardExp:N0}\nGold +{featured.RewardGold:N0}" + (featured.RewardCredit > 0 ? $"  ·  Credits +{featured.RewardCredit:N0}" : ""));

                    string taskLine = featuredProg?.TaskList?.FirstOrDefault() ?? featured.TaskDescription?.FirstOrDefault() ?? "";
                    _rewardStatusLabel.ForeColour = ready ? Color.FromArgb(132, 232, 148) : Color.FromArgb(210, 212, 220);
                    _rewardStatusLabel.Text = ready
                        ? UiKit.L($"状态：✓ 已达成目标 ({taskLine})", $"Status: ✓ Ready ({taskLine})")
                        : UiKit.L($"状态：可接取 / 进行中 {taskLine}", $"Status: Available {taskLine}");
                    return;
                }
            }

            _questRewardHeader.Text = UiKit.L("任务与交互提示", "Quest & Interaction Guide");
            _rewardSummaryLabel.Text = UiKit.L("点击上方高亮链接进行买卖、修理或传送。\n下方按钮可快速打开商店或关闭窗口。", "Click highlighted links above to interact.\nUse footer buttons to open shop or close.");
            _rewardStatusLabel.ForeColour = UiKit.MutedLabelColour;
            _rewardStatusLabel.Text = UiKit.L("状态：当前 NPC 暂无可提交任务", "Status: No pending quests at this NPC");
        }

        public override void Hide()
        {     
            Visible = false;
            GameScene.Scene.NPCGoodsDialog.Hide();
            GameScene.Scene.NPCSubGoodsDialog.Hide();
            GameScene.Scene.NPCCraftGoodsDialog.Hide();
            GameScene.Scene.NPCDropDialog.Hide();
            GameScene.Scene.NPCAwakeDialog.Hide();
            GameScene.Scene.RefineDialog.Hide();
            GameScene.Scene.StorageDialog.Hide();
            GameScene.Scene.TrustMerchantDialog.Hide();
            GameScene.Scene.QuestListDialog.Hide();
            GameScene.Scene.InventoryDialog.Location = new Point(0, 0);
            GameScene.Scene.RollControl.Hide();
            GameScene.Scene.GuildTerritoryDialog.Hide();
            BigButtonDialog.Hide();
            HideTooltip();
        }

        public override void Show()
        {
            GameScene.Scene.InventoryDialog.Location = new Point(Size.Width + 5, 0);
            Visible = true;

            CheckQuestButtonDisplay();
        }

    }
    public sealed class NPCGoodsDialog : MirWindowFrame
    {
        public PanelType PType;
        public bool UsePearls;

        public int StartIndex;
        public UserItem SelectedItem;

        public List<UserItem> Goods = new List<UserItem>();
        public List<UserItem> DisplayGoods = new List<UserItem>();
        public MirGoodsCell[] Cells;
        public MirSkinButton BuyButton, CloseButton;
        public MirImageControl BuyLabel;

        public MirSkinButton UpButton, DownButton, PositionBar, RepairAllButton;
        public MirTextBox SearchTextBox;
        private MirSkinTabBar _tabBar;
        private MirSkinInput _searchInput;
        private MirStatBadge _goldBadge;
        private MirSkinScrollBar _scrollBar;
        private MirLabel _detailTitleLabel, _detailMetaLabel;
        private MirSkinInput _buyCountInput;
        private MirSkinCheckBox _autoEquipCheck;
        private List<UserItem> _filteredGoods = new List<UserItem>();
        private bool _previewMode;
        private const int VisibleRows = 6;
        private int _pendingAutoEquipItemIndex;
        private long _pendingAutoEquipUntil;

        public bool ConsumePendingAutoEquip(UserItem item)
        {
            if (item?.Info == null || _pendingAutoEquipItemIndex <= 0 || CMain.Time > _pendingAutoEquipUntil)
                return false;
            if (item.ItemIndex != _pendingAutoEquipItemIndex)
                return false;
            _pendingAutoEquipItemIndex = 0;
            return _autoEquipCheck != null && _autoEquipCheck.Checked && IsEquippableType(item.Info.Type);
        }

        private static bool IsEquippableType(ItemType type) => type switch
        {
            ItemType.Weapon or ItemType.Armour or ItemType.Helmet or ItemType.Necklace or
            ItemType.Bracelet or ItemType.Ring or ItemType.Amulet or ItemType.Belt or
            ItemType.Boots or ItemType.Stone or ItemType.Torch => true,
            _ => false,
        };

        public NPCGoodsDialog(PanelType type)
        {
            PType = type;

            const int w = 486, h = 520;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = PType == PanelType.Craft
                ? UiKit.L("工匠配方制作", "Crafting Recipes")
                : UiKit.L("NPC 商店 · 商店交易", "NPC Shop");
            Size = new Size(w, h);
            Location = new Point(16, 24);
            Cells = new MirGoodsCell[VisibleRows];
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            // Top tab bar (matching BuildNpcShopBlueprint 1:1)
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            if (PType == PanelType.Craft)
            {
                _tabBar.SetTabs(UiKit.L("全部配方", "All Recipes"));
            }
            else
            {
                _tabBar.SetTabs(
                    UiKit.L("购买商品", "Buy Goods"),
                    UiKit.L("出售物品", "Sell Items"),
                    UiKit.L("装备修理", "Repair"),
                    UiKit.L("特修服务", "Special Repair"));
                _tabBar.SelectedChanged += (o, idx) =>
                {
                    if (_previewMode || idx == 0) return;
                    string key = idx switch
                    {
                        1 => "[@sell]",
                        2 => "[@repair]",
                        3 => "[@s_repair]",
                        _ => null,
                    };
                    if (!string.IsNullOrEmpty(key) && GameScene.NPCID != 0)
                        Network.Enqueue(new C.CallNPC { ObjectID = GameScene.NPCID, Key = key });
                    _tabBar.SelectedIndex = 0;
                };
            }

            // Live search input + Player Gold badge
            _searchInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 32),
                Size = new Size(270, 24),
                Placeholder = UiKit.L("搜索商品名称...", "Search shop items..."),
                MaxLength = 30,
            };
            SearchTextBox = _searchInput.InnerTextBox;
            SearchTextBox.TextBox.TextChanged += (o, e) => { StartIndex = 0; Update(); };

            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(c.X + 282, c.Y + 33),
                Size = new Size(c.Width - 286, 22),
                PrimaryColour = UiKit.GoldValueColour,
                Bold = true,
                Text = "0",
            };

            // 6-row goods list inset + MirSkinScrollBar
            int listY = c.Y + 62;
            const int listH = 266;
            int listW = c.Width - 22;
            var listBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, listY),
                Size = new Size(listW, listH),
                NotControl = true,
            };

            _scrollBar = new MirSkinScrollBar
            {
                Parent = this,
                Location = new Point(c.X + 4 + listW + 2, listY),
                Size = new Size(12, listH),
                Maximum = 0,
                Value = 0,
            };
            _scrollBar.ValueChanged += (o, val) =>
            {
                if (_previewMode || StartIndex == val) return;
                StartIndex = val;
                Update();
            };

            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i] = new MirGoodsCell
                {
                    Parent = this,
                    Location = new Point(listBox.Location.X + 6, listY + 6 + i * 42),
                    Size = new Size(listW - 12, 39),
                    Sound = SoundList.ButtonC
                };
                Cells[i].Click += (o, e) =>
                {
                    SelectedItem = ((MirGoodsCell)o).Item;
                    Update();

                    if (PType == PanelType.Craft && GameScene.Scene?.CraftDialog != null)
                    {
                        GameScene.Scene.CraftDialog.ResetCells();
                        GameScene.Scene.CraftDialog.RefreshCraftCells(SelectedItem);

                        if (!GameScene.Scene.CraftDialog.Visible)
                            GameScene.Scene.CraftDialog.Show();
                    }
                };
                Cells[i].MouseWheel += NPCGoodsPanel_MouseWheel;
                Cells[i].DoubleClick += (o, e) =>
                {
                    if (_previewMode || PType == PanelType.Craft) return;
                    BuyItem();
                };
            }

            // Hidden legacy scroll proxies
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            UpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            DownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            PositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            BuyLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            // Selected item detail preview card (1:1 BuildNpcShopBlueprint)
            int py = listY + listH + 8;
            var det = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, py),
                Size = new Size(c.Width - 8, 82),
                NotControl = true,
            };
            _detailTitleLabel = new MirLabel
            {
                Parent = det, AutoSize = false, Location = new Point(10, 8), Size = new Size(det.Size.Width - 20, 18),
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold), ForeColour = Color.FromArgb(255, 228, 146),
                OutLine = true, NotControl = true,
                Text = UiKit.L("请选择商品查看详情", "Select an item to view details"),
            };
            _detailMetaLabel = new MirLabel
            {
                Parent = det, AutoSize = false, Location = new Point(10, 28), Size = new Size(det.Size.Width - 20, 18),
                Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.WarmBodyColour,
                OutLine = true, NotControl = true,
                Text = string.Empty,
            };
            _ = new MirLabel
            {
                Parent = det, AutoSize = false, Location = new Point(10, 50), Size = new Size(96, 20),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(212, 212, 206),
                OutLine = true, NotControl = true,
                Text = UiKit.L("当前购买数量：", "Buy Quantity:"),
            };
            _buyCountInput = new MirSkinInput
            {
                Parent = det,
                Location = new Point(110, 48),
                Size = new Size(64, 22),
                Text = "1",
                MaxLength = 5,
            };
            _autoEquipCheck = new MirSkinCheckBox
            {
                Parent = det,
                Location = new Point(200, 50),
                Size = new Size(180, 18),
                Text = UiKit.L("自动穿戴 / 堆叠放入", "Auto-Equip / Stack"),
                Checked = true,
            };

            // Footer (1:1 BuildNpcShopBlueprint)
            BuyButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Accent,
                Location = new Point(f.X + 4, f.Y + 1),
                Size = new Size(116, 22),
                Text = UiKit.L("购买选中商品", "Buy Selected"),
            };
            BuyButton.Click += (o, e) => BuyItem();

            RepairAllButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 126, f.Y + 1),
                Size = new Size(110, 22),
                Text = UiKit.L("全身一键修理", "Repair All"),
            };
            RepairAllButton.Click += (o, e) => Network.Enqueue(new C.RepairAllItems { Special = false });

            var closeBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.Right - 86, f.Y + 1),
                Size = new Size(82, 22),
                Text = UiKit.L("关 闭", "Close"),
            };
            closeBtn.Click += (o, e) => Hide();

            if (PType == PanelType.Craft)
            {
                BuyButton.Visible = false;
                RepairAllButton.Visible = false;
                _buyCountInput.Visible = false;
                _autoEquipCheck.Visible = false;
            }

            BeforeDraw += (o, e) =>
            {
                if (!Visible || _previewMode) return;
                if (_goldBadge != null)
                    _goldBadge.Text = GameScene.Gold.ToString("###,###,##0");
            };
        }

        public void ApplyPreviewData(string title, IEnumerable<UserItem> demoGoods, long gold)
        {
            _previewMode = true;
            Visible = true;
            Title = title;
            _goldBadge.Text = gold.ToString("###,###,##0");
            Goods.Clear();
            DisplayGoods.Clear();
            foreach (var item in demoGoods)
            {
                Goods.Add(item);
                DisplayGoods.Add(item);
            }
            SelectedItem = DisplayGoods.Count > 0 ? DisplayGoods[0] : null;
            StartIndex = 0;
            Update();
            _scrollBar.Maximum = 16;
            _scrollBar.Value = 2;
        }

        private bool CheckSubGoods()
        {
            if (SelectedItem == null) return false;

            if (PType == PanelType.Buy && !UsePearls)
            {
                var list = Goods.Where(x => x.Info.Index == SelectedItem.Info.Index).ToList();

                if (list.Count > 1 || GameScene.Scene.NPCSubGoodsDialog.Visible)
                {
                    GameScene.Scene.NPCSubGoodsDialog.NewGoods(list);
                    GameScene.Scene.NPCSubGoodsDialog.Show();
                    return true;
                }
            }

            return false;
        }

        private void BuyItem()
        {
            if (SelectedItem == null) return;

            if (CheckSubGoods())
            {
                return;
            }

            if (SelectedItem.Info.StackSize > 1)
            {
                ushort tempCount = SelectedItem.Count;
                ushort maxQuantity = SelectedItem.Info.StackSize;

                SelectedItem.Count = maxQuantity;

                if (UsePearls)
                {
                    if (SelectedItem.Price() > GameScene.User.PearlCount)
                    {
                        maxQuantity = Math.Min(ushort.MaxValue, (ushort)(GameScene.Gold / (SelectedItem.Price() / SelectedItem.Count)));
                        if (maxQuantity == 0)
                        {
                            GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NotEnoughPearls), ChatType.System);
                            return;
                        }
                    }
                }

                else if (SelectedItem.Price() > GameScene.Gold)
                {
                    maxQuantity = Math.Min(ushort.MaxValue, (ushort)(GameScene.Gold / (SelectedItem.Price() / SelectedItem.Count)));
                    if (maxQuantity == 0)
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LowGold), ChatType.System);
                        return;
                    }
                }

                MapObject.User.GetMaxGain(SelectedItem);

                if (SelectedItem.Count == 0)
                {
                    SelectedItem.Count = tempCount;
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouNoBagSpace), ChatType.System);
                    return;
                }

                if (SelectedItem.Count < maxQuantity)
                {
                    maxQuantity = SelectedItem.Count;
                }

                if (SelectedItem.Count > tempCount)
                {
                    SelectedItem.Count = tempCount;
                }

                // Honor the inline quantity input directly when valid (>0)
                if (_buyCountInput != null && ushort.TryParse((_buyCountInput.Text ?? string.Empty).Trim(), out ushort typedQty) && typedQty > 0)
                {
                    ushort finalQty = Math.Min(typedQty, maxQuantity);
                    Network.Enqueue(new C.BuyItem { ItemIndex = SelectedItem.UniqueID, Count = finalQty, Type = PanelType.Buy });
                    return;
                }

                MirAmountBox amountBox = new(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PurchaseAmount), SelectedItem.Image, maxQuantity, 0, SelectedItem.Count);

                amountBox.OKButton.Click += (o, e) =>
                {
                    if (amountBox.Amount > 0)
                    {
                        Network.Enqueue(new C.BuyItem { ItemIndex = SelectedItem.UniqueID, Count = (ushort)amountBox.Amount, Type = PanelType.Buy });
                    }
                };

                amountBox.Show();
            }
            else
            {
                if (SelectedItem.Info.Price > GameScene.Gold)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LowGold), ChatType.System);
                    return;
                }

                for (int i = 0; i < MapObject.User.Inventory.Length; i++)
                {
                    if (MapObject.User.Inventory[i] == null) break;
                    if (i == MapObject.User.Inventory.Length - 1)
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouNoBagSpace), ChatType.System);
                        return;
                    }
                }

                if (_autoEquipCheck != null && _autoEquipCheck.Checked && IsEquippableType(SelectedItem.Info.Type))
                {
                    _pendingAutoEquipItemIndex = SelectedItem.ItemIndex;
                    _pendingAutoEquipUntil = CMain.Time + 3000;
                }

                Network.Enqueue(new C.BuyItem { ItemIndex = SelectedItem.UniqueID, Count = 1, Type = PanelType.Buy });
            }
        }

        private void NPCGoodsPanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (StartIndex == 0 && count >= 0) return;
            if (StartIndex == DisplayGoods.Count - 1 && count <= 0) return;

            StartIndex -= count;
            Update();
        }
        public void Update()
        {
            string q = (SearchTextBox?.Text ?? string.Empty).Trim();
            if (q.Length > 0)
            {
                _filteredGoods = DisplayGoods.Where(x =>
                {
                    string name = x?.FriendlyName ?? x?.Info?.Name ?? string.Empty;
                    return name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                }).ToList();
            }
            else
            {
                _filteredGoods = DisplayGoods;
            }

            if (StartIndex > _filteredGoods.Count - VisibleRows) StartIndex = _filteredGoods.Count - VisibleRows;
            if (StartIndex <= 0) StartIndex = 0;

            int maxScroll = Math.Max(0, _filteredGoods.Count - VisibleRows);
            if (_scrollBar != null)
            {
                _scrollBar.Maximum = maxScroll;
                if (_scrollBar.Value != StartIndex) _scrollBar.Value = StartIndex;
            }

            if (SelectedItem == null && _filteredGoods.Count > 0)
                SelectedItem = _filteredGoods[0];

            for (int i = 0; i < VisibleRows; i++)
            {
                if (i + StartIndex >= _filteredGoods.Count)
                {
                    Cells[i].Visible = false;
                    continue;
                }
                Cells[i].Visible = true;
                var item = _filteredGoods[i + StartIndex];
                var matchingGoods = Goods.Where(x => x.Info.Index == item.Info.Index);

                Cells[i].Item = item;
                Cells[i].MultipleAvailable = matchingGoods.Count() > 1 && matchingGoods.Any(x => x.IsShopItem == false);
                Cells[i].Border = SelectedItem != null && Cells[i].Item == SelectedItem;
                Cells[i].UsePearls = UsePearls;
            }

            if (_detailTitleLabel != null && _detailMetaLabel != null)
            {
                if (SelectedItem?.Info != null)
                {
                    var info = SelectedItem.Info;
                    float rate = GameScene.NPCRate > 0F ? GameScene.NPCRate : 1F;
                    uint unitPrice = (uint)(SelectedItem.Price() * rate);
                    _detailTitleLabel.Text = UiKit.L(
                        $"已选商品：{info.FriendlyName}   ·   单价 {unitPrice:###,###,##0} 金币",
                        $"Selected: {info.FriendlyName}  ·  {unitPrice:###,###,##0} Gold");
                    int maxDura = Math.Max(1, info.Durability / 1000);
                    string reqStr = info.RequiredType == RequiredType.Level && info.RequiredAmount > 0
                        ? UiKit.L($" · 需要等级 {info.RequiredAmount}", $" · Req Lv.{info.RequiredAmount}")
                        : string.Empty;
                    _detailMetaLabel.Text = UiKit.L(
                        $"重量 {info.Weight} · 持久 {maxDura}/{maxDura} · {info.Type.ToLocalizedString()}{reqStr}",
                        $"Wt {info.Weight} · Dura {maxDura}/{maxDura} · {info.Type.ToLocalizedString()}{reqStr}");
                }
                else
                {
                    _detailTitleLabel.Text = UiKit.L("请选择商品查看详情", "Select an item to view details");
                    _detailMetaLabel.Text = string.Empty;
                }
            }
        }

        private void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
        }

        public void NewGoods(IEnumerable<UserItem> list)
        {
            Goods.Clear();
            DisplayGoods.Clear();

            AddGoods(list);
        }

        public void AddGoods(IEnumerable<UserItem> list)
        {
            if (PType == PanelType.BuySub)
            {
                StartIndex = 0;
                SelectedItem = null;

                list = list.OrderBy(x => x.Price());
            }

            foreach (UserItem item in list)
            {
                //Normal shops just want to show one of each item type
                if (PType == PanelType.Buy && !UsePearls)
                {
                    Goods.Add(item);

                    if (DisplayGoods.Any(x => x.Info.Index == item.Info.Index)) continue;
                }

                DisplayGoods.Add(item);
            }

            if (GameScene.Scene.NPCSubGoodsDialog.Visible)
            {
                CheckSubGoods();
            }

            Update();
        }

        public override void Hide()
        {
            Visible = false;

            if (GameScene.Scene.CraftDialog.Visible)
            {
                GameScene.Scene.CraftDialog.Hide();
            }
        }

        public override void Show()
        {
            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i].Recipe = PType == PanelType.Craft;
            }

            Location = new Point(16, 24);
            Visible = true;

            GameScene.Scene.InventoryDialog.Location = new Point(Math.Min(Settings.ScreenWidth - GameScene.Scene.InventoryDialog.Size.Width - 10, Location.X + Size.Width + 10), 24);
            GameScene.Scene.InventoryDialog.Show();
        }
    }
    public sealed class NPCDropDialog : MirWindowFrame
    {

        public readonly MirSkinButton ConfirmButton, HoldButton;
        public readonly MirItemCell ItemCell;
        public MirItemCell OldCell;
        public readonly MirLabel InfoLabel;
        public PanelType PType;

        public static UserItem TargetItem;
        public bool Hold;


        public NPCDropDialog()
        {
            const int w = 248, h = 156;
            FooterStyle = WindowFooterStyle.HeavyBarClean;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("出售 / 修理物品", "Sell / Repair");
            Size = new Size(w, h);
            Location = new Point(312, 248);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            Click += NPCDropPanel_Click;

            var slotBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 6),
                Size = new Size(76, 74),
                NotControl = true,
            };

            ItemCell = new MirItemCell
            {
                BorderColour = Color.Lime,
                GridType = MirGridType.DropPanel,
                Library = Libraries.Items,
                Parent = this,
                Size = new Size(44, 38),
                Location = new Point(slotBox.Location.X + 16, slotBox.Location.Y + 18),
            };
            ItemCell.Click += (o, e) => ItemCell_Click();

            InfoLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(c.X + 92, c.Y + 8),
                Size = new Size(c.Width - 100, 34),
                DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter,
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                Parent = this,
                NotControl = true,
            };

            HoldButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 92, c.Y + 48), Size = new Size(c.Width - 100, 24), Text = UiKit.L("连续模式", "Hold Mode") };
            HoldButton.Click += (o, e) => Hold = !Hold;

            ConfirmButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 10, f.Y + 1), Size = new Size(106, 22), Text = UiKit.L("确认执行", "Confirm") };
            ConfirmButton.Click += (o, e) => Confirm();

            var closeBtn = new MirSkinButton { Parent = this, Location = new Point(f.Right - 96, f.Y + 1), Size = new Size(86, 22), Text = UiKit.L("关 闭", "Close") };
            closeBtn.Click += (o, e) => Hide();

            BeforeDraw += NPCDropPanel_BeforeDraw;
            AfterDraw += NPCDropPanel_AfterDraw;
        }

        private void NPCDropPanel_AfterDraw(object sender, EventArgs e)
        {
            HoldButton.Active = Hold;
            HoldButton.Selected = Hold;
        }

        private void NPCDropPanel_Click(object sender, EventArgs e)
        {
            MouseEventArgs me = e as MouseEventArgs;

            if (me == null) return;
            int x = me.X - DisplayLocation.X;
            int y = me.Y - DisplayLocation.Y;

            if (new Rectangle(20, 55, 75, 75).Contains(x, y))
                ItemCell_Click();
        }

        private void Confirm()
        {
            if (TargetItem == null) return;

            switch (PType)
            {
                case PanelType.Sell:
                    if (TargetItem.Info.Bind.HasFlag(BindMode.DontSell))
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CannotSellItem), ChatType.System);
                        return;
                    }
                    if (GameScene.Gold + TargetItem.Price() / 2 <= uint.MaxValue)
                    {
                        Network.Enqueue(new C.SellItem { UniqueID = TargetItem.UniqueID, Count = TargetItem.Count });
                        TargetItem = null;
                        return;
                    }
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CannotCarryMoreGold), ChatType.System);
                    break;
                case PanelType.Repair:
                    if (TargetItem.Info.Bind.HasFlag(BindMode.DontRepair))
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CannotRepairItem), ChatType.System);
                        return;
                    }
                    if (GameScene.Gold >= TargetItem.RepairPrice() * GameScene.NPCRate)
                    {
                        Network.Enqueue(new C.RepairItem { UniqueID = TargetItem.UniqueID });
                        TargetItem = null;
                        return;
                    }
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LowGold), ChatType.System);
                    break;
                case PanelType.SpecialRepair:
                    if ((TargetItem.Info.Bind.HasFlag(BindMode.DontRepair)) || (TargetItem.Info.Bind.HasFlag(BindMode.NoSRepair)))
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CannotRepairItem), ChatType.System);
                        return;
                    }
                    if (GameScene.Gold >= (TargetItem.RepairPrice() * 3) * GameScene.NPCRate)
                    {
                        Network.Enqueue(new C.SRepairItem { UniqueID = TargetItem.UniqueID });
                        TargetItem = null;
                        return;
                    }
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LowGold), ChatType.System);
                    break;
                case PanelType.Consign:
                    if (TargetItem.Info.Bind.HasFlag(BindMode.DontStore) || TargetItem.Info.Bind.HasFlag(BindMode.DontSell))
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CannotConsignItem), ChatType.System);
                        return;
                    }
                    MirAmountBox box = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConsignmentPrice), TargetItem.Image, Globals.MaxConsignment, Globals.MinConsignment)
                    {
                        InputTextBox = { Text = string.Empty },
                        Amount = 0
                    };

                    box.Show();
                    box.OKButton.Click += (o, e) =>
                    {
                        Network.Enqueue(new C.ConsignItem { UniqueID = TargetItem.UniqueID, Price = box.Amount, Type = MarketPanelType.Consign });
                        TargetItem = null;
                    };
                    return;
                case PanelType.Disassemble:
                    Network.Enqueue(new C.DisassembleItem { UniqueID = TargetItem.UniqueID });
                    break;
                case PanelType.Downgrade:
                    Network.Enqueue(new C.DowngradeAwakening { UniqueID = TargetItem.UniqueID });
                    break;
                case PanelType.Reset:
                    if (TargetItem.Info.NeedIdentify == false)
                    {
                        Network.Enqueue(new C.ResetAddedItem { UniqueID = TargetItem.UniqueID });
                    }
                    break;
                case PanelType.Refine:

                    for (int i = 0; i < GameScene.Scene.RefineDialog.Grid.Length; i++)
                    {
                        if (GameScene.Scene.RefineDialog.Grid[i].Item != null)
                        {
                            if (GameScene.Gold >= ((TargetItem.Info.RequiredAmount * 10) * GameScene.NPCRate))
                            {
                                Network.Enqueue(new C.RefineItem { UniqueID = TargetItem.UniqueID });
                                TargetItem = null;
                                return;
                            }
                            GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.YouDontHaveEnoughGoldToRefine), TargetItem.FriendlyName), ChatType.System);
                            return;
                        }

                    }
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.YouHaventDepositedItemsToRefine), TargetItem.FriendlyName), ChatType.System);
                    break;
                case PanelType.CheckRefine:

                    if (TargetItem.RefineAdded == 0)
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ItemHasntBeenRefinedNoChecking), TargetItem.FriendlyName), ChatType.System);
                        return;
                    }
                    Network.Enqueue(new C.CheckRefine { UniqueID = TargetItem.UniqueID });
                    break;

                case PanelType.ReplaceWedRing:

                    if (TargetItem.Info.Type != ItemType.Ring)
                    {
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ItemIsNotRing), TargetItem.FriendlyName), ChatType.System);
                        return;
                    }

                    Network.Enqueue(new C.ReplaceWedRing { UniqueID = TargetItem.UniqueID });
                    break;
            }


            TargetItem = null;
            OldCell.Locked = false;
            OldCell = null;
        }

        private void ItemCell_Click()
        {
            if (OldCell != null)
            {
                OldCell.Locked = false;
                TargetItem = null;
                OldCell = null;
            }

            if (GameScene.SelectedCell != null && PType == PanelType.Disassemble)
            {
                if (GameScene.SelectedCell.Item.Info.Grade != ItemGrade.None &&
                    GameScene.SelectedCell.Item.Info.Type != ItemType.Awakening)
                {
                    TargetItem = GameScene.SelectedCell.Item;
                    OldCell = GameScene.SelectedCell;
                    OldCell.Locked = true;
                    GameScene.SelectedCell = null;
                    return;
                }
            }

            if (GameScene.SelectedCell != null && PType == PanelType.Downgrade)
            {
                if (GameScene.SelectedCell.Item.Awake.GetAwakeLevel() != 0)
                {
                    TargetItem = GameScene.SelectedCell.Item;
                    OldCell = GameScene.SelectedCell;
                    OldCell.Locked = true;
                    GameScene.SelectedCell = null;
                    return;
                }
            }

            if (GameScene.SelectedCell != null && PType == PanelType.Reset)
            {
                if (GameScene.SelectedCell.Item.IsAdded)
                {
                    TargetItem = GameScene.SelectedCell.Item;
                    OldCell = GameScene.SelectedCell;
                    OldCell.Locked = true;
                    GameScene.SelectedCell = null;
                    return;
                }
            }

            if (GameScene.SelectedCell != null && (PType == PanelType.Disassemble || PType == PanelType.Downgrade || PType == PanelType.Reset))
            {
                GameScene.SelectedCell.Locked = false;
                GameScene.SelectedCell = null;
                return;
            }

            //////////////////////////////////////

            if (GameScene.SelectedCell == null || GameScene.SelectedCell.GridType != MirGridType.Inventory ||
                (PType != PanelType.Sell && PType != PanelType.Consign && GameScene.SelectedCell.Item != null && GameScene.SelectedCell.Item.Info.Durability == 0))
                return;
            /*
            if (GameScene.SelectedCell.Item != null && (GameScene.SelectedCell.Item.Info.StackSize > 1 && GameScene.SelectedCell.Item.Count > 1))
            {
                MirAmountBox amountBox = new MirAmountBox("Sell Amount:", GameScene.SelectedCell.Item.Image, GameScene.SelectedCell.Item.Count);

                amountBox.OKButton.Click += (o, a) =>
                {
                    TargetItem = GameScene.SelectedCell.Item.Clone();
                    TargetItem.Count = amountBox.Amount;

                    OldCell = GameScene.SelectedCell;
                    OldCell.Locked = true;
                    GameScene.SelectedCell = null;
                    if (Hold) Confirm();
                };

                amountBox.Show();
            }
            else
            {
                TargetItem = GameScene.SelectedCell.Item;
                OldCell = GameScene.SelectedCell;
                OldCell.Locked = true;
                GameScene.SelectedCell = null;
                if (Hold) Confirm();
            }
            */
            TargetItem = GameScene.SelectedCell.Item;
            OldCell = GameScene.SelectedCell;
            OldCell.Locked = true;
            GameScene.SelectedCell = null;
            if (Hold) Confirm();
        }

        private void NPCDropPanel_BeforeDraw(object sender, EventArgs e)
        {
            string text;

            HoldButton.Visible = true;
            ConfirmButton.Visible = true;

            switch (PType)
            {
                case PanelType.Sell:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Sale);
                    break;
                case PanelType.Repair:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Repair);
                    break;
                case PanelType.SpecialRepair:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SpecialRepair);
                    break;
                case PanelType.Consign:
                    InfoLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Consignment);
                    return;
                case PanelType.Disassemble:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemWillBeDestroyed);
                    HoldButton.Visible = false;
                    break;
                case PanelType.Downgrade:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Downgrade);
                    HoldButton.Visible = false;
                    break;
                case PanelType.Reset:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Reset);
                    HoldButton.Visible = false;
                    break;
                case PanelType.Refine:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Refine);
                    HoldButton.Visible = false;
                    GameScene.Scene.RefineDialog.Show();
                    break;
                case PanelType.CheckRefine:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CheckRefine);
                    HoldButton.Visible = false;
                    break;
                case PanelType.ReplaceWedRing:
                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ReplaceWedRing);
                    HoldButton.Visible = false;
                    break;

                default: return;
            }

            if (TargetItem != null)
            {

                switch (PType)
                {
                    case PanelType.Sell:
                        text += (TargetItem.Price() / 2).ToString();
                        break;
                    case PanelType.Repair:
                        text += (TargetItem.RepairPrice() * GameScene.NPCRate).ToString();
                        break;
                    case PanelType.SpecialRepair:
                        text += ((TargetItem.RepairPrice() * 3) * GameScene.NPCRate).ToString();
                        break;
                    case PanelType.Disassemble:
                        text += TargetItem.DisassemblePrice().ToString();
                        break;
                    case PanelType.Downgrade:
                        text += TargetItem.DowngradePrice().ToString();
                        break;
                    case PanelType.Reset:
                        text += TargetItem.ResetPrice().ToString();
                        break;
                    case PanelType.Refine:
                        text += ((TargetItem.Info.RequiredAmount * 10) * GameScene.NPCRate).ToString();
                        break;
                    case PanelType.ReplaceWedRing:
                        text += ((TargetItem.Info.RequiredAmount * 10) * GameScene.NPCRate).ToString();
                        break;
                    default: return;
                }

                text += GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Gold2);
            }

            InfoLabel.Text = text;
        }

        public override void Hide()
        {
            if (OldCell != null)
            {
                OldCell.Locked = false;
                TargetItem = null;
                OldCell = null;
            }
            Visible = false;
        }
        public override void Show()
        {
            Hold = false;
            GameScene.Scene.InventoryDialog.Show();
            Visible = true;
        }
    }
    public sealed class NPCAwakeDialog : MirWindowFrame
    {

        public MirSkinButton UpgradeButton, CloseButton;
        public MirItemCell[] ItemCells = new MirItemCell[7];
        public MirDropDownBox SelectAwakeType;
        public AwakeType CurrentAwakeType = AwakeType.None;
        public MirLabel GoldLabel, NeedItemLabel1, NeedItemLabel2;

        public static UserItem[] Items = new UserItem[7];
        public static int[] ItemsIdx = new int[7];

        public NPCAwakeDialog()
        {
            const int w = 326, h = 426;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Sort = true;
            Movable = true;
            Title = UiKit.L("装备觉醒强化", "Item Awakening");
            Size = new Size(w, h);
            Location = new Point(20, 40);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            var stage = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 224), NotControl = true };
            _ = new MirLabel { Parent = stage, AutoSize = false, Location = new Point(10, 8), Size = new Size(140, 18), ForeColour = UiKit.GoldTitleColour, OutLine = true, NotControl = true, Text = UiKit.L("觉醒属性类型", "Awake Type") };
            _ = new MirLabel { Parent = stage, AutoSize = false, Location = new Point(172, 8), Size = new Size(110, 18), DrawFormat = TextFormatFlags.HorizontalCenter, ForeColour = UiKit.GoldTitleColour, OutLine = true, NotControl = true, Text = UiKit.L("目标装备", "Target Gear") };
            _ = new MirLabel { Parent = stage, AutoSize = false, Location = new Point(160, 102), Size = new Size(134, 18), DrawFormat = TextFormatFlags.HorizontalCenter, ForeColour = UiKit.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKit.L("觉醒材料槽 (4格)", "Material Slots") };

            ItemCells[0] = new MirItemCell { BorderColour = Color.Lime, GridType = MirGridType.AwakenItem, Library = Libraries.Items, Parent = this, Size = new Size(42, 36), Location = new Point(c.X + 206, c.Y + 38), ItemSlot = 0 };
            ItemCells[3] = new MirItemCell { BorderColour = Color.Lime, GridType = MirGridType.AwakenItem, Library = Libraries.Items, Parent = this, Size = new Size(40, 34), Location = new Point(c.X + 178, c.Y + 128), ItemSlot = 3 };
            ItemCells[4] = new MirItemCell { BorderColour = Color.Lime, GridType = MirGridType.AwakenItem, Library = Libraries.Items, Parent = this, Size = new Size(40, 34), Location = new Point(c.X + 232, c.Y + 128), ItemSlot = 4 };
            ItemCells[5] = new MirItemCell { BorderColour = Color.Lime, GridType = MirGridType.AwakenItem, Library = Libraries.Items, Parent = this, Size = new Size(40, 34), Location = new Point(c.X + 178, c.Y + 174), ItemSlot = 5 };
            ItemCells[6] = new MirItemCell { BorderColour = Color.Lime, GridType = MirGridType.AwakenItem, Library = Libraries.Items, Parent = this, Size = new Size(40, 34), Location = new Point(c.X + 232, c.Y + 174), ItemSlot = 6 };

            SelectAwakeType = new MirDropDownBox()
            {
                Parent = this,
                Location = new Point(c.X + 14, c.Y + 38),
                Size = new Size(136, 22),
                ForeColour = UiKit.WarmBodyColour,
                Visible = true,
                Enabled = true,
            };
            SelectAwakeType.ValueChanged += (o, e) => OnAwakeTypeSelect(SelectAwakeType._WantedIndex);

            var reqBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 234), Size = new Size(c.Width - 8, 96), NotControl = true };
            _ = new MirLabel { Parent = reqBox, AutoSize = false, Location = new Point(10, 6), Size = new Size(reqBox.Size.Width - 20, 16), ForeColour = UiKit.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKit.L("所需材料与金币费用", "Required Materials & Cost") };

            ItemCells[1] = new MirItemCell { BorderColour = Color.Lime, GridType = MirGridType.AwakenItem, Library = Libraries.Items, Parent = this, Size = new Size(38, 34), Location = new Point(c.X + 16, c.Y + 260), ItemSlot = 1, Enabled = false };
            NeedItemLabel1 = new MirLabel { AutoSize = true, Location = new Point(c.X + 60, c.Y + 268), Parent = this, ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true };

            ItemCells[2] = new MirItemCell { BorderColour = Color.Lime, GridType = MirGridType.AwakenItem, Library = Libraries.Items, Parent = this, Size = new Size(38, 34), Location = new Point(c.X + 162, c.Y + 260), ItemSlot = 2, Enabled = false };
            NeedItemLabel2 = new MirLabel { AutoSize = true, Location = new Point(c.X + 206, c.Y + 268), Parent = this, ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true };

            GoldLabel = new MirLabel { AutoSize = true, Location = new Point(c.X + 16, c.Y + 304), Parent = this, ForeColour = UiKit.GoldValueColour, OutLine = true, NotControl = true };

            UpgradeButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(w / 2 - 58, f.Y + 1), Size = new Size(116, 22), Text = UiKit.L("确认觉醒", "Awaken") };
            UpgradeButton.Click += (o, e) => Awakening();
        }

        public void ItemCellClear()
        {
            if (ItemCells[1].Item != null)
            {
                ItemCells[1].Item = null;
            }
            if (ItemCells[2].Item != null)
            {
                ItemCells[2].Item = null;
            }


            NeedItemLabel2.Text = "";
            NeedItemLabel1.Text = "";
            GoldLabel.Text = "";
        }

        public void ItemCell_Click()
        {
            ItemCellClear();
            SelectAwakeType.Items.Clear();

            if (Items[0] == null)
            {
                SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectUpgradeItem));
                SelectAwakeType.SelectedIndex = SelectAwakeType.Items.Count - 1;
                CurrentAwakeType = AwakeType.None;
            }
            else
            {
                if (Items[0].Awake.GetAwakeLevel() == 0)
                {
                    SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectUpgradeType));
                    if (Items[0].Info.Type == ItemType.Weapon)
                    {
                        SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BraveryGlyph));
                        SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MagicGlyph));
                        SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SoulGlyph));
                    }
                    else if (Items[0].Info.Type == ItemType.Helmet)
                    {
                        SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ProtectionGlyph));
                        SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EvilSlayerGlyph));
                    }
                    else
                    {
                        SelectAwakeType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BodyGlyph));
                    }
                }
                else
                {
                    SelectAwakeType.Items.Add(getAwakeTypeText(Items[0].Awake.Type));
                    if (CurrentAwakeType != Items[0].Awake.Type)
                    {
                        CurrentAwakeType = Items[0].Awake.Type;
                        OnAwakeTypeSelect(0);
                    }
                }
            }
        }

        public string getAwakeTypeText(AwakeType type)
        {
            string typeName = "";
            if (type == AwakeType.DC)
            {
                typeName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BraveryGlyph);
            }
            else if (type == AwakeType.MC)
            {
                typeName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MagicGlyph);
            }
            else if (type == AwakeType.SC)
            {
                typeName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SoulGlyph);
            }
            else if (type == AwakeType.AC)
            {
                typeName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ProtectionGlyph);
            }
            else if (type == AwakeType.MAC)
            {
                typeName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EvilSlayerGlyph);
            }
            else if (type == AwakeType.HPMP)
            {
                typeName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BodyGlyph);
            }
            else
            {
                typeName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectUpgradeItem);
            }

            return typeName;
        }

        public AwakeType getAwakeType(string typeName)
        {
            AwakeType type = AwakeType.None;
            if (typeName == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BraveryGlyph))
            {
                type = AwakeType.DC;
            }
            else if (typeName == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MagicGlyph))
            {
                type = AwakeType.MC;
            }
            else if (typeName == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SoulGlyph))
            {
                type = AwakeType.SC;
            }
            else if (typeName == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ProtectionGlyph))
            {
                type = AwakeType.AC;
            }
            else if (typeName == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EvilSlayerGlyph))
            {
                type = AwakeType.MAC;
            }
            else if (typeName == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BodyGlyph))
            {
                type = AwakeType.HPMP;
            }
            else
            {
                type = AwakeType.None;
            }

            return type;
        }

        public void OnAwakeTypeSelect(int Index)
        {
            SelectAwakeType.SelectedIndex = Index;

            AwakeType type = getAwakeType(SelectAwakeType.Items[SelectAwakeType.SelectedIndex]);
            CurrentAwakeType = type;
            if (type != AwakeType.None)
            {
                Network.Enqueue(new C.AwakeningNeedMaterials { UniqueID = Items[0].UniqueID, Type = type });
            }
        }

        public void setNeedItems(ItemInfo[] Materials, byte[] MaterialsCount)
        {
            if (MaterialsCount[0] != 0)
            {
                ItemCells[1].Item = new UserItem(Materials[0]);
                ItemCells[1].Item.Count = MaterialsCount[0];
                NeedItemLabel1.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.NeedItemQuantity), Regex.Replace(ItemCells[1].Item.Info.Name, @"[\d-]", string.Empty), MaterialsCount[0].ToString());
            }
            else
            {
                ItemCells[1].Item = null;
                NeedItemLabel1.Text = "";
            }

            if (MaterialsCount[1] != 0)
            {
                ItemCells[2].Item = new UserItem(Materials[1]);
                ItemCells[2].Item.Count = MaterialsCount[1];
                NeedItemLabel2.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.NeedItemQuantity), Regex.Replace(ItemCells[2].Item.Info.Name, @"[\d-]", string.Empty), MaterialsCount[1].ToString());
            }
            else
            {
                ItemCells[2].Item = null;
                NeedItemLabel2.Text = "";
            }

            if (ItemCells[0].Item != null)
                GoldLabel.Text = ItemCells[0].Item.AwakeningPrice().ToString();
        }

        public bool CheckNeedMaterials()
        {
            int maxEqual = (Items[1] == null || Items[2] == null) ? 1 : 2;
            int equal = 0;
            for (int i = 1; i < 3; i++)
            {
                if (Items[i] == null) continue;
                for (int j = 3; j < 5; j++)
                {
                    if (Items[j] == null) continue;
                    if (Items[i].Info.Name == Items[j].Info.Name &&
                        Items[i].Count <= Items[j].Count)
                        equal++;
                }
            }
            return equal >= maxEqual;
        }

        public void Awakening()
        {
            if (CheckNeedMaterials())
            {
                AwakeType type = getAwakeType(SelectAwakeType.Items[SelectAwakeType.SelectedIndex]);

                if (type != AwakeType.None)
                {
                    Network.Enqueue(new C.Awakening { UniqueID = Items[0].UniqueID, Type = type });
                    MapControl.AwakeningAction = true;
                }
            }
        }

        public override void Hide()
        {
            foreach (var item in ItemCells)
            {
                if (item.Item != null)
                {
                    Network.Enqueue(new C.AwakeningLockedItem { UniqueID = item.Item.UniqueID, Locked = false });
                    item.Item = null;
                }
            }

            for (int i = 0; i < ItemsIdx.Length; i++)
            {
                ItemsIdx[i] = 0;
            }

            ItemCell_Click();
            Visible = false;
        }

        public override void Show()
        {
            Visible = true;

            //GameScene.Scene.InventoryDialog.Location = new Point(Size.Width + 5, 0);
            GameScene.Scene.InventoryDialog.Location = new Point(Size.Width + 5, Location.Y);
            GameScene.Scene.InventoryDialog.Show();
        }
    }
    public sealed class CraftDialog : MirWindowFrame
    {
        public UserItem RecipeItem;
        public ClientRecipeInfo Recipe;

        private const int _toolCount = 3;
        private const int _ingredientCount = 6;
        private static int _totalCount { get { return _toolCount + _ingredientCount; } }

        public static UserItem[] Slots = new UserItem[_totalCount];
        public static UserItem[] ShadowItems = new UserItem[_totalCount];

        public Dictionary<MirItemCell, ulong> Selected = new Dictionary<MirItemCell, ulong>();

        public MirItemCell[] Grid;

        public MirSkinButton CraftButton, AutoFillButton, CloseButton;

        public MirLabel RecipeLabel;
        public MirLabel PossibilityLabel;
        public MirLabel GoldLabel;

        public CraftDialog()
        {
            const int w = 380, h = 296;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Sort = true;
            Movable = true;
            Title = "";
            Size = new Size(w, h);
            Location = new Point(312, 248);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;
            var hRect = HeaderBounds;
            BeforeDraw += CraftDialog_BeforeDraw;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            RecipeLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(32, 4),
                Size = new Size(Math.Max(40, w - 64), Math.Max(18, hRect.Height)),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 9.5F, FontStyle.Bold),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("道具锻造合成", "Item Crafting"),
            };

            _ = new MirSectionHeader { Parent = this, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 22), Text = UiKit.L("所需工具 (上) · 合成材料 (下)", "Tools (Top) · Ingredients (Bottom)") };

            var slotBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 30), Size = new Size(c.Width - 8, 108), NotControl = true };

            Grid = new MirItemCell[_totalCount];
            int toolStartX = slotBox.Location.X + (slotBox.Size.Width - 3 * 54 + 14) / 2;
            int ingStartX = slotBox.Location.X + (slotBox.Size.Width - 6 * 46 + 6) / 2;
            for (int x = 0; x < _totalCount; x++)
            {
                if (x >= _toolCount)
                {
                    Grid[x] = new MirItemCell
                    {
                        ItemSlot = x,
                        GridType = MirGridType.Craft,
                        Library = Libraries.Items,
                        Parent = this,
                        Size = new Size(40, 34),
                        Location = new Point(ingStartX + (x - _toolCount) * 46, slotBox.Location.Y + 60),
                    };
                }
                else
                {
                    Grid[x] = new MirItemCell
                    {
                        ItemSlot = x,
                        GridType = MirGridType.Craft,
                        Library = Libraries.Items,
                        Parent = this,
                        Size = new Size(40, 34),
                        Location = new Point(toolStartX + x * 54, slotBox.Location.Y + 14),
                    };
                }
                Grid[x].Click += Grid_Click;
            }

            var metaBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 144), Size = new Size(c.Width - 8, 56), NotControl = true };
            PossibilityLabel = new MirLabel
            {
                AutoSize = false,
                ForeColour = UiKit.PositiveColour,
                OutLine = true,
                Parent = metaBox,
                Location = new Point(10, 6),
                Size = new Size(metaBox.Size.Width - 20, 20),
                Font = new Font(Settings.FontName, 8.5F),
                Visible = true,
                NotControl = true,
                Text = UiKit.L("请选择配方查看成功率", "Select a recipe"),
            };

            GoldLabel = new MirLabel
            {
                AutoSize = false,
                ForeColour = UiKit.GoldValueColour,
                OutLine = true,
                Parent = metaBox,
                Location = new Point(10, 28),
                Size = new Size(metaBox.Size.Width - 20, 20),
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                Visible = true,
                NotControl = true,
                Text = UiKit.L("所需金币：0", "Gold: 0"),
            };

            AutoFillButton = new MirSkinButton { Parent = this, Location = new Point(f.X + 6, f.Y + 1), Size = new Size(96, 22), Text = UiKit.L("自动放入", "Auto-Fill") };
            AutoFillButton.Click += (o, e) => AutoFill();

            CraftButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 108, f.Y + 1), Size = new Size(106, 22), Text = UiKit.L("开始打造", "Craft"), Enabled = false };
            CraftButton.Click += (o, e) => CraftItem();

            var closeBtn = new MirSkinButton { Parent = this, Location = new Point(f.Right - 84, f.Y + 1), Size = new Size(78, 22), Text = UiKit.L("关 闭", "Close") };
            closeBtn.Click += (o, e) => Hide();
        }

        void CraftDialog_BeforeDraw(object sender, EventArgs e)
        {
            if (!GameScene.Scene.InventoryDialog.Visible)
            {
                Hide();
                return;
            }
        }

        private void Grid_Click(object sender, EventArgs e)
        {
            MirItemCell cell = (MirItemCell)sender;

            if (cell == null || cell.ShadowItem == null)
                return;

            if (GameScene.SelectedCell == null || GameScene.SelectedCell.GridType != MirGridType.Inventory || GameScene.SelectedCell.Locked)
                return;

            if (GameScene.SelectedCell.Item.Info != cell.ShadowItem.Info || cell.Item != null)
                return;

            if (cell.ItemSlot >= _toolCount)
            {
                if (GameScene.SelectedCell.Item.Count < cell.ShadowItem.Count)
                    return;

                if (cell.ShadowItem.CurrentDura < cell.ShadowItem.MaxDura && GameScene.SelectedCell.Item.CurrentDura < cell.ShadowItem.CurrentDura)
                    return;
            }
            else
            {
                if (GameScene.SelectedCell.Item.CurrentDura < 1000M)
                    return;
            }

            cell.Item = GameScene.SelectedCell.Item;

            Selected.Add(GameScene.SelectedCell, GameScene.SelectedCell.Item.UniqueID);
            GameScene.SelectedCell.Locked = true;
            GameScene.SelectedCell = null;

            RefreshCraftCells(RecipeItem);
        }

        public override void Hide()
        {
            if (!Visible) return;

            Visible = false;

            ResetCells();
        }

        public override void Show()
        {
            Visible = true;

            Location = new Point(GameScene.Scene.InventoryDialog.Location.X - 12, GameScene.Scene.InventoryDialog.Location.Y + 236);
        }

        private void AutoFill()
        {
            ResetCells(false);

            if (RecipeItem == null) return;

            List<int> usedSlots = new List<int>();

            int j = 0;
            foreach (var tool in Recipe.Tools)
            {
                for (int i = 0; i < UserObject.User.Inventory.Length; i++)
                {
                    if (usedSlots.Contains(i)) continue;

                    var slot = UserObject.User.Inventory[i];

                    if (slot == null || tool.Info.Index != slot.Info.Index || slot.CurrentDura < 1000M) continue;

                    var cell = GameScene.Scene.InventoryDialog.GetCell(slot.UniqueID) ?? GameScene.Scene.BeltDialog.GetCell(slot.UniqueID);

                    if (cell.Locked) continue;

                    Selected.Add(cell, cell.Item.UniqueID);
                    cell.Locked = true;

                    Grid[j].Item = cell.Item;
                    break;
                }

                j++;
            }

            j = 3;
            foreach (var ingredient in Recipe.Ingredients)
            {
                for (int i = 0; i < UserObject.User.Inventory.Length; i++)
                {
                    if (usedSlots.Contains(i)) continue;

                    var slot = UserObject.User.Inventory[i];

                    if (slot == null || ingredient.Info.Index != slot.Info.Index) continue;
                    if (slot.Count < ingredient.Count) continue;
                    if (ingredient.CurrentDura < ingredient.MaxDura && slot.CurrentDura < ingredient.CurrentDura) continue;

                    var cell = GameScene.Scene.InventoryDialog.GetCell(slot.UniqueID) ?? GameScene.Scene.BeltDialog.GetCell(slot.UniqueID);

                    if (cell.Locked) continue;

                    Selected.Add(cell, cell.Item.UniqueID);
                    cell.Locked = true;

                    Grid[j].Item = cell.Item;
                    break;
                }

                j++;
            }

            RefreshCraftCells(RecipeItem);
        }

        private void CraftItem()
        {
            if (RecipeItem == null) return;

            if (Selected.Count < Recipe.Tools.Count + Recipe.Ingredients.Count) return;

            ushort max = 99;

            //Max quantity based on available ingredients/tools
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i] == null || Grid[i].Item == null) continue;

                ushort temp = 0;
                if (i >= _toolCount)
                {
                    temp = (ushort)(Grid[i].Item.Count / Grid[i].ShadowItem.Count);
                }
                else
                {
                    temp = (ushort)Math.Floor(Grid[i].Item.CurrentDura / 1000M);
                }

                if (temp < max) max = temp;
            }

            if (max > (RecipeItem.Info.StackSize / RecipeItem.Count))
            {
                max = (ushort)(RecipeItem.Info.StackSize / RecipeItem.Count);
            }

            //TODO - Check Max slots spare against slots to be used (stacksize/quantity)
            //TODO - GetMaxItemGain

            if (max == 1)
            {
                if (Recipe.Gold > GameScene.Gold)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouDoNotHaveEnoughGold), ChatType.System);
                    return;
                }

            }

            if (max > 1)
            {
                MirAmountBox amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CraftAmount), RecipeItem.Info.Image, max, 0, max);

                amountBox.OKButton.Click += (o, e) =>
                {
                    if (amountBox.Amount > 0)
                    {
                        if (!HasCraftItems((ushort)amountBox.Amount))
                        {
                            GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouDoNotHaveRequiredToolsOrIngredients), ChatType.System);
                            return;
                        }
                        
                        if ((Recipe.Gold * amountBox.Amount) > GameScene.Gold)
                        {
                            GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouDoNotHaveEnoughGold), ChatType.System);
                            return;
                        }

                        Network.Enqueue(new C.CraftItem
                        {
                            UniqueID = RecipeItem.UniqueID,
                            Count = (ushort)amountBox.Amount,
                            Slots = Selected.Select(x => x.Key.ItemSlot).ToArray()
                        });
                    }
                };

                amountBox.Show();
            }
            else
            {
                Network.Enqueue(new C.CraftItem
                {
                    UniqueID = RecipeItem.UniqueID,
                    Count = 1,
                    Slots = Selected.Select(x => x.Key.ItemSlot).ToArray()
                });
            }
        }

        private bool HasCraftItems(ushort count)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].ShadowItem == null) continue;

                if (i >= _toolCount)
                {
                    if (Grid[i].Item == null || Grid[i].Item.Count < (Grid[i].ShadowItem.Count * count)) return false;
                }
                else
                {
                    if (Grid[i].Item == null || (uint)Math.Floor(Grid[i].Item.CurrentDura / 1000M) < count) return false;
                }
            }

            return true;
        }

        public void ResetCells(bool clearRecipe = true)
        {
            if (clearRecipe)
            {
                RecipeItem = null;
            }

            for (int j = 0; j < Grid.Length; j++)
            {
                Slots[j] = null;
                ShadowItems[j] = null;
            }

            foreach (var key in Selected.Keys)
            {
                key.Locked = false;
            }

            Selected.Clear();
        }

        public MirItemCell GetCell(ulong id)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].Item == null || Grid[i].Item.UniqueID != id) continue;
                return Grid[i];
            }

            return null;
        }

        public void UpdateCraftCells()
        {
            List<MirItemCell> invalidCells = new List<MirItemCell>();

            foreach (var key in Selected.Keys)
            {
                MirItemCell cell = key;
                ulong oldItem = Selected[key];

                if (cell.Item == null || cell.Item.UniqueID != oldItem || (cell.Item.MaxDura > 1000M && cell.Item.CurrentDura < 1000M))
                {
                    MirItemCell gridCell = GetCell(oldItem);

                    if (gridCell != null)
                    {
                        gridCell.Item = null;
                    }
                    cell.Locked = false;

                    invalidCells.Add(key);
                }
            }

            foreach (var cell in invalidCells)
            {
                Selected.Remove(cell);
            }

            RefreshCraftCells(RecipeItem);
        }

        public void RefreshCraftCells(UserItem selectedItem)
        {
            RecipeItem = selectedItem;

            CraftButton.Enabled = true;
            CraftButton.GrayScale = false;

            Recipe = GameScene.RecipeInfoList.SingleOrDefault(x => x.Item.ItemIndex == selectedItem.ItemIndex);

            RecipeLabel.Text = Recipe.Item.FriendlyName;
            PossibilityLabel.Text = (UserObject.User.Stats[Stat.CraftRatePercent] > 0 ? $"{Math.Min(100, Recipe.Chance + UserObject.User.Stats[Stat.CraftRatePercent])}% (+{UserObject.User.Stats[Stat.CraftRatePercent]}%)" : $"{Recipe.Chance}%") + " Chance of Success";
            GoldLabel.Text = Recipe.Gold.ToString("###,###,##0");

            for (int i = 0; i < Slots.Length; i++)
            {
                bool need;

                if (i >= _toolCount)
                {
                    if ((i - _toolCount) >= Recipe.Ingredients.Count) continue;

                    ShadowItems[i] = Recipe.Ingredients[i - _toolCount];
                    need = Grid[i].Item == null || Grid[i].Item.Count < Grid[i].ShadowItem.Count;
                }
                else
                {
                    if (i >= Recipe.Tools.Count) continue;

                    ShadowItems[i] = Recipe.Tools[i];
                    need = Grid[i].Item == null || Grid[i].Item.Count < Grid[i].ShadowItem.Count;
                }

                if (need)
                {
                    CraftButton.Enabled = false;
                    CraftButton.GrayScale = true;
                }
            }
        }
    }
    public sealed class RefineDialog : MirWindowFrame
    {
        public MirItemCell[] Grid;
        public MirSkinButton RefineButton;

        public RefineDialog()
        {
            const int w = 248, h = 276;
            FooterStyle = WindowFooterStyle.HeavyBarClean;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("武器精炼炉", "Weapon Refine");
            Size = new Size(w, h);
            Location = new Point(16, 248);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            var box = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 6), Size = new Size(c.Width - 12, c.Height - 12), NotControl = true };

            Grid = new MirItemCell[4 * 4];
            const int cellW = 46, cellH = 40, slotW = 38, slotH = 34;
            int gx = box.Location.X + (box.Size.Width - 4 * cellW) / 2 + (cellW - slotW) / 2;
            int gy = box.Location.Y + (box.Size.Height - 4 * cellH) / 2 + (cellH - slotH) / 2;
            for (int x = 0; x < 4; x++)
            {
                for (int y = 0; y < 4; y++)
                {
                    int idx = 4 * y + x;
                    Grid[idx] = new MirItemCell
                    {
                        ItemSlot = idx,
                        GridType = MirGridType.Refine,
                        Library = Libraries.Items,
                        Parent = this,
                        Size = new Size(slotW, slotH),
                        Location = new Point(gx + x * cellW, gy + y * cellH),
                    };
                }
            }

            var cancelBtn = new MirSkinButton { Parent = this, Location = new Point(w / 2 - 44, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("取 消", "Cancel") };
            cancelBtn.Click += (o, e) => Hide();
        }

        public override void Hide()
        {
            if (!Visible) return;

            Visible = false;
            RefineCancel();
        }

        public void RefineCancel()
        {
            Network.Enqueue(new C.RefineCancel());
        }

        public void RefineReset()
        {
            for (int i = 0; i < Grid.Length; i++)
                Grid[i].Item = null;
        }



        public MirItemCell GetCell(ulong id)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].Item == null || Grid[i].Item.UniqueID != id) continue;
                return Grid[i];
            }
            return null;
        }

    }
    public sealed class StorageDialog : MirWindowFrame
    {
        public MirItemCell[] Grid;
        public MirSkinButton Storage1Button, Storage2Button, RentButton, ProtectButton, CloseButton, SortButton, DepositGoldButton, WithdrawGoldButton;
        public MirImageControl LockedPage;
        public MirLabel RentalLabel, StoragePasswordLabel;
        public MirTextBox SearchTextBox;
        private MirSkinTabBar _tabBar;
        private MirSkinInput _searchInput, _vaultAmountInput;
        private MirSkinCheckBox _passwordStatusCheck;
        private MirStatBadge _storageGoldBadge;
        private MirLabel _capacityLabel;
        private int _activePage; // 0..3 (40 slots each => 160 total)
        private bool _suppressTab;
        private bool _storageUnlocked;
        private bool _pendingOpenAfterPasswordSet;
        private bool _previewMode;

        public StorageDialog()
        {
            const int w = 486, h = 530;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("仓库保管员 · 个人仓库", "Personal Storage");
            Size = new Size(w, h);
            Location = new Point(16, 24);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            // Top MirSkinTabBar (1:1 BuildStorageDialogBlueprint)
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKit.L("仓库一页 (1-40)", "Page 1 (1-40)"),
                UiKit.L("仓库二页 (41-80)", "Page 2 (41-80)"),
                UiKit.L("贵重珍品 (81-120)", "Vault (81-120)"),
                UiKit.L("扩展四页 (121-160)", "Ext (121-160)"));
            _tabBar.SelectedChanged += (o, idx) =>
            {
                if (_previewMode || _suppressTab) return;
                RefreshStoragePage(idx);
            };

            // Hidden legacy tab proxies
            Storage1Button = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            Storage1Button.Click += (o, e) => RefreshStorage1();
            Storage2Button = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            Storage2Button.Click += (o, e) => RefreshStorage2();

            // Search input + Password status checkbox
            _searchInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 33),
                Size = new Size(268, 24),
                Placeholder = UiKit.L("快速检索仓库物品...", "Search storage items..."),
                MaxLength = 30,
            };
            SearchTextBox = _searchInput.InnerTextBox;
            SearchTextBox.TextBox.TextChanged += (o, e) => ApplyStorageSearchFilter();

            _passwordStatusCheck = new MirSkinCheckBox
            {
                Parent = this,
                Location = new Point(c.X + 280, c.Y + 36),
                Size = new Size(c.Width - 284, 18),
                Text = UiKit.L("仓库密码锁", "Storage Lock"),
                Checked = false,
            };
            _passwordStatusCheck.Click += (o, e) =>
            {
                if (_previewMode) return;
                _passwordStatusCheck.Checked = GameScene.User != null && GameScene.User.HasStoragePassword;
                ManageStoragePassword();
            };

            // 8x5 Item grid container (228px height, 44x40 pitch, 38x34 slots — 1:1 blueprint)
            int gridY = c.Y + 63;
            const int gridH = 228;
            var gridBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, gridY),
                Size = new Size(c.Width - 8, gridH),
                NotControl = true,
            };

            LockedPage = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                Location = gridBox.Location,
                Size = gridBox.Size,
                Visible = false,
                NotControl = true,
            };
            LockedPage.BeforeDraw += (o, e) =>
            {
                if (!LockedPage.Visible) return;
                DXManager.FillRect(new Rectangle(LockedPage.DisplayLocation, LockedPage.Size), Color.FromArgb(190, 16, 14, 12));
            };
            RentalLabel = new MirLabel
            {
                Parent = LockedPage,
                AutoSize = false,
                Location = new Point(16, gridH / 2 - 22),
                Size = new Size(gridBox.Size.Width - 32, 44),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                OutLine = true,
                NotControl = true,
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExpandedStorageLocked),
                ForeColour = UiKit.DangerColour,
            };
            StoragePasswordLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };

            Grid = new MirItemCell[160];
            const int cellW = 44, cellH = 40;
            const int slotW = 38, slotH = 34;
            int sx = gridBox.Location.X + (gridBox.Size.Width - 8 * cellW) / 2 + 3;
            int sy = gridBox.Location.Y + (gridH - 5 * cellH) / 2 + 3;

            for (int i = 0; i < Grid.Length; i++)
            {
                int local = i % 40;
                int col = local % 8;
                int row = local / 8;
                Grid[i] = new MirItemCell
                {
                    ItemSlot = i,
                    GridType = MirGridType.Storage,
                    Library = Libraries.Items,
                    Parent = this,
                    Size = new Size(slotW, slotH),
                    Location = new Point(sx + col * cellW, sy + row * cellH),
                    Visible = i < 40,
                };
            }

            // Gold Vault Box (1:1 BuildStorageDialogBlueprint)
            int vy = gridY + gridH + 10;
            _ = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, vy),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L("仓库金库 · 安全存取", "Personal Gold Vault"),
            };
            var vault = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, vy + 26),
                Size = new Size(c.Width - 8, 84),
                NotControl = true,
            };

            _ = new MirLabel
            {
                Parent = vault, AutoSize = false, Location = new Point(12, 12), Size = new Size(70, 18),
                Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true,
                Text = UiKit.L("已存金币：", "Vault Gold:"),
            };
            _storageGoldBadge = new MirStatBadge
            {
                Parent = vault,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(84, 9),
                Size = new Size(164, 22),
                PrimaryColour = UiKit.GoldValueColour,
                Bold = true,
                Text = "0",
            };
            _capacityLabel = new MirLabel
            {
                Parent = vault, AutoSize = false, Location = new Point(vault.Size.Width - 156, 12), Size = new Size(146, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(182, 208, 228), OutLine = true, NotControl = true,
                Text = UiKit.L("容量：0 / 80 格", "Used: 0 / 80"),
            };

            _vaultAmountInput = new MirSkinInput
            {
                Parent = vault,
                Location = new Point(12, 44),
                Size = new Size(194, 24),
                Placeholder = UiKit.L("输入存取金币数...", "Enter gold amount..."),
                MaxLength = 12,
            };

            DepositGoldButton = new MirSkinButton { Parent = vault, Location = new Point(214, 44), Size = new Size(106, 24), Text = UiKit.L("存入金币", "Deposit") };
            DepositGoldButton.Click += (o, e) => { if (!_previewMode) ExecuteVaultTransfer(true); };

            WithdrawGoldButton = new MirSkinButton { Parent = vault, Location = new Point(328, 44), Size = new Size(106, 24), Text = UiKit.L("取出金币", "Withdraw") };
            WithdrawGoldButton.Click += (o, e) => { if (!_previewMode) ExecuteVaultTransfer(false); };

            // Footer (1:1 BuildStorageDialogBlueprint)
            SortButton = new MirSkinButton { Parent = this, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(92, 22), Text = UiKit.L("一键整理", "Sort") };
            SortButton.Click += (o, e) => { if (!_previewMode) Network.Enqueue(new C.SortStorage()); };

            ProtectButton = new MirSkinButton { Parent = this, Location = new Point(f.X + 102, f.Y + 1), Size = new Size(92, 22), Text = UiKit.L("修改密码", "Password") };
            ProtectButton.Click += (o, e) => { if (!_previewMode) ManageStoragePassword(); };

            RentButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 200, f.Y + 1), Size = new Size(92, 22), Text = UiKit.L("扩充/续费", "Expand") };
            RentButton.Click += (o, e) =>
            {
                if (_previewMode || GameScene.User == null) return;
                MirMessageBox messageBox = GameScene.User.HasExpandedStorage
                    ? new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExtendYourRentalPeriod), MirMessageBoxButtons.OKCancel)
                    : new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExtraStorage), MirMessageBoxButtons.OKCancel);
                messageBox.OKButton.Click += (o1, a) => Network.Enqueue(new C.Chat { Message = "@ADDSTORAGE" });
                messageBox.Show();
            };

            var closeBtn = new MirSkinButton { Parent = this, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = UiKit.L("关 闭", "Close") };
            closeBtn.Click += (o, e) => Hide();

            BeforeDraw += (o, e) =>
            {
                if (!Visible || _previewMode) return;
                _storageGoldBadge.Text = GameScene.StorageGold.ToString("###,###,##0");
                DepositGoldButton.Enabled = GameScene.Gold > 0;
                WithdrawGoldButton.Enabled = GameScene.StorageGold > 0;
                if (GameScene.User != null)
                {
                    _passwordStatusCheck.Checked = GameScene.User.HasStoragePassword;
                    _passwordStatusCheck.Text = GameScene.User.HasStoragePassword
                        ? UiKit.L("仓库密码锁已启用", "Lock Enabled")
                        : UiKit.L("未启用密码锁", "Lock Disabled");
                    int maxCap = GameScene.User.HasExpandedStorage ? 160 : 80;
                    int used = 0;
                    if (GameScene.Storage != null)
                    {
                        for (int i = 0; i < Math.Min(maxCap, GameScene.Storage.Length); i++)
                            if (GameScene.Storage[i] != null) used++;
                    }
                    _capacityLabel.Text = UiKit.L($"容量：{used} / {maxCap} 格", $"Used: {used} / {maxCap}");
                }
            };
        }

        public void ApplyPreviewData(string title, UserItem[] demoItems, long vaultGold, int usedSlots, int maxSlots, string vaultAmountText)
        {
            _previewMode = true;
            Visible = true;
            Title = title;
            _tabBar.SetTabs("仓库一页 (1-40)", "仓库二页 (41-80)", "贵重珍品 (81-120)");
            _tabBar.SelectedIndex = 0;
            _passwordStatusCheck.Checked = true;
            _passwordStatusCheck.Text = "仓库密码锁已启用";
            _storageGoldBadge.Text = vaultGold.ToString("###,###,##0");
            _capacityLabel.Text = $"容量：{usedSlots} / {maxSlots} 格";
            _vaultAmountInput.Text = vaultAmountText;
            RentButton.Visible = false;
            LockedPage.Visible = false;
            for (int i = 0; i < Grid.Length; i++)
            {
                Grid[i].CustomItemArray = demoItems;
                Grid[i].Visible = i < 40;
            }
        }

        private void ExecuteVaultTransfer(bool deposit)
        {
            uint max = deposit ? GameScene.Gold : GameScene.StorageGold;
            if (max == 0) return;

            string raw = (_vaultAmountInput?.Text ?? string.Empty).Replace(",", "").Trim();
            if (uint.TryParse(raw, out uint typed) && typed > 0)
            {
                uint amt = Math.Min(typed, max);
                Network.Enqueue(new C.StorageGoldChange { Deposit = deposit, Amount = amt });
                _vaultAmountInput.Text = string.Empty;
                return;
            }

            string prompt = deposit
                ? UiKit.L("请输入要存入仓库的金币数量：", "Amount of gold to deposit:")
                : UiKit.L("请输入要从仓库取出的金币数量：", "Amount of gold to withdraw:");
            var box = new MirAmountBox(prompt, 116, max);
            box.OKButton.Click += (o, e) =>
            {
                if (box.Amount > 0)
                    Network.Enqueue(new C.StorageGoldChange { Deposit = deposit, Amount = box.Amount });
            };
            box.Show();
        }

        private void ApplyStorageSearchFilter()
        {
            string q = (SearchTextBox?.Text ?? string.Empty).Trim();
            bool filtering = q.Length > 0;
            for (int i = 0; i < Grid.Length; i++)
            {
                var cell = Grid[i];
                if (cell == null) continue;
                if (!filtering || cell.Item == null)
                {
                    cell.SearchDimmed = false;
                    cell.SearchHighlighted = false;
                }
                else
                {
                    string name = cell.Item.FriendlyName ?? cell.Item.Info?.Name ?? string.Empty;
                    bool match = name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    cell.SearchDimmed = !match;
                    cell.SearchHighlighted = match;
                }
            }
        }

        public override void Show()
        {
            if (GameScene.User == null) return;

            ProtectButton.Enabled = GameScene.User.RequireStoragePassword;

            if (!GameScene.User.RequireStoragePassword)
            {
                _storageUnlocked = true;
                GameScene.Scene.InventoryDialog.Location = new Point(Size.Width + 5, Location.Y);
                GameScene.Scene.InventoryDialog.Show();
                RefreshStorage1();
                Visible = true;
                return;
            }

            if (!GameScene.User.HasStoragePassword)
            {
                GameScene.Scene.NPCDialog.Hide();
                GameScene.Scene.InventoryDialog.Hide();
                ForceStoragePasswordSetup();
                return;
            }

            if (!_storageUnlocked)
            {
                GameScene.Scene.NPCDialog.Hide();
                GameScene.Scene.InventoryDialog.Hide();
                PromptStorageUnlock();
                return;
            }

            GameScene.Scene.InventoryDialog.Location = new Point(Size.Width + 5, Location.Y);
            GameScene.Scene.InventoryDialog.Show();
            RefreshStorage1();

            Visible = true;
        }

        public override void Hide()
        {
            _storageUnlocked = false;
            base.Hide();
        }

        public void HandleStorageUnlockResult(S.StorageUnlockResult p)
        {
            if (GameScene.User != null)
                GameScene.User.HasStoragePassword = p.HasPassword;

            switch (p.Result)
            {
                case 0:
                case 4:
                    _storageUnlocked = true;
                    Show();
                    return;
                case 1:
                    SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordNotAcceptable));
                    return;
                case 2:
                    SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordWrong));
                    return;
                case 3:
                    SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordUnavailable));
                    return;
            }
        }

        public void HandleStoragePasswordResult(S.StoragePasswordResult p)
        {
            bool hadPassword = GameScene.User != null && GameScene.User.HasStoragePassword;
            if (GameScene.User != null)
            {
                GameScene.User.HasStoragePassword = p.HasPassword;
                GameScene.User.StoragePasswordLastSet = p.LastSetTime;
            }
            StoragePasswordLabel.Visible = false;

            switch (p.Result)
            {
                case 0:
                    SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordUnavailable));
                    return;
                case 1:
                case 3:
                    SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordNotAcceptable));
                    return;
                case 2:
                    SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordWrong));
                    return;
                case 5:
                    SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordNoPasswordSet));
                    return;
                case 4:
                    _storageUnlocked = true;
                    if (p.Removing)
                    {
                        _pendingOpenAfterPasswordSet = false;
                        SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordRemoveSuccess));
                        _storageUnlocked = false;
                        Hide();
                        return;
                    }
                    if (hadPassword)
                        SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordChangeSuccess));
                    else
                        SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordSetSuccess));
                    if (_pendingOpenAfterPasswordSet)
                    {
                        _pendingOpenAfterPasswordSet = false;
                        Show();
                    }
                    return;
            }

            _pendingOpenAfterPasswordSet = false;
        }

        private void SendStorageSystemMessage(string message)
        {
            GameScene.Scene?.ChatDialog.ReceiveChat(message, ChatType.System);
        }

        private void ManageStoragePassword()
        {
            if (GameScene.User == null) return;
            if (!GameScene.User.RequireStoragePassword) return;

            if (!GameScene.User.HasStoragePassword)
            {
                BeginSetStoragePassword();
                return;
            }

            string prompt = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordChangePrompt);
            if (GameScene.User.StoragePasswordLastSet != DateTime.MinValue)
            {
                string lastSet = string.Format(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordLastSetLabel),
                    GameScene.User.StoragePasswordLastSet.ToString("g"));
                prompt = $"{prompt}{Environment.NewLine}{lastSet}";
            }

            MirMessageBox changePrompt = new MirMessageBox(prompt, MirMessageBoxButtons.OKCancel);
            changePrompt.OKButton.Click += (o, e) => BeginChangeStoragePassword();
            changePrompt.Show();
        }

        private void ForceStoragePasswordSetup()
        {
            _pendingOpenAfterPasswordSet = true;
            BeginSetStoragePassword(() => CancelStoragePasswordSetup(), true);
        }

        private void CancelStoragePasswordSetup()
        {
            _pendingOpenAfterPasswordSet = false;
            Hide();
        }

        private void BeginSetStoragePassword(Action onCancel = null, bool force = false)
        {
            PromptStoragePassword(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordNewPrompt), newPassword =>
            {
                if (string.IsNullOrEmpty(newPassword))
                {
                    if (force)
                    {
                        BeginSetStoragePassword(onCancel, true);
                        return false;
                    }
                    _pendingOpenAfterPasswordSet = false;
                    return false;
                }

                PromptStoragePassword(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordConfirmPrompt), confirmPassword =>
                {
                    if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
                    {
                        SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordMismatch));
                        if (force)
                        {
                            BeginSetStoragePassword(onCancel, true);
                            return false;
                        }
                        _pendingOpenAfterPasswordSet = false;
                        return false;
                    }

                    Network.Enqueue(new C.SetStoragePassword { CurrentPassword = string.Empty, NewPassword = newPassword });
                    return true;
                }, onCancel);
                return true;
            }, onCancel);
        }

        private void BeginChangeStoragePassword()
        {
            PromptStoragePassword(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordCurrentPrompt), currentPassword =>
            {
                if (string.IsNullOrEmpty(currentPassword))
                {
                    return false;
                }

                PromptStoragePassword(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordNewPrompt), newPassword =>
                {
                    if (string.IsNullOrEmpty(newPassword))
                    {
                        return false;
                    }

                    PromptStoragePassword(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordConfirmPrompt), confirmPassword =>
                    {
                        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
                        {
                        SendStorageSystemMessage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordMismatch));
                            return false;
                        }

                        Network.Enqueue(new C.SetStoragePassword { CurrentPassword = currentPassword, NewPassword = newPassword });
                        return true;
                    });
                    return true;
                });
                return true;
            });
        }

        private void PromptStorageUnlock()
        {
            PromptStoragePassword(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordPrompt), password =>
            {
                if (string.IsNullOrEmpty(password))
                {
                    return false;
                }

                Network.Enqueue(new C.UnlockStorage { Password = password });
                return true;
            }, () => Hide());
        }

        private void PromptStoragePassword(string prompt, Func<string, bool> onSubmit, Action onCancel = null)
        {
            string rules = string.Format(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StoragePasswordRules),
                Globals.MinPasswordLength, Globals.MaxPasswordLength);
            MirInputBox inputBox = new MirInputBox($"{prompt}{Environment.NewLine}{rules}");
            inputBox.InputTextBox.Password = true;
            inputBox.OKButton.Enabled = false;
            inputBox.InputTextBox.TextBox.TextChanged += (o, e) =>
            {
                inputBox.OKButton.Enabled = !string.IsNullOrEmpty(inputBox.InputTextBox.Text);
            };
            if (onCancel != null)
            {
                inputBox.CancelButton.Click += (o, e) =>
                {
                    inputBox.Dispose();
                    onCancel();
                };
            }
            inputBox.OKButton.Click += (o, e) =>
            {
                string value = inputBox.InputTextBox.Text;
                if (string.IsNullOrEmpty(value) || onSubmit == null) return;

                if (onSubmit.Invoke(value))
                {
                    inputBox.Dispose();
                    return;
                }

                inputBox.InputTextBox.SetFocus();
            };
            inputBox.Show();
        }

        public void RefreshStoragePage(int pageIdx)
        {
            if (GameScene.User == null) return;
            _activePage = Math.Clamp(pageIdx, 0, 3);
            _suppressTab = true;
            if (_tabBar != null) _tabBar.SelectedIndex = _activePage;
            _suppressTab = false;

            int start = _activePage * 40;
            int end = start + 40;
            bool isExpanded = _activePage >= 2;
            bool unlocked = !isExpanded || GameScene.User.HasExpandedStorage;

            for (int i = 0; i < Grid.Length; i++)
                Grid[i].Visible = unlocked && i >= start && i < end;

            LockedPage.Visible = !unlocked;
            if (isExpanded)
            {
                if (GameScene.User.HasExpandedStorage)
                {
                    RentalLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExpandedStorageExpiresOn) + GameScene.User.ExpandedStorageExpiryTime.ToString();
                    RentalLabel.ForeColour = UiKit.PositiveColour;
                }
                else
                {
                    RentalLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExpandedStorageLocked);
                    RentalLabel.ForeColour = UiKit.DangerColour;
                }
            }
            StoragePasswordLabel.Visible = false;
            ApplyStorageSearchFilter();
        }

        public void RefreshStorage1() => RefreshStoragePage(0);

        public void RefreshStorage2() => RefreshStoragePage(2);

        public MirItemCell GetCell(ulong id)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].Item == null || Grid[i].Item.UniqueID != id) continue;
                return Grid[i];
            }
            return null;
        }
    }
    public sealed class BigButtonDialog : MirImageControl
    {
        const int MaximumRows = 8;
        private List<BigButton> CurrentButtons;
        private int ScrollOffset = 0;
        public BigButtonDialog()
        {
            Visible = false;
        }

        public void Show(List<BigButton> buttons, int minimumButtons)
        {
            if (Visible) return;
            CurrentButtons = buttons;

            for (int i = 0; i < Controls.Count; i++)
                Controls[i].Dispose();
            Controls.Clear();
            Size = Size.Empty;
            ScrollOffset = 0;

            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;

            CurrentButtons.ToList().ForEach(b =>
            {
                b.Variant = MirButtonVariant.Standard;
                b.Size = new Size(260, 28);
                b.MouseWheel += (o, e) => BigButtonDialog_MouseWheel(o, e);
            });
            int rows = Math.Min(Math.Max(minimumButtons, buttons.Count), MaximumRows);
            Size = new Size(444, Math.Max(46, rows * 34 + 16));
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(12, 4),
                Size = new Size(Size.Width - 24, Size.Height - 8),
                NotControl = true,
            };

            RefreshButtons();

            if (buttons.Count > MaximumRows)
            {
                var up = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(Size.Width - 34, 10), Size = new Size(18, 18), Text = "▲" };
                up.Click += (o, e) => ScrollUp();
                var down = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(Size.Width - 34, Size.Height - 28), Size = new Size(18, 18), Text = "▼" };
                down.Click += (o, e) => ScrollDown();
            }

            Visible = true;
        }

        public override void Hide()
        {
            Size = Size.Empty;
            Visible = false;
        }

        private void RefreshButtons()
        {
            CurrentButtons.ToList().ForEach(b => b.Visible = false);

            for (int i = 0; i < Math.Min(CurrentButtons.Count, MaximumRows); i++)
            {
                CurrentButtons[i + ScrollOffset].Parent = this;
                CurrentButtons[i + ScrollOffset].Visible = true;
                CurrentButtons[i + ScrollOffset].Location = new Point(97, 7 + i * 40);
            }            
        }

        private void BigButtonDialog_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (count > 0)
                ScrollUp();
            else if (count < 0)
                ScrollDown();
        }

        private void ScrollUp()
        {
            if (ScrollOffset <= 0) return;

            ScrollOffset--;
            RefreshButtons();
        }

        private void ScrollDown()
        {
            if (ScrollOffset + MaximumRows >= CurrentButtons.Count) return;

            ScrollOffset++;
            RefreshButtons();
        }
    }
    public sealed class BigButton : MirSkinButton
    {
        public Color FontColour
        {
            get => ForeColour;
            set => ForeColour = value;
        }

        public BigButton()
        {
            Variant = MirButtonVariant.Standard;
            Sound = SoundList.ButtonB;
            Size = new Size(260, 28);
        }
    }
}
