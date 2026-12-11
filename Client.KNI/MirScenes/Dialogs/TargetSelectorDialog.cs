using Client.MirControls;
using Client.MirGraphics;
using Client.MirObjects;
using Font = System.Drawing.Font;

using Client.MirUi;
namespace Client.MirScenes.Dialogs
{
    public enum TargetTabKind
    {
        Monsters,
        Players,
    }

    public sealed class TargetEntrySnapshot
    {
        public uint ObjectId;
        public string Name;
        public int Distance;
        public byte PercentHealth;
        public bool IsMonster;
        public bool IsBoss;
        public bool IsHostilePlayer;
        public MonsterType Rarity = MonsterType.Normal;
        public Color NameColour = Color.White;
    }

    /// <summary>
    /// Compact Obsidian &amp; Smoked-Gold target selector docked cleanly under the minimap:
    /// tabbed Monsters / Players live lists, Lock-In Mode (synced with <see cref="CMain.SpellTargetLock"/>
    /// and a crisp ground corner-bracket reticle), collapsible body, and live EN/ZH language toggle.
    /// </summary>
    public sealed class TargetSelectorDialog : MirControl
    {
        private const int PanelWidth = 228;
        private const int HeaderHeight = 34;
        private const int TabBarHeight = 26;
        private const int RowHeight = 23;
        private const int MaxRows = 4;
        private const int FooterHeight = 36;
        private const int ExpandedHeight = HeaderHeight + TabBarHeight + (RowHeight * MaxRows) + FooterHeight + 8;

        private UiThemeKind _theme = UiKit.DefaultTheme;
        private readonly MirLabel _titleLabel;
        private readonly MirSkinButton _langButton;
        private readonly MirSkinButton _collapseButton;
        private readonly MirSkinButton _monsterTab;
        private readonly MirSkinButton _playerTab;
        private readonly MirLabel _emptyLabel;
        private readonly MirSkinButton _lockButton;
        private readonly MirSkinButton _atkButton;

        /// <summary>自动攻击 auto-attack mode: auto-attack nearby monsters nearest-first until cancelled.</summary>
        public bool AutoAttackActive { get; private set; }
        private uint _atkTargetId;
        private long _nextAtkCheck;
        private long _nextAtkRepath;
        private uint _atkSkipId;
        private long _atkSkipUntil;
        private int _atkPathFails;
        private bool _atkReviveWait;
        private bool _atkLowHP;
        private int _atkHomeMap;
        private Point _atkHomeLoc;
        private readonly RowSlot[] _rows = new RowSlot[MaxRows];

        private readonly List<TargetEntrySnapshot> _monsters = new List<TargetEntrySnapshot>();
        private readonly List<TargetEntrySnapshot> _players = new List<TargetEntrySnapshot>();

        private long _nextRefreshTime;
        private bool _collapsed;
        private int _hoveredRow = -1;
        private uint _lastClickedRowId;
        private long _lastClickedRowTime;

        public TargetTabKind ActiveTab { get; private set; } = TargetTabKind.Monsters;
        public uint SelectedTargetId { get; private set; }
        public uint LockedTargetId { get; private set; }
        public bool IsLocked => LockedTargetId != 0;

        public IReadOnlyList<TargetEntrySnapshot> Monsters => _monsters;
        public IReadOnlyList<TargetEntrySnapshot> Players => _players;

        private sealed class RowSlot
        {
            public MirControl HitBox;
            public MirRichTextLine NameLine;
            public MirLabel DistLabel;
            public TargetEntrySnapshot Bound;
            public string LastNameKey;
        }

        public TargetSelectorDialog()
        {
            Size = new Size(PanelWidth, ExpandedHeight);
            int miniBottom = GameScene.Scene?.MiniMapDialog != null
                ? GameScene.Scene.MiniMapDialog.Location.Y + GameScene.Scene.MiniMapDialog.Size.Height
                : 372;
            int mainTop = GameScene.Scene?.MainDialog != null
                ? GameScene.Scene.MainDialog.Location.Y
                : (Settings.ScreenHeight - 192);
            int dockedY = Math.Max(4, Math.Min(miniBottom + 4, mainTop - ExpandedHeight - 4));
            Location = new Point(Settings.ScreenWidth - PanelWidth - 4, dockedY);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Movable = true;
            Sort = true;

            _titleLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(16, 4),
                Size = new Size(106, 22),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(244, 224, 174),
                BackColour = Color.Transparent,
                OutLine = true,
                NotControl = true,
            };

            _langButton = new MirSkinButton
            {
                Parent = this,
                Theme = _theme,
                Variant = MirButtonVariant.Slim,
                Location = new Point(PanelWidth - 72, 6),
                Size = new Size(36, 17),
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
            };
            _langButton.Click += (o, e) =>
            {
                string next = IsChinese() ? "English" : "Chinese";
                GameScene.Scene?.SwitchLanguage(next);
            };

            _collapseButton = new MirSkinButton
            {
                Parent = this,
                Theme = _theme,
                Variant = MirButtonVariant.Slim,
                Location = new Point(PanelWidth - 33, 6),
                Size = new Size(20, 17),
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                Text = "−",
            };
            _collapseButton.Click += (o, e) => SetCollapsed(!_collapsed);

            int sidePad = 14;
            int innerW = PanelWidth - sidePad * 2;
            int tabW = (innerW - 6) / 2;
            _monsterTab = new MirSkinButton
            {
                Parent = this,
                Theme = _theme,
                Location = new Point(sidePad, HeaderHeight + 4),
                Size = new Size(tabW, 22),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                Selected = true,
            };
            _monsterTab.Click += (o, e) => SetActiveTab(TargetTabKind.Monsters);

            _playerTab = new MirSkinButton
            {
                Parent = this,
                Theme = _theme,
                Location = new Point(sidePad + tabW + 6, HeaderHeight + 4),
                Size = new Size(innerW - tabW - 6, 22),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                Selected = false,
            };
            _playerTab.Click += (o, e) => SetActiveTab(TargetTabKind.Players);

            int listTop = HeaderHeight + TabBarHeight + 2;
            int listH = MaxRows * RowHeight + 6;

            for (int i = 0; i < MaxRows; i++)
            {
                int rowIndex = i;
                var hit = new MirControl
                {
                    Parent = this,
                    Location = new Point(sidePad + 4, listTop + 3 + i * RowHeight),
                    Size = new Size(innerW - 8, RowHeight - 1),
                    BackColour = Color.Transparent,
                    DrawControlTexture = false,
                    Visible = false,
                };
                hit.Click += (o, e) => OnRowClicked(rowIndex);
                hit.MouseEnter += (o, e) => _hoveredRow = rowIndex;
                hit.MouseLeave += (o, e) => { if (_hoveredRow == rowIndex) _hoveredRow = -1; };

                var nameLine = new MirRichTextLine
                {
                    Parent = hit,
                    Location = new Point(6, 1),
                    Size = new Size(innerW - 44, 16),
                    Font = new Font(Settings.FontName, 8F),
                    OutLine = true,
                    NotControl = true,
                };

                var distLbl = new MirLabel
                {
                    Parent = hit,
                    Location = new Point(innerW - 40, 0),
                    Size = new Size(28, 16),
                    DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Right,
                    Font = new Font(Settings.FontName, 7.5F),
                    ForeColour = Color.FromArgb(196, 198, 206),
                    BackColour = Color.Transparent,
                    OutLine = true,
                    NotControl = true,
                };

                _rows[i] = new RowSlot { HitBox = hit, NameLine = nameLine, DistLabel = distLbl };
            }

            _emptyLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(sidePad + 6, listTop + listH / 2 - 11),
                Size = new Size(innerW - 12, 22),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(156, 160, 172),
                BackColour = Color.Transparent,
                OutLine = true,
                NotControl = true,
            };

            int footerY = ExpandedHeight - FooterHeight + 7;
            int halfW = (innerW - 6) / 2;
            _lockButton = new MirSkinButton
            {
                Parent = this,
                Theme = _theme,
                Location = new Point(sidePad, footerY),
                Size = new Size(halfW, 22),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
            };
            _lockButton.Click += (o, e) => ToggleLock();

            _atkButton = new MirSkinButton
            {
                Parent = this,
                Theme = _theme,
                Location = new Point(sidePad + halfW + 6, footerY),
                Size = new Size(innerW - halfW - 6, 22),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
            };
            _atkButton.Click += (o, e) => ToggleAutoAttack();

            RefreshLocalizedChrome();
        }

        public UiThemeKind Theme => _theme;

        public void SetTheme(UiThemeKind theme)
        {
            _theme = theme;
            _langButton.Theme = theme;
            _collapseButton.Theme = theme;
            _monsterTab.Theme = theme;
            _playerTab.Theme = theme;
            _lockButton.Theme = theme;
            _atkButton.Theme = theme;
            _titleLabel.ForeColour = Color.FromArgb(244, 224, 174);
            Redraw();
        }

        private static bool IsChinese() =>
            string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);

        public void SetCollapsed(bool collapsed)
        {
            _collapsed = collapsed;
            Size = new Size(PanelWidth, _collapsed ? HeaderHeight : ExpandedHeight);
            _collapseButton.Text = _collapsed ? "+" : "−";
            _monsterTab.Visible = !_collapsed;
            _playerTab.Visible = !_collapsed;
            _lockButton.Visible = !_collapsed;
            _atkButton.Visible = !_collapsed;
            if (_collapsed)
            {
                _emptyLabel.Visible = false;
                for (int i = 0; i < MaxRows; i++)
                    _rows[i].HitBox.Visible = false;
            }
            else
            {
                ForceRefresh();
            }
        }

        public void SetActiveTab(TargetTabKind tab)
        {
            if (ActiveTab == tab) return;
            ActiveTab = tab;
            ForceRefresh();
        }

        /// <summary>
        /// Panel selection only: marks the row as the current selection without
        /// engaging or attacking it (per the new target model).
        /// </summary>
        public void SelectTarget(uint objectId)
        {
            if (objectId == 0 || !MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob.Dead)
                return;

            SelectedTargetId = objectId;
            ForceRefresh();
        }

        /// <summary>
        /// Engages a target as the current attack target (sets MapObject.TargetObjectID
        /// so CheckInput auto-attacks it in range) without pinning it. Used by
        /// double-click and by 自动攻击 mode.
        /// </summary>
        public void EngageTarget(uint objectId)
        {
            if (objectId == 0 || !MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob.Dead)
                return;

            SelectedTargetId = objectId;
            MapObject.TargetObjectID = objectId;
            if (ob is MonsterObject mob && mob.AI != 6)
                MapObject.MagicObjectID = objectId;
            ForceRefresh();
        }

        public void LockTarget(uint objectId)
        {
            if (objectId == 0 || !MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob.Dead)
                return;

            SelectedTargetId = objectId;
            LockedTargetId = objectId;
            MapObject.TargetObjectID = objectId;
            MapObject.MagicObjectID = objectId;
            CMain.SpellTargetLock = true;
            ForceRefresh();
        }

        public void ClearLock()
        {
            LockedTargetId = 0;
            CMain.SpellTargetLock = false;
            ForceRefresh();
        }

        public void ToggleLock()
        {
            if (LockedTargetId != 0)
            {
                ClearLock();
                return;
            }

            // Prefer current selected target, then MapObject.TargetObject, then closest target in active tab.
            uint candidate = SelectedTargetId;
            if (candidate == 0 || !IsTargetValid(candidate))
                candidate = MapObject.TargetObjectID;

            if (candidate == 0 || !IsTargetValid(candidate))
            {
                var list = ActiveTab == TargetTabKind.Monsters ? _monsters : _players;
                if (list.Count > 0)
                    candidate = list[0].ObjectId;
                else
                {
                    var other = ActiveTab == TargetTabKind.Monsters ? _players : _monsters;
                    if (other.Count > 0)
                        candidate = other[0].ObjectId;
                }
            }

            if (candidate != 0 && IsTargetValid(candidate))
            {
                LockTarget(candidate);
            }
            else
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(
                    IsChinese() ? "附近没有可锁定的目标。" : "No valid nearby target to lock.",
                    ChatType.System);
            }
        }

        public void RefreshLocalizedChrome()
        {
            bool zh = IsChinese();
            _titleLabel.Text = zh ? "附近目标" : "Targets";
            _langButton.Text = zh ? "EN" : "中文";
            _monsterTab.Text = zh ? $"怪物({_monsters.Count})" : $"Mobs({_monsters.Count})";
            _playerTab.Text = zh ? $"玩家({_players.Count})" : $"Plyr({_players.Count})";
            _emptyLabel.Text = ActiveTab == TargetTabKind.Monsters
                ? (zh ? "附近无怪物" : "No nearby mobs")
                : (zh ? "附近无玩家" : "No nearby players");
            UpdateLockButtonText();
            UpdateAutoAttackButtonText();
        }

        public void ForceRefresh()
        {
            _nextRefreshTime = 0;
            Tick();
        }

        public void Tick()
        {
            // 自动攻击 auto-attack mode drives targeting/walking before anything else.
            TickAutoAttack();

            // Enforce active Lock-In Mode every tick so targeting never slips during
            // combat. Low-HP disengage wins over the pin: no re-forcing while low.
            if (LockedTargetId != 0)
            {
                if (!IsTargetValid(LockedTargetId))
                {
                    LockedTargetId = 0;
                    CMain.SpellTargetLock = false;
                    UpdateLockButtonText();
                }
                else if (!_atkLowHP)
                {
                    if (MapObject.TargetObjectID != LockedTargetId)
                        MapObject.TargetObjectID = LockedTargetId;
                    if (MapObject.MagicObjectID != LockedTargetId)
                        MapObject.MagicObjectID = LockedTargetId;
                    CMain.SpellTargetLock = true;
                }
            }

            if (CMain.Time < _nextRefreshTime)
                return;
            _nextRefreshTime = CMain.Time + 200;

            RebuildTargetLists();
            RefreshRows();
            RefreshLocalizedChrome();
        }

        private static bool IsTargetValid(uint objectId)
        {
            var user = MapObject.User;
            if (user == null || objectId == 0 || objectId == user.ObjectID)
                return false;

            if (!MapControl.Objects.TryGetValue(objectId, out MapObject ob) || ob == null || ob.Dead)
                return false;

            if (ob.Race != ObjectType.Monster && ob.Race != ObjectType.Player && ob.Race != ObjectType.Hero)
                return false;

            return Functions.MaxDistance(user.CurrentLocation, ob.CurrentLocation) <= 22;
        }

        private void RebuildTargetLists()
        {
            _monsters.Clear();
            _players.Clear();

            var user = MapObject.User;
            if (user == null) return;

            var amode = GameScene.Scene?.AMode ?? AttackMode.Peace;

            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob == null || ob.Dead || ob.ObjectID == user.ObjectID)
                    continue;

                int dist = Functions.MaxDistance(user.CurrentLocation, ob.CurrentLocation);
                if (dist > 20)
                    continue;

                if (ob is MonsterObject mob)
                {
                    // Skip friendly pets ("Name(Owner)") and friendly town guards/non-combat props.
                    if (!string.IsNullOrEmpty(mob.Name) && mob.Name.EndsWith(")", StringComparison.Ordinal))
                        continue;
                    if (IsFriendlyGuardOrProp(mob))
                        continue;

                    bool isBoss = mob.AI >= 20 && mob.AI != 57 && mob.AI != 58 && mob.AI != 64 && mob.AI != 65 && mob.AI != 66 && mob.AI != 113;
                    _monsters.Add(new TargetEntrySnapshot
                    {
                        ObjectId = mob.ObjectID,
                        Name = string.IsNullOrEmpty(mob.Name) ? $"Mob#{mob.ObjectID}" : mob.Name,
                        Distance = dist,
                        PercentHealth = mob.PercentHealth > 0 ? mob.PercentHealth : (byte)100,
                        IsMonster = true,
                        IsBoss = isBoss,
                        Rarity = mob.Rarity,
                        NameColour = ResolveWorldNameColor(mob),
                    });
                }
                else if (ob is PlayerObject player)
                {
                    bool hostile = amode == AttackMode.All || amode == AttackMode.RedBrown;
                    _players.Add(new TargetEntrySnapshot
                    {
                        ObjectId = player.ObjectID,
                        Name = string.IsNullOrEmpty(player.Name) ? $"Player#{player.ObjectID}" : player.Name,
                        Distance = dist,
                        PercentHealth = player.PercentHealth > 0 ? player.PercentHealth : (byte)100,
                        IsMonster = false,
                        IsHostilePlayer = hostile,
                        NameColour = (player.NameColour.A > 0 && !player.NameColour.IsEmpty) ? player.NameColour : Color.White,
                    });
                }
            }

            _monsters.Sort((a, b) =>
            {
                int bossCmp = b.IsBoss.CompareTo(a.IsBoss);
                if (bossCmp != 0) return bossCmp;
                int rarityCmp = b.Rarity.CompareTo(a.Rarity);
                if (rarityCmp != 0) return rarityCmp;
                int distCmp = a.Distance.CompareTo(b.Distance);
                return distCmp != 0 ? distCmp : a.ObjectId.CompareTo(b.ObjectId);
            });

            _players.Sort((a, b) =>
            {
                int distCmp = a.Distance.CompareTo(b.Distance);
                return distCmp != 0 ? distCmp : a.ObjectId.CompareTo(b.ObjectId);
            });

            if (SelectedTargetId != 0 && !IsTargetValid(SelectedTargetId))
                SelectedTargetId = 0;
            if (SelectedTargetId == 0 && MapObject.TargetObjectID != 0 && IsTargetValid(MapObject.TargetObjectID))
                SelectedTargetId = MapObject.TargetObjectID;
        }

        private void RefreshRows()
        {
            if (_collapsed) return;

            var activeList = ActiveTab == TargetTabKind.Monsters ? _monsters : _players;
            _emptyLabel.Visible = activeList.Count == 0;

            for (int i = 0; i < MaxRows; i++)
            {
                RowSlot slot = _rows[i];
                if (i < activeList.Count)
                {
                    TargetEntrySnapshot item = activeList[i];
                    slot.Bound = item;
                    slot.HitBox.Visible = true;

                    bool isLocked = item.ObjectId == LockedTargetId;
                    bool isSelected = item.ObjectId == SelectedTargetId || item.ObjectId == MapObject.TargetObjectID;
                    string prefix = item.IsBoss ? "◆" : string.Empty;
                    int maxChars = isLocked ? 8 : (isSelected ? 9 : 10);
                    string shortName = prefix + TruncateName(item.Name, maxChars);
                    Color nameColor = (item.NameColour.A > 0 && !item.NameColour.IsEmpty) ? item.NameColour : Color.White;
                    string key = $"{shortName}|{(isLocked ? 2 : isSelected ? 1 : 0)}|{nameColor.ToArgb()}";

                    if (slot.LastNameKey != key)
                    {
                        slot.LastNameKey = key;

                        if (isLocked)
                        {
                            Color red = Color.FromArgb(255, 68, 62);
                            slot.NameLine.SetSpans(new[]
                            {
                                new RichTextSpan { Text = ">>", Color = red },
                                new RichTextSpan { Text = shortName, Color = nameColor },
                                new RichTextSpan { Text = "<<", Color = red },
                            });
                        }
                        else if (isSelected)
                        {
                            Color gold = Color.FromArgb(255, 218, 114);
                            slot.NameLine.SetSpans(new[]
                            {
                                new RichTextSpan { Text = ">", Color = gold },
                                new RichTextSpan { Text = shortName, Color = nameColor },
                                new RichTextSpan { Text = "<", Color = gold },
                            });
                        }
                        else
                        {
                            slot.NameLine.SetSpans(new[]
                            {
                                new RichTextSpan { Text = shortName, Color = nameColor },
                            });
                        }
                    }

                    string distText = $"{item.Distance}m";
                    if (slot.DistLabel.Text != distText)
                        slot.DistLabel.Text = distText;
                }
                else
                {
                    slot.Bound = null;
                    slot.HitBox.Visible = false;
                }
            }

            _monsterTab.Selected = ActiveTab == TargetTabKind.Monsters;
            _playerTab.Selected = ActiveTab == TargetTabKind.Players;
        }

        public void ApplyPreviewData(IEnumerable<TargetEntrySnapshot> monsters, IEnumerable<TargetEntrySnapshot> players,
            uint selectedId, uint lockedId, bool autoAttack = false)
        {
            _monsters.Clear();
            if (monsters != null) _monsters.AddRange(monsters);
            _players.Clear();
            if (players != null) _players.AddRange(players);
            ActiveTab = TargetTabKind.Monsters;
            SelectedTargetId = selectedId;
            LockedTargetId = lockedId;
            AutoAttackActive = autoAttack;
            _nextRefreshTime = long.MaxValue;
            for (int i = 0; i < _rows.Length; i++)
                _rows[i].LastNameKey = null;

            bool zh = IsChinese();
            _monsterTab.Text = zh ? $"怪物 ({_monsters.Count})" : $"Mobs ({_monsters.Count})";
            _playerTab.Text = zh ? $"玩家 ({_players.Count})" : $"Players ({_players.Count})";
            RefreshRows();
            UpdateLockButtonText();
            UpdateAutoAttackButtonText();
            Visible = true;
        }

        private void UpdateLockButtonText()
        {
            bool zh = IsChinese();
            _lockButton.Active = LockedTargetId != 0;
            if (LockedTargetId != 0)
                _lockButton.Text = zh ? "★ 已锁定" : "★ Locked";
            else
                _lockButton.Text = zh ? "锁定目标" : "Lock";
        }

        private void UpdateAutoAttackButtonText()
        {
            bool zh = IsChinese();
            _atkButton.Active = AutoAttackActive;
            if (AutoAttackActive)
                _atkButton.Text = zh ? "停止攻击" : "Stop Atk";
            else
                _atkButton.Text = zh ? "自动攻击" : "Auto-Atk";
        }

        /// <summary>
        /// 自动攻击 auto-hunt: keeps <see cref="MapObject.TargetObjectID"/> on the nearest
        /// live monster (GameScene's input loop auto-attacks any valid monster target
        /// in range), walks into attack range, and re-picks the next-nearest the
        /// moment it dies. Runs until the user presses the button again or dies.
        /// </summary>
        public void ToggleAutoAttack()
        {
            if (AutoAttackActive)
                StopAutoAttack(true);
            else
                StartAutoAttack();
        }

        public void CycleNextTarget()
        {
            var user = MapObject.User;
            if (user == null) return;
            var candidates = MapControl.Objects.Values
                .Where(o => o != null && o != user && !o.Dead && o.Race == ObjectType.Monster)
                .OrderBy(o => Functions.MaxDistance(user.CurrentLocation, o.CurrentLocation))
                .ThenBy(o => o.ObjectID)
                .ToList();
            if (candidates.Count == 0) return;

            uint cur = MapObject.TargetObjectID != 0 ? MapObject.TargetObjectID : SelectedTargetId;
            int idx = candidates.FindIndex(c => c.ObjectID == cur);
            var next = candidates[(idx + 1) % candidates.Count];
            SelectTarget(next.ObjectID);
            MapObject.TargetObject = next;
        }

        private void StartAutoAttack()
        {
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || MapObject.User == null || MapObject.User.Dead)
                return;

            scene.AutoPilot?.Cancel();
            AutoAttackActive = true;
            _atkTargetId = 0;
            _nextAtkCheck = 0;
            _nextAtkRepath = 0;
            _atkSkipId = 0;
            _atkSkipUntil = 0;
            _atkPathFails = 0;
            _atkReviveWait = false;
            _atkHomeMap = scene.MapControl.Index;
            _atkHomeLoc = new Point(MapObject.User.CurrentLocation.X, MapObject.User.CurrentLocation.Y);
            UpdateAutoAttackButtonText();
            ForceRefresh();
            scene.ChatDialog?.ReceiveChat(
                IsChinese() ? "自动攻击已开启（再次点击停止）。" : "Auto-attack ON (press again to stop).",
                ChatType.Hint);
        }

        public void StopAutoAttack(bool notify = false)
        {
            if (!AutoAttackActive) return;

            AutoAttackActive = false;
            _atkTargetId = 0;
            MapObject.TargetObjectID = 0;
            MapObject.MagicObjectID = 0;
            // A user lock pin (锁定) is independent and survives mode changes.

            var map = GameScene.Scene?.MapControl;
            if (map != null && map.AutoPath)
            {
                map.AutoPath = false;
                map.CurrentPath = null;
            }

            UpdateAutoAttackButtonText();
            ForceRefresh();

            if (notify)
                GameScene.Scene?.ChatDialog?.ReceiveChat(
                    IsChinese() ? "自动攻击已关闭。" : "Auto-attack OFF.",
                    ChatType.Hint);
        }

        private void TickAutoAttack()
        {
            if (!AutoAttackActive) return;

            var scene = GameScene.Scene;
            var map = scene?.MapControl;
            var user = MapObject.User;
            if (map == null || user == null)
            {
                StopAutoAttack();
                return;
            }

            // Dead: auto-revive (GameScene sends TownRevive) keeps the mode on;
            // wait it out, then drift back to the hunt area below.
            if (user.Dead)
            {
                _atkReviveWait = true;
                return;
            }
            _atkReviveWait = false;

            // Low-HP disengage with hysteresis: stop attacking below 30%, resume at 60%.
            int hpPct = user.HP * 100 / Math.Max(1, user.Stats[Stat.HP]);
            if (!_atkLowHP && hpPct < 30) _atkLowHP = true;
            else if (_atkLowHP && hpPct >= 60) _atkLowHP = false;

            if (CMain.Time < _nextAtkCheck)
                return;
            _nextAtkCheck = CMain.Time + 250;

            if (_atkLowHP)
            {
                // Disengage: stop attacking and recover; walk back toward the hunt
                // area start when it is safe to move. The lock pin survives.
                if (_atkTargetId != 0)
                {
                    _atkTargetId = 0;
                    MapObject.TargetObjectID = 0;
                    MapObject.MagicObjectID = 0;
                }
                if (TryWalkAttackHome(map, user))
                    return;
                if (map.AutoPath)
                {
                    map.AutoPath = false;
                    map.CurrentPath = null;
                }
                return;
            }

            // Keep the current target until it dies or vanishes; then take the
            // nearest one (nearest-to-farthest turnover). A user lock pin always
            // wins: while a locked target is alive, auto-attack stays on it.
            MonsterObject target = null;
            if (LockedTargetId != 0 &&
                MapControl.Objects.TryGetValue(LockedTargetId, out MapObject pinned) &&
                pinned is MonsterObject pinnedMob && !pinnedMob.Dead && !pinnedMob.Name.EndsWith(")"))
            {
                target = pinnedMob;
                _atkTargetId = pinned.ObjectID;
            }
            else if (_atkTargetId != 0 &&
                MapControl.Objects.TryGetValue(_atkTargetId, out MapObject obj) &&
                obj is MonsterObject alive && !alive.Dead && !alive.Name.EndsWith(")"))
                target = alive;

            if (target == null)
            {
                // Start with the row the user had selected, if still valid.
                if (_atkTargetId == 0 && SelectedTargetId != 0 &&
                    MapControl.Objects.TryGetValue(SelectedTargetId, out MapObject sel) &&
                    sel is MonsterObject selMob && !selMob.Dead && !selMob.Name.EndsWith(")"))
                {
                    target = selMob;
                    _atkTargetId = sel.ObjectID;
                }
                else
                {
                    target = FindNearestAttackMob();
                    if (target == null)
                    {
                        // Nothing in view: nothing to engage.
                        if (_atkTargetId != 0)
                        {
                            _atkTargetId = 0;
                            MapObject.TargetObjectID = 0;
                            MapObject.MagicObjectID = 0;
                        }

                        // After a town revive (or wandering off), walk back toward the
                        // hunt start point so the hunt resumes where mobs live.
                        if (TryWalkAttackHome(map, user))
                            return;

                        // Hold position and wait for spawns.
                        if (map.AutoPath)
                        {
                            map.AutoPath = false;
                            map.CurrentPath = null;
                        }
                        return;
                    }
                }

                _atkPathFails = 0;
                EngageTarget(target.ObjectID);
            }

            // Walk into attack range; CheckInput auto-attacks once the target is
            // adjacent (melee) or within MaxAttackRange (archer).
            bool archer = user.Class == MirClass.Archer && user.HasClassWeapon;
            int range = archer ? Globals.MaxAttackRange : 1;
            int dist = Functions.MaxDistance(user.CurrentLocation, target.CurrentLocation);

            if (dist <= range)
            {
                if (map.AutoPath)
                {
                    map.AutoPath = false;
                    map.CurrentPath = null;
                }
                _nextAtkRepath = 0;
                _atkPathFails = 0;
                return;
            }

            // Re-issue the path from the player's CURRENT position on every repath
            // tick. The built-in chase-walk (CheckInput) can pull the player off the
            // path; a stale path whose head node lies behind the player then drags
            // it backward, producing the left-right ping-pong. Fresh paths keep both
            // systems pointing the same way.
            if (CMain.Time < _nextAtkRepath)
                return;
            _nextAtkRepath = CMain.Time + 600;
            {
                // NEVER path onto the mob's own tile: if it is blocked/unreachable
                // the A* search degenerates into a full-map exploration. Always aim
                // at a verified walkable cell beside it, and cap the search.
                Point walkGoal = CrossMapAutoPilot.FindBestWalkableGoal(map,
                    new Point(target.CurrentLocation.X, target.CurrentLocation.Y), 3, fallbackToTarget: false);
                if (walkGoal.IsEmpty)
                {
                    _atkPathFails++;
                }
                else
                {
                    var path = map.PathFinder?.FindPath(user.CurrentLocation, walkGoal, 0, 25000);
                    if (path != null && path.Count > 1)
                    {
                        map.CurrentPath = path;
                        map.AutoPath = true;
                        _atkPathFails = 0;
                    }
                    else
                    {
                        _atkPathFails++;
                    }
                }

                if (_atkPathFails >= 3)
                {
                    // Mob unreachable (blocked pocket / walled off): skip it for a
                    // while so the next-nearest reachable mob gets attacked.
                    _atkSkipId = _atkTargetId;
                    _atkSkipUntil = CMain.Time + 8000;
                    _atkTargetId = 0;
                    _atkPathFails = 0;
                    MapObject.TargetObjectID = 0;
                    MapObject.MagicObjectID = 0;
                    if (map.AutoPath)
                    {
                        map.AutoPath = false;
                        map.CurrentPath = null;
                    }
                }
            }
        }

        /// <summary>
        /// Walks back toward the hunt start point (same map, >8 tiles away).
        /// Returns false when already home or on a different map.
        /// </summary>
        private bool TryWalkAttackHome(MapControl map, UserObject user)
        {
            if (map.Index != _atkHomeMap ||
                Functions.MaxDistance(user.CurrentLocation, _atkHomeLoc) <= 8)
                return false;

            if (CMain.Time < _nextAtkRepath)
                return true;

            _nextAtkRepath = CMain.Time + 800;
            Point homeGoal = CrossMapAutoPilot.FindBestWalkableGoal(map, _atkHomeLoc, 3, fallbackToTarget: false);
            if (homeGoal.IsEmpty)
                return true;

            var path = map.PathFinder?.FindPath(user.CurrentLocation, homeGoal, 0, 25000);
            if (path != null && path.Count > 1)
            {
                map.CurrentPath = path;
                map.AutoPath = true;
            }
            return true;
        }

        private MonsterObject FindNearestAttackMob()
        {
            var user = MapObject.User;
            if (user == null) return null;

            MonsterObject best = null;
            int bestDist = int.MaxValue;
            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob is MonsterObject mob && !mob.Dead && !mob.Name.EndsWith(")") && mob.AI != 6)
                {
                    if (mob.ObjectID == _atkSkipId && CMain.Time < _atkSkipUntil)
                        continue;

                    int d = Functions.MaxDistance(user.CurrentLocation, mob.CurrentLocation);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = mob;
                    }
                }
            }
            return best;
        }

        private void OnRowClicked(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= MaxRows) return;
            var item = _rows[rowIndex].Bound;
            if (item == null) return;

            // First click = select only. A second click on the same row within
            // 500ms = double-click → engage (auto-attack that target).
            long now = CMain.Time;
            if (item.ObjectId == _lastClickedRowId && now - _lastClickedRowTime < 500)
            {
                _lastClickedRowId = 0;
                EngageTarget(item.ObjectId);
                return;
            }
            _lastClickedRowId = item.ObjectId;
            _lastClickedRowTime = now;

            SelectTarget(item.ObjectId);
        }

        private static bool IsFriendlyGuardOrProp(MonsterObject mob)
        {
            if (mob.AI == 6 || mob.AI == 57 || mob.AI == 58 || mob.AI == 64 || mob.AI == 65 || mob.AI == 66 || mob.AI == 113)
                return true;
            if (!string.IsNullOrEmpty(mob.Name) &&
                (mob.Name.Contains("守卫", StringComparison.Ordinal) ||
                 mob.Name.Contains("护卫", StringComparison.Ordinal) ||
                 mob.Name.Contains("Guard", StringComparison.OrdinalIgnoreCase)))
                return true;
            return false;
        }

        private static Color ResolveWorldNameColor(MonsterObject mob)
        {
            if (mob.NameColour.A > 0 && !mob.NameColour.IsEmpty)
                return mob.NameColour;
            return MonsterRarityData.GetProfile(mob.Rarity).NameColour;
        }

        private static string TruncateName(string name, int maxChars)
        {
            if (string.IsNullOrEmpty(name) || name.Length <= maxChars)
                return name ?? string.Empty;
            return name.Substring(0, maxChars - 1) + "…";
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;

            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;

            if (_collapsed)
            {
                var m = UiKit.GetMetrics(_theme);
                int cw = Math.Min(m.HeaderCornerWidth, Size.Width / 2);
                int midW = Math.Max(0, Size.Width - cw * 2);
                if (midW > 0)
                    UiKit.DrawTiledX(_theme, "win_top", x + cw, y, midW, HeaderHeight);
                UiKit.DrawPart(_theme, "win_tl", x, y, cw, HeaderHeight);
                UiKit.DrawPart(_theme, "win_tr", x + Size.Width - cw, y, cw, HeaderHeight);
            }
            else
            {
                UiKit.DrawWindowFrame(_theme, x, y, Size.Width, Size.Height,
                    WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);

                int sidePad = 14;
                int innerW = PanelWidth - sidePad * 2;
                int listTop = HeaderHeight + TabBarHeight + 2;
                int listH = MaxRows * RowHeight + 6;
                UiKit.DrawNineSlice(_theme, "inset", x + sidePad, y + listTop, innerW, listH);

                for (int i = 0; i < MaxRows; i++)
                {
                    var item = _rows[i].Bound;
                    if (item == null) continue;

                    int ry = y + listTop + 3 + i * RowHeight;
                    var rRect = new Rectangle(x + sidePad + 5, ry, innerW - 10, RowHeight - 1);
                    bool hovered = i == _hoveredRow;

                    if (hovered)
                        DXManager.FillRect(rRect, Color.FromArgb(88, 52, 42, 24));

                    // Gold-rimmed slim Mir2 HP bar matching the UiKit blueprint style
                    int barX = x + sidePad + 10;
                    int barY = ry + 17;
                    int barW = innerW - 20;
                    const int barH = 5;
                    UiKit.DrawThreeSliceH(_theme, "bar_slim_frame", barX, barY, barW, barH);
                    int innerBarW = Math.Max(0, barW - 2);
                    int fillW = Math.Clamp((int)MathF.Round(innerBarW * (item.PercentHealth / 100f)), 0, innerBarW);
                    if (fillW > 0)
                        UiKit.DrawPart(_theme, item.IsMonster ? "bar_fill_hp" : "bar_fill_xp",
                            barX + 1, barY + 1, fillW, barH - 2, useLinear: true);
                }
            }

            base.DrawControl();
        }
    }
}
