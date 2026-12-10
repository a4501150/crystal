using Client.Core.Commands;
using S = ServerPackets;

namespace Client.Core.State;

/// <summary>
/// Applies <c>ServerPackets</c> to the shared session state (world, player, catalogs) and
/// raises the session events. Render-engine agnostic: <see cref="System.Drawing.Point"/> /
/// <see cref="System.Drawing.Color"/> values from packets are converted to <see cref="CorePoint"/>
/// and ARGB integers here, never stored raw.
/// </summary>
public sealed class PacketDispatcher
{
    private readonly ClientSession _session;
    private readonly ClientCommands _commands;
    private readonly WorldState _world;
    private readonly PlayerState _player;
    private readonly CatalogState _catalog;

    public PacketDispatcher(ClientSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _commands = session.Commands;
        _world = session.World;
        _player = session.Player;
        _catalog = session.Catalog;
    }

    public void Dispatch(Packet packet, long nowMs)
    {
        // ------------------------------------------------------------ handshake & auth

        if (packet is S.Connected)
        {
            _commands.SendClientVersion(Array.Empty<byte>());
            return;
        }

        if (packet is S.ClientVersion version)
        {
            if (version.Result == 1)
            {
                _session.SetStatus(_session.Localization.T("ui.status.version_ok", "Ready to sign in."));
                _session.SetStage(SessionStage.Login);
            }
            else
            {
                _session.SetStatus("Client version rejected.");
                _session.Notify("Wrong client version.");
            }
            return;
        }

        if (packet is S.Disconnect disconnect)
        {
            string reason = disconnect.Reason switch
            {
                0 => "Disconnected: server closing.",
                1 => "Disconnected: another user logged in with this account.",
                2 => "Disconnected: packet error.",
                3 => "Disconnected: server crashed.",
                _ => $"Disconnected ({disconnect.Reason}).",
            };
            _session.SetStatus(reason);
            _session.Notify(reason);
            _session.SetStage(SessionStage.Disconnected);
            return;
        }

        if (packet is S.NewAccount newAccount)
        {
            _session.Notify(newAccount.Result == 8
                ? "Account created. You can now log in."
                : $"Account creation failed: {DescribeNewAccountResult(newAccount.Result)}");
            return;
        }

        if (packet is S.Login login)
        {
            _session.SetStatus($"Login failed: {DescribeLoginResult(login.Result)}");
            _session.Notify($"Login failed: {DescribeLoginResult(login.Result)}");
            return;
        }

        if (packet is S.LoginSuccess loginSuccess)
        {
            _player.Characters.Clear();
            _player.Characters.AddRange(loginSuccess.Characters);
            _session.SetStatus(_session.Localization.T("ui.status.login_ok", "Login successful."));
            _session.SetStage(SessionStage.Select);
            return;
        }

        if (packet is S.NewCharacter newCharacter)
        {
            _session.Notify(newCharacter.Result == 10
                ? "Character created."
                : $"Character creation failed: {DescribeNewCharacterResult(newCharacter.Result)}");
            return;
        }

        if (packet is S.NewCharacterSuccess newCharacterSuccess)
        {
            _player.Characters.Add(newCharacterSuccess.CharInfo);
            _session.Notify($"Character {newCharacterSuccess.CharInfo.Name} created.");
            return;
        }

        if (packet is S.DeleteCharacter deleteCharacter)
        {
            _session.Notify($"Character deletion failed: {DescribeDeleteCharacterResult(deleteCharacter.Result)}");
            return;
        }

        if (packet is S.DeleteCharacterSuccess deleteCharacterSuccess)
        {
            for (int i = _player.Characters.Count - 1; i >= 0; i--)
            {
                if (_player.Characters[i].Index == deleteCharacterSuccess.CharacterIndex)
                    _player.Characters.RemoveAt(i);
            }
            _session.Notify("Character deleted.");
            return;
        }

        if (packet is S.StartGame startGame)
        {
            if (startGame.Result >= 4)
            {
                _session.SetStatus("Entering game...");
                return;
            }
            string error = startGame.Result switch
            {
                0 => "Start game failed: disabled.",
                1 => "Start game failed: not logged in.",
                2 => "Start game failed: character not found.",
                3 => "Start game failed: internal error.",
                _ => $"Start game failed ({startGame.Result}).",
            };
            _session.SetStatus(error);
            _session.Notify(error);
            return;
        }

        if (packet is S.StartGameBanned startGameBanned)
        {
            string message = $"You are banned: {startGameBanned.Reason} (until {startGameBanned.ExpiryDate})";
            _session.SetStatus(message);
            _session.Notify(message);
            return;
        }

        if (packet is S.LogOutSuccess logOutSuccess)
        {
            _player.ResetForCharacterEntry();
            _world.ClearEntities();
            _player.Characters.Clear();
            _player.Characters.AddRange(logOutSuccess.Characters);
            _session.SetStatus("Logged out.");
            _session.SetStage(SessionStage.Select);
            return;
        }

        if (packet is S.LogOutFailed)
        {
            _session.Notify("Logout failed.");
            return;
        }

        // ------------------------------------------------------------ map & local player

        if (packet is S.MapInformation mapInformation)
        {
            ApplyMapMetadata(mapInformation.MapIndex, mapInformation.FileName, mapInformation.Title,
                mapInformation.MiniMap, mapInformation.BigMap, mapInformation.Music,
                mapInformation.Lights, mapInformation.MapDarkLight, mapInformation.WeatherParticles);
            _world.ClearEntities();
            _session.SetStage(SessionStage.InGame);
            _session.FireMapChanged(mapInformation.MapIndex, mapInformation.Title);

            if (_catalog.WorldNavGraph.Maps.Count == 0 && _catalog.WorldNavGraph.Portals.Count == 0)
                _commands.SendRequestWorldNavGraph();
            return;
        }

        if (packet is S.MapChanged mapChanged)
        {
            ApplyMapMetadata(mapChanged.MapIndex, mapChanged.FileName, mapChanged.Title,
                mapChanged.MiniMap, mapChanged.BigMap, mapChanged.Music,
                mapChanged.Lights, mapChanged.MapDarkLight, mapChanged.Weather);
            _world.ClearEntities();
            _player.Location = new CorePoint(mapChanged.Location.X, mapChanged.Location.Y);
            _player.PreviousLocation = _player.Location;
            _player.Direction = mapChanged.Direction;
            _player.CurrentAction = _player.Dead ? MirAction.Dead : MirAction.Standing;
            _player.ActionStartMs = nowMs;
            if (_session.Stage != SessionStage.InGame)
                _session.SetStage(SessionStage.InGame);
            _session.FireMapChanged(mapChanged.MapIndex, mapChanged.Title);
            return;
        }

        if (packet is S.TimeOfDay timeOfDay)
        {
            _world.Lights = timeOfDay.Lights;
            return;
        }

        if (packet is S.BaseStatsInfo baseStatsInfo)
        {
            _player.CoreStats = baseStatsInfo.Stats;
            _player.RefreshStats();
            _session.FireStateChanged();
            return;
        }

        // HeroInformation derives from UserInformation; the hero system is not modeled here.
        if (packet is S.HeroInformation)
            return;

        if (packet is S.UserInformation userInformation)
        {
            _player.ObjectId = userInformation.ObjectID;
            _player.Name = userInformation.Name;
            _player.GuildName = userInformation.GuildName;
            _player.GuildRank = userInformation.GuildRank;
            _player.Class = userInformation.Class;
            _player.Gender = userInformation.Gender;
            _player.Hair = userInformation.Hair;
            _player.Level = userInformation.Level;
            _player.HP = userInformation.HP;
            _player.MP = userInformation.MP;
            _player.Experience = userInformation.Experience;
            _player.MaxExperience = userInformation.MaxExperience;
            _player.Location = new CorePoint(userInformation.Location.X, userInformation.Location.Y);
            _player.PreviousLocation = _player.Location;
            _player.Direction = userInformation.Direction;
            _player.Dead = userInformation.HP <= 0;
            _player.CurrentAction = _player.Dead ? MirAction.Dead : MirAction.Standing;
            _player.ActionStartMs = nowMs;
            _player.Gold = userInformation.Gold;
            _player.Credit = userInformation.Credit;

            if (userInformation.Inventory != null)
                _player.Inventory = userInformation.Inventory;
            if (userInformation.Equipment != null)
                _player.Equipment = userInformation.Equipment;
            if (userInformation.QuestInventory != null)
                _player.QuestInventory = userInformation.QuestInventory;

            _player.Magics.Clear();
            _player.Magics.AddRange(userInformation.Magics);

            _catalog.BindItemInfos(_player.Inventory);
            _catalog.BindItemInfos(_player.Equipment);
            _catalog.BindItemInfos(_player.QuestInventory);

            SyncPlayerVisualsFromEquipment();
            _player.RefreshStats();

            _commands.LocalObjectId = userInformation.ObjectID;
            _session.FireStateChanged();
            return;
        }

        if (packet is S.UserLocation userLocation)
        {
            var next = new CorePoint(userLocation.Location.X, userLocation.Location.Y);
            _session.OnServerUserLocation(next, userLocation.Direction, nowMs);
            return;
        }

        if (packet is S.UserSlotsRefresh slotsRefresh)
        {
            if (slotsRefresh.Inventory != null)
            {
                _player.Inventory = slotsRefresh.Inventory;
                _catalog.BindItemInfos(_player.Inventory);
            }
            if (slotsRefresh.Equipment != null)
            {
                _player.Equipment = slotsRefresh.Equipment;
                _catalog.BindItemInfos(_player.Equipment);
            }
            SyncPlayerVisualsFromEquipment();
            _player.RefreshStats();
            _session.FireStateChanged();
            return;
        }

        if (packet is S.HealthChanged healthChanged)
        {
            _player.HP = healthChanged.HP;
            _player.MP = healthChanged.MP;
            if (_player.HP > _player.MaxHP) _player.MaxHP = _player.HP;
            if (_player.MP > _player.MaxMP) _player.MaxMP = _player.MP;
            return;
        }

        if (packet is S.GainExperience gainExperience)
        {
            _player.Experience += gainExperience.Amount;
            return;
        }

        if (packet is S.LevelChanged levelChanged)
        {
            _player.Level = levelChanged.Level;
            _player.Experience = levelChanged.Experience;
            _player.MaxExperience = levelChanged.MaxExperience;
            _player.RefreshStats();
            return;
        }

        if (packet is S.GainedGold gainedGold)
        {
            _player.Gold = _player.Gold > uint.MaxValue - gainedGold.Gold ? uint.MaxValue : _player.Gold + gainedGold.Gold;
            return;
        }

        if (packet is S.LoseGold loseGold)
        {
            _player.Gold = _player.Gold >= loseGold.Gold ? _player.Gold - loseGold.Gold : 0;
            return;
        }

        if (packet is S.GainedCredit gainedCredit)
        {
            _player.Credit = _player.Credit > uint.MaxValue - gainedCredit.Credit ? uint.MaxValue : _player.Credit + gainedCredit.Credit;
            return;
        }

        if (packet is S.LoseCredit loseCredit)
        {
            _player.Credit = _player.Credit >= loseCredit.Credit ? _player.Credit - loseCredit.Credit : 0;
            return;
        }

        if (packet is S.Death death)
        {
            _player.Dead = true;
            _player.HP = 0;
            _player.Location = new CorePoint(death.Location.X, death.Location.Y);
            _player.PreviousLocation = _player.Location;
            _player.Direction = death.Direction;
            _player.CurrentAction = MirAction.Die;
            _player.ActionStartMs = nowMs;
            _player.ActionDurationMs = 500;
            _session.CancelCombat();
            _session.CancelAutoPilot();
            _session.FireStateChanged();
            return;
        }

        if (packet is S.Revived)
        {
            _player.Dead = false;
            _player.RefreshStats();
            _player.HP = _player.MaxHP;
            _player.MP = _player.MaxMP;
            _player.PreviousLocation = _player.Location;
            _player.CurrentAction = MirAction.Standing;
            _player.ActionStartMs = nowMs;
            _session.FireStateChanged();
            return;
        }

        if (packet is S.ChangeAMode changeAMode)
        {
            _player.AttackMode = changeAMode.Mode;
            return;
        }

        if (packet is S.ChangePMode changePMode)
        {
            _player.PetMode = changePMode.Mode;
            return;
        }

        if (packet is S.RefreshItem refreshItem)
        {
            if (refreshItem.Item != null)
            {
                _catalog.BindItemInfo(refreshItem.Item);
                ReplaceItemByUniqueId(refreshItem.Item.UniqueID, refreshItem.Item);
            }
            return;
        }

        if (packet is S.GainedItem gainedItem)
        {
            _catalog.BindItemInfo(gainedItem.Item);
            for (int i = 0; i < _player.Inventory.Length; i++)
            {
                if (_player.Inventory[i] != null) continue;
                _player.Inventory[i] = gainedItem.Item;
                break;
            }
            _session.FireStateChanged();
            return;
        }

        if (packet is S.MoveItem moveItem)
        {
            if (moveItem.Success)
                MoveItemInGrid(moveItem.Grid, moveItem.From, moveItem.To);
            return;
        }

        if (packet is S.EquipItem equipItem)
        {
            if (equipItem.Success)
            {
                var item = FindItemByUniqueId(equipItem.UniqueID, out var sourceArray, out var sourceSlot);
                if (item != null && sourceArray != null && equipItem.To >= 0 && equipItem.To < _player.Equipment.Length)
                {
                    var replaced = _player.Equipment[equipItem.To];
                    _player.Equipment[equipItem.To] = item;
                    sourceArray[sourceSlot] = replaced;
                    _catalog.BindItemInfo(item);
                    _catalog.BindItemInfo(replaced);
                    SyncPlayerVisualsFromEquipment();
                    _player.RefreshStats();
                }
            }
            _session.FireStateChanged();
            return;
        }

        if (packet is S.RemoveItem removeItem)
        {
            if (removeItem.Success)
            {
                var item = FindItemByUniqueId(removeItem.UniqueID, out var sourceArray, out var sourceSlot);
                if (item != null && sourceArray != null)
                {
                    sourceArray[sourceSlot] = null;
                    if (removeItem.Grid != MirGridType.Inventory &&
                        removeItem.To >= 0 && removeItem.To < _player.Inventory.Length)
                        _player.Inventory[removeItem.To] = item;
                    SyncPlayerVisualsFromEquipment();
                    _player.RefreshStats();
                }
            }
            _session.FireStateChanged();
            return;
        }

        if (packet is S.DeleteItem deleteItem)
        {
            var item = FindItemByUniqueId(deleteItem.UniqueID, out var sourceArray, out var sourceSlot);
            if (item != null && sourceArray != null)
            {
                item.Count = (ushort)Math.Max(0, item.Count - deleteItem.Count);
                if (item.Count == 0)
                    sourceArray[sourceSlot] = null;
            }
            _session.FireStateChanged();
            return;
        }

        if (packet is S.UseItem useItem)
        {
            if (!useItem.Success)
                _session.Notify("Cannot use that item.");
            return;
        }

        if (packet is S.DropItem dropItem)
        {
            if (dropItem.Success)
            {
                var item = FindItemByUniqueId(dropItem.UniqueID, out var sourceArray, out var sourceSlot);
                if (item != null && sourceArray != null)
                {
                    item.Count = (ushort)Math.Max(0, item.Count - dropItem.Count);
                    if (item.Count == 0)
                        sourceArray[sourceSlot] = null;
                }
            }
            _session.FireStateChanged();
            return;
        }

        if (packet is S.UserStorage userStorage)
        {
            if (userStorage.Storage != null)
            {
                _player.Storage = userStorage.Storage;
                _catalog.BindItemInfos(_player.Storage);
            }
            return;
        }

        if (packet is S.NewMagic newMagic)
        {
            if (newMagic.Hero) return;
            var existing = _player.FindMagic(newMagic.Magic.Spell);
            if (existing != null)
                _player.Magics[_player.Magics.IndexOf(existing)] = newMagic.Magic;
            else
                _player.Magics.Add(newMagic.Magic);
            return;
        }

        if (packet is S.MagicDelay magicDelay)
        {
            if (magicDelay.ObjectID != _player.ObjectId) return;
            var magic = _player.FindMagic(magicDelay.Spell);
            if (magic != null)
                magic.Delay = magicDelay.Delay;
            return;
        }

        if (packet is S.MagicLeveled magicLeveled)
        {
            if (magicLeveled.ObjectID != _player.ObjectId) return;
            var magic = _player.FindMagic(magicLeveled.Spell);
            if (magic != null)
            {
                magic.Level = magicLeveled.Level;
                magic.Experience = magicLeveled.Experience;
            }
            return;
        }

        if (packet is S.RemoveMagic removeMagic)
        {
            if (removeMagic.PlaceId >= 0 && removeMagic.PlaceId < _player.Magics.Count)
                _player.Magics.RemoveAt(removeMagic.PlaceId);
            return;
        }

        if (packet is S.AddBuff addBuff)
        {
            var buff = addBuff.Buff;
            var state = new ClientBuffState
            {
                Type = buff.Type,
                Caster = buff.Caster ?? string.Empty,
                Visible = buff.Visible,
                ObjectId = buff.ObjectID,
                ExpireTimeMs = buff.Infinite ? 0 : nowMs + buff.ExpireTime,
                Infinite = buff.Infinite,
                Paused = buff.Paused,
                Values = buff.Stats,
            };

            for (int i = 0; i < _player.Buffs.Count; i++)
            {
                if (_player.Buffs[i].Type != buff.Type) continue;
                _player.Buffs[i] = state;
                _player.RefreshStats();
                return;
            }
            _player.Buffs.Add(state);
            _player.RefreshStats();
            return;
        }

        if (packet is S.RemoveBuff removeBuff)
        {
            if (removeBuff.ObjectID != 0 && removeBuff.ObjectID != _player.ObjectId) return;
            for (int i = _player.Buffs.Count - 1; i >= 0; i--)
            {
                if (_player.Buffs[i].Type != removeBuff.Type) continue;
                _player.Buffs.RemoveAt(i);
            }
            _player.RefreshStats();
            return;
        }

        if (packet is S.PauseBuff pauseBuff)
        {
            if (pauseBuff.ObjectID != 0 && pauseBuff.ObjectID != _player.ObjectId) return;
            foreach (var buff in _player.Buffs)
            {
                if (buff.Type != pauseBuff.Type) continue;
                buff.Paused = pauseBuff.Paused;
            }
            _player.RefreshStats();
            return;
        }

        // ------------------------------------------------------------ world entities

        // ObjectHero derives from ObjectPlayer; keep one handling path with a kind switch.
        if (packet is S.ObjectPlayer objectPlayer)
        {
            var entity = GetOrCreateEntity(objectPlayer.ObjectID,
                packet is S.ObjectHero ? EntityKind.Hero : EntityKind.Player, nowMs);

            entity.Name = objectPlayer.Name;
            entity.GuildName = objectPlayer.GuildName;
            entity.GuildRankName = objectPlayer.GuildRankName;
            entity.NameColorArgb = (uint)objectPlayer.NameColour.ToArgb();
            entity.Class = objectPlayer.Class;
            entity.Gender = objectPlayer.Gender;
            entity.Level = objectPlayer.Level;
            entity.Location = new CorePoint(objectPlayer.Location.X, objectPlayer.Location.Y);
            entity.PreviousLocation = entity.Location;
            entity.Direction = objectPlayer.Direction;
            entity.Hair = objectPlayer.Hair;
            entity.Light = objectPlayer.Light;
            entity.Weapon = objectPlayer.Weapon;
            entity.WeaponEffect = objectPlayer.WeaponEffect;
            entity.Armour = objectPlayer.Armour;
            entity.Poison = objectPlayer.Poison;
            entity.Dead = objectPlayer.Dead;
            entity.Hidden = objectPlayer.Hidden;
            entity.WingEffect = objectPlayer.WingEffect;
            entity.MountType = objectPlayer.MountType;
            entity.RidingMount = objectPlayer.RidingMount;
            entity.CurrentAction = entity.Dead ? MirAction.Dead : MirAction.Standing;
            entity.ActionStartMs = nowMs;
            entity.LastUpdatedMs = nowMs;
            return;
        }

        if (packet is S.ObjectMonster objectMonster)
        {
            var entity = GetOrCreateEntity(objectMonster.ObjectID, EntityKind.Monster, nowMs);
            entity.Name = objectMonster.Name;
            entity.NameColorArgb = (uint)objectMonster.NameColour.ToArgb();
            entity.Location = new CorePoint(objectMonster.Location.X, objectMonster.Location.Y);
            entity.PreviousLocation = entity.Location;
            entity.MonsterImage = objectMonster.Image;
            entity.Direction = objectMonster.Direction;
            entity.MonsterAi = objectMonster.AI;
            entity.Light = objectMonster.Light;
            entity.Dead = objectMonster.Dead;
            entity.Poison = objectMonster.Poison;
            entity.Hidden = objectMonster.Hidden;
            entity.IsPet = objectMonster.MasterObjectId != 0;
            entity.IsBoss = objectMonster.Rarity == MonsterType.Elite;
            entity.CurrentAction = entity.Dead ? MirAction.Dead : MirAction.Standing;
            entity.ActionStartMs = nowMs;
            entity.LastUpdatedMs = nowMs;
            return;
        }

        if (packet is S.ObjectNPC objectNpc)
        {
            var entity = GetOrCreateEntity(objectNpc.ObjectID, EntityKind.Npc, nowMs);
            entity.Name = objectNpc.Name;
            entity.NameColorArgb = (uint)objectNpc.NameColour.ToArgb();
            entity.NpcImage = objectNpc.Image;
            entity.Location = new CorePoint(objectNpc.Location.X, objectNpc.Location.Y);
            entity.PreviousLocation = entity.Location;
            entity.Direction = objectNpc.Direction;
            entity.LastUpdatedMs = nowMs;
            return;
        }

        if (packet is S.ObjectItem objectItem)
        {
            var entity = GetOrCreateEntity(objectItem.ObjectID, EntityKind.Item, nowMs);
            entity.Name = objectItem.Name;
            entity.NameColorArgb = (uint)objectItem.NameColour.ToArgb();
            entity.ItemImage = objectItem.Image;
            entity.Location = new CorePoint(objectItem.Location.X, objectItem.Location.Y);
            entity.PreviousLocation = entity.Location;
            entity.LastUpdatedMs = nowMs;
            return;
        }

        if (packet is S.ObjectSpell objectSpell)
        {
            var entity = GetOrCreateEntity(objectSpell.ObjectID, EntityKind.Spell, nowMs);
            entity.SpellType = objectSpell.Spell;
            entity.Location = new CorePoint(objectSpell.Location.X, objectSpell.Location.Y);
            entity.PreviousLocation = entity.Location;
            entity.Direction = objectSpell.Direction;
            entity.LastUpdatedMs = nowMs;
            return;
        }

        if (packet is S.ObjectRemove objectRemove)
        {
            _world.RemoveEntity(objectRemove.ObjectID);
            return;
        }

        if (packet is S.ObjectTurn objectTurn)
        {
            if (_world.TryGetEntity(objectTurn.ObjectID, out var entity) && entity != null)
            {
                entity.Location = new CorePoint(objectTurn.Location.X, objectTurn.Location.Y);
                entity.PreviousLocation = entity.Location;
                entity.Direction = objectTurn.Direction;
                SetAction(entity, MirAction.Standing, nowMs);
            }
            return;
        }

        if (packet is S.ObjectWalk objectWalk)
        {
            if (_world.TryGetEntity(objectWalk.ObjectID, out var entity) && entity != null)
            {
                entity.PreviousLocation = entity.Location;
                entity.Location = new CorePoint(objectWalk.Location.X, objectWalk.Location.Y);
                entity.Direction = objectWalk.Direction;
                entity.ActionDurationMs = 600;
                SetAction(entity, MirAction.Walking, nowMs);
            }
            return;
        }

        if (packet is S.ObjectRun objectRun)
        {
            if (_world.TryGetEntity(objectRun.ObjectID, out var entity) && entity != null)
            {
                entity.PreviousLocation = entity.Location;
                entity.Location = new CorePoint(objectRun.Location.X, objectRun.Location.Y);
                entity.Direction = objectRun.Direction;
                entity.ActionDurationMs = 600;
                SetAction(entity, MirAction.Running, nowMs);
            }
            return;
        }

        if (packet is S.ObjectAttack objectAttack)
        {
            if (_world.TryGetEntity(objectAttack.ObjectID, out var entity) && entity != null)
            {
                entity.Location = new CorePoint(objectAttack.Location.X, objectAttack.Location.Y);
                entity.PreviousLocation = entity.Location;
                entity.Direction = objectAttack.Direction;
                entity.ActionDurationMs = 560;
                SetAction(entity, MirAction.Attack1, nowMs);
            }
            return;
        }

        if (packet is S.ObjectMagic objectMagic)
        {
            if (_world.TryGetEntity(objectMagic.ObjectID, out var entity) && entity != null)
            {
                entity.Location = new CorePoint(objectMagic.Location.X, objectMagic.Location.Y);
                entity.PreviousLocation = entity.Location;
                entity.Direction = objectMagic.Direction;
                entity.SpellType = objectMagic.Spell;
                entity.ActionDurationMs = 600;
                SetAction(entity, MirAction.Spell, nowMs);
            }
            return;
        }

        if (packet is S.ObjectStruck objectStruck)
        {
            if (_world.TryGetEntity(objectStruck.ObjectID, out var entity) && entity != null)
            {
                entity.ActionDurationMs = 300;
                SetAction(entity, MirAction.Struck, nowMs);
            }
            return;
        }

        if (packet is S.ObjectDied objectDied)
        {
            if (_world.TryGetEntity(objectDied.ObjectID, out var entity) && entity != null)
            {
                entity.Dead = true;
                entity.PercentHealth = 0;
                entity.Location = new CorePoint(objectDied.Location.X, objectDied.Location.Y);
                entity.PreviousLocation = entity.Location;
                entity.Direction = objectDied.Direction;
                entity.ActionDurationMs = 500;
                SetAction(entity, MirAction.Die, nowMs);
            }
            return;
        }

        if (packet is S.ObjectRevived objectRevived)
        {
            if (_world.TryGetEntity(objectRevived.ObjectID, out var entity) && entity != null)
            {
                entity.Dead = false;
                entity.PercentHealth = 100;
                entity.PreviousLocation = entity.Location;
                SetAction(entity, MirAction.Standing, nowMs);
            }
            return;
        }

        if (packet is S.ObjectHealth objectHealth)
        {
            if (_world.TryGetEntity(objectHealth.ObjectID, out var entity) && entity != null)
            {
                entity.PercentHealth = objectHealth.Percent;
                entity.LastUpdatedMs = nowMs;
            }
            return;
        }

        if (packet is S.ObjectMana objectMana)
        {
            // Mana percentage only; no absolute mana values are carried for remote entities.
            if (_world.TryGetEntity(objectMana.ObjectID, out var entity) && entity != null)
                entity.LastUpdatedMs = nowMs;
            return;
        }

        if (packet is S.ObjectName objectName)
        {
            if (_world.TryGetEntity(objectName.ObjectID, out var entity) && entity != null)
            {
                entity.Name = objectName.Name;
                entity.LastUpdatedMs = nowMs;
            }
            return;
        }

        if (packet is S.ObjectHidden objectHidden)
        {
            if (_world.TryGetEntity(objectHidden.ObjectID, out var entity) && entity != null)
            {
                entity.Hidden = objectHidden.Hidden;
                entity.LastUpdatedMs = nowMs;
            }
            return;
        }

        if (packet is S.ObjectTeleportOut objectTeleportOut)
        {
            if (_world.TryGetEntity(objectTeleportOut.ObjectID, out var entity) && entity != null)
                SetAction(entity, MirAction.Hide, nowMs);
            return;
        }

        if (packet is S.ObjectTeleportIn objectTeleportIn)
        {
            if (_world.TryGetEntity(objectTeleportIn.ObjectID, out var entity) && entity != null)
                SetAction(entity, MirAction.Appear, nowMs);
            return;
        }

        if (packet is S.ObjectChat objectChat)
        {
            string text = objectChat.Text;
            if (_world.TryGetEntity(objectChat.ObjectID, out var speaker) && speaker != null &&
                !string.IsNullOrEmpty(speaker.Name))
                text = $"{speaker.Name}: {objectChat.Text}";
            _session.AddChat(new ChatEntry(nowMs, objectChat.Type, text));
            return;
        }

        if (packet is S.DamageIndicator damageIndicator)
        {
            var location = _player.Location;
            if (_world.TryGetEntity(damageIndicator.ObjectID, out var target) && target != null)
                location = target.Location;
            _session.AddDamage(new DamagePopEvent(
                damageIndicator.ObjectID,
                location,
                damageIndicator.Damage,
                damageIndicator.Type,
                damageIndicator.Damage.ToString(),
                nowMs));
            return;
        }

        if (packet is S.Chat chat)
        {
            _session.AddChat(new ChatEntry(nowMs, chat.Type, chat.Message));
            return;
        }

        // ------------------------------------------------------------ npc & quests

        if (packet is S.NPCResponse npcResponse)
        {
            var dialog = _player.NpcDialog;
            dialog.Lines.Clear();
            dialog.ShowGoods = false;
            dialog.ShowStorage = false;

            if (npcResponse.Page == null || npcResponse.Page.Count == 0)
            {
                dialog.Open = false;
                return;
            }

            dialog.Open = true;
            dialog.Lines.AddRange(npcResponse.Page);

            if (dialog.NpcObjectId != 0 && _world.TryGetEntity(dialog.NpcObjectId, out var npc) && npc != null)
                dialog.NpcName = npc.Name;
            return;
        }

        if (packet is S.NPCGoods npcGoods)
        {
            var dialog = _player.NpcDialog;
            dialog.Open = true;
            dialog.Goods.Clear();
            dialog.Goods.AddRange(npcGoods.List);
            foreach (var goodsItem in dialog.Goods)
                _catalog.BindItemInfo(goodsItem);
            dialog.Rate = npcGoods.Rate;
            dialog.ActivePanel = npcGoods.Type;
            dialog.ShowGoods = true;
            return;
        }

        if (packet is S.NPCStorage)
        {
            var dialog = _player.NpcDialog;
            dialog.Open = true;
            dialog.ShowStorage = true;
            return;
        }

        if (packet is S.NewQuestInfo newQuestInfo)
        {
            _catalog.Quests[newQuestInfo.Info.Index] = newQuestInfo.Info;
            return;
        }

        if (packet is S.ChangeQuest changeQuest)
        {
            var progress = changeQuest.Quest;
            switch (changeQuest.QuestState)
            {
                case QuestState.Add:
                    if (!_player.CurrentQuests.Any(q => q.Id == progress.Id))
                        _player.CurrentQuests.Add(progress);
                    break;

                case QuestState.Update:
                    var existing = _player.CurrentQuests.FirstOrDefault(q => q.Id == progress.Id);
                    if (existing != null)
                    {
                        existing.TaskList = new List<string>(progress.TaskList);
                        existing.Taken = progress.Taken;
                        existing.Completed = progress.Completed;
                        existing.New = progress.New;
                    }
                    else
                    {
                        _player.CurrentQuests.Add(progress);
                    }
                    break;

                case QuestState.Remove:
                    for (int i = _player.CurrentQuests.Count - 1; i >= 0; i--)
                    {
                        if (_player.CurrentQuests[i].Id == progress.Id)
                            _player.CurrentQuests.RemoveAt(i);
                    }
                    break;
            }

            if (changeQuest.TrackQuest && !_player.TrackedQuests.Contains(progress.Id))
                _player.TrackedQuests.Add(progress.Id);
            return;
        }

        if (packet is S.CompleteQuest completeQuest)
        {
            foreach (int questId in completeQuest.CompletedQuests)
            {
                if (!_player.CompletedQuests.Contains(questId))
                    _player.CompletedQuests.Add(questId);
                _player.TrackedQuests.Remove(questId);
                for (int i = _player.CurrentQuests.Count - 1; i >= 0; i--)
                {
                    if (_player.CurrentQuests[i].Id == questId)
                        _player.CurrentQuests.RemoveAt(i);
                }
            }
            return;
        }

        // ------------------------------------------------------------ social

        if (packet is S.SwitchGroup switchGroup)
        {
            _player.Group.AllowGroup = switchGroup.AllowGroup;
            if (!switchGroup.AllowGroup)
                _player.Group.Members.Clear();
            return;
        }

        if (packet is S.AddMember addMember)
        {
            if (!_player.Group.Members.Contains(addMember.Name))
                _player.Group.Members.Add(addMember.Name);
            return;
        }

        if (packet is S.DeleteMember deleteMember)
        {
            if (string.Equals(deleteMember.Name, _player.Name, StringComparison.OrdinalIgnoreCase))
                _player.Group.Members.Clear();
            else
                _player.Group.Members.Remove(deleteMember.Name);
            _player.Group.MemberMaps.Remove(deleteMember.Name);
            return;
        }

        if (packet is S.DeleteGroup)
        {
            _player.Group.Members.Clear();
            _player.Group.MemberMaps.Clear();
            return;
        }

        if (packet is S.GroupInvite groupInvite)
        {
            _player.Group.PendingInviteFrom = groupInvite.Name;
            _session.Notify($"{groupInvite.Name} has invited you to a group.");
            return;
        }

        if (packet is S.GroupMembersMap groupMembersMap)
        {
            _player.Group.MemberMaps[groupMembersMap.PlayerName] = groupMembersMap.PlayerMap;
            return;
        }

        if (packet is S.GuildStatus guildStatus)
        {
            _player.Guild.Name = guildStatus.GuildName;
            _player.Guild.Level = guildStatus.Level;
            _player.Guild.Experience = guildStatus.Experience;
            _player.Guild.MaxExperience = guildStatus.MaxExperience;
            _player.Guild.Gold = guildStatus.Gold;
            _player.Guild.SparePoints = guildStatus.SparePoints;
            _player.Guild.MemberCount = guildStatus.MemberCount;
            _player.Guild.MaxMembers = guildStatus.MaxMembers;
            _player.GuildName = guildStatus.GuildName;
            _player.GuildRank = guildStatus.GuildRankName;
            return;
        }

        if (packet is S.GuildNoticeChange guildNoticeChange)
        {
            if (guildNoticeChange.update >= 0)
                _player.Guild.Notice = string.Join(Environment.NewLine, guildNoticeChange.notice);
            return;
        }

        if (packet is S.GuildInvite guildInvite)
        {
            _player.Guild.PendingInviteGuild = guildInvite.Name;
            _session.Notify($"{guildInvite.Name} has invited you to join a guild.");
            return;
        }

        // ------------------------------------------------------------ trade

        if (packet is S.TradeRequest tradeRequest)
        {
            _player.Trade.Open = false;
            _player.Trade.PartnerName = tradeRequest.Name;
            _session.Notify($"{tradeRequest.Name} wishes to trade with you.");
            return;
        }

        if (packet is S.TradeAccept tradeAccept)
        {
            ResetTrade();
            _player.Trade.Open = true;
            _player.Trade.PartnerName = tradeAccept.Name;
            return;
        }

        if (packet is S.TradeItem tradeItem)
        {
            for (int i = 0; i < tradeItem.TradeItems.Length && i < _player.Trade.PartnerItems.Length; i++)
            {
                _player.Trade.PartnerItems[i] = tradeItem.TradeItems[i];
                _catalog.BindItemInfo(tradeItem.TradeItems[i]);
            }
            return;
        }

        if (packet is S.TradeGold tradeGold)
        {
            _player.Trade.PartnerGold = tradeGold.Amount;
            return;
        }

        if (packet is S.TradeConfirm)
        {
            _player.Trade.PartnerLocked = true;
            return;
        }

        // NOTE: the task list mentions "S.TradeClose"; the actual packet is S.TradeCancel.
        if (packet is S.TradeCancel)
        {
            bool wasOpen = _player.Trade.Open;
            ResetTrade();
            if (wasOpen)
                _session.Notify("Trade cancelled.");
            return;
        }

        // ------------------------------------------------------------ market

        if (packet is S.NPCMarket npcMarket)
        {
            _player.Market.Open = true;
            _player.Market.Listings.Clear();
            _player.Market.Listings.AddRange(npcMarket.Listings);
            foreach (var listing in npcMarket.Listings)
                _catalog.BindItemInfo(listing.Item);
            _player.Market.PageCount = npcMarket.Pages;
            return;
        }

        if (packet is S.NPCMarketPage npcMarketPage)
        {
            _player.Market.Open = true;
            _player.Market.Listings.Clear();
            _player.Market.Listings.AddRange(npcMarketPage.Listings);
            foreach (var listing in npcMarketPage.Listings)
                _catalog.BindItemInfo(listing.Item);
            return;
        }

        if (packet is S.ReceiveMail receiveMail)
        {
            _player.Mail.Clear();
            _player.Mail.AddRange(receiveMail.Mail);
            return;
        }

        // NOTE: the task list mentions "S.FriendsUpdate"; the actual packet is S.FriendUpdate.
        if (packet is S.FriendUpdate friendUpdate)
        {
            _player.Friends.Clear();
            _player.Friends.AddRange(friendUpdate.Friends);
            return;
        }

        // ------------------------------------------------------------ catalogs & new packets

        if (packet is S.NewItemInfo newItemInfo)
        {
            _catalog.Items[newItemInfo.Info.Index] = newItemInfo.Info;
            return;
        }

        if (packet is S.NewMonsterInfo newMonsterInfo)
        {
            _catalog.Monsters[newMonsterInfo.Info.Index] = newMonsterInfo.Info;
            return;
        }

        if (packet is S.NewNPCInfo newNpcInfo)
        {
            _catalog.Npcs[newNpcInfo.Info.Index] = newNpcInfo.Info;
            return;
        }

        if (packet is S.NewRecipeInfo newRecipeInfo)
        {
            // ClientRecipeInfo carries no index of its own; key recipes by their product item index.
            if (newRecipeInfo.Info.Item != null)
                _catalog.Recipes[newRecipeInfo.Info.Item.ItemIndex] = newRecipeInfo.Info;
            return;
        }

        if (packet is S.NewMapInfo newMapInfo)
        {
            _catalog.Maps[newMapInfo.MapIndex] = newMapInfo.Info;
            return;
        }

        if (packet is S.WorldNavGraph worldNavGraph)
        {
            _catalog.WorldNavGraph = worldNavGraph.Graph ?? new Shared.Data.WorldNavGraphData();
            return;
        }

        if (packet is S.LanguageSynced languageSynced)
        {
            _world.MapTitle = languageSynced.CurrentMapTitle;
            _session.Notify($"Language synced: {languageSynced.Language}");
            return;
        }

        if (packet is S.LocalizedCatalogRefresh localizedCatalogRefresh)
        {
            _catalog.ApplyLocalizedCatalogRefresh(localizedCatalogRefresh);
            _world.MapTitle = localizedCatalogRefresh.CurrentMapTitle;

            foreach (var kv in localizedCatalogRefresh.ObjectNames)
            {
                if (!_world.TryGetEntity(kv.Key, out var entity) || entity == null) continue;
                entity.Name = kv.Value;
            }
            _session.FireStateChanged();
            return;
        }

        // Unknown packet: ignore silently.
    }

    // ---------------------------------------------------------------- helpers

    private void ApplyMapMetadata(int mapIndex, string fileName, string title,
        ushort miniMap, ushort bigMap, ushort music,
        LightSetting lights, byte mapDarkLight, WeatherSetting weather)
    {
        _world.MapIndex = mapIndex;
        _world.MapFileName = fileName;
        _world.MapTitle = title;
        _world.MiniMap = miniMap;
        _world.BigMap = bigMap;
        _world.Music = music;
        _world.Lights = lights;
        _world.MapDarkLight = mapDarkLight;
        _world.Weather = weather;
    }

    private EntityModel GetOrCreateEntity(uint objectId, EntityKind kind, long nowMs)
    {
        if (_world.TryGetEntity(objectId, out var existing) && existing != null)
            return existing;

        var model = new EntityModel { ObjectId = objectId, Kind = kind, LastUpdatedMs = nowMs };
        _world.UpsertEntity(model);
        return model;
    }

    private static void SetAction(EntityModel entity, MirAction action, long nowMs)
    {
        entity.CurrentAction = action;
        entity.ActionStartMs = nowMs;
        entity.LastUpdatedMs = nowMs;
    }

    private void MoveItemInGrid(MirGridType grid, int from, int to)
    {
        var array = grid switch
        {
            MirGridType.Inventory => _player.Inventory,
            MirGridType.Equipment => _player.Equipment,
            MirGridType.QuestInventory => _player.QuestInventory,
            MirGridType.Storage => _player.Storage,
            _ => null,
        };
        if (array == null) return;
        if (from < 0 || from >= array.Length || to < 0 || to >= array.Length) return;

        (array[from], array[to]) = (array[to], array[from]);
    }

    private UserItem? FindItemByUniqueId(ulong uniqueId, out UserItem?[]? array, out int slot)
    {
        array = null;
        slot = -1;

        var grids = new UserItem?[]?[]
        {
            _player.Inventory,
            _player.Equipment,
            _player.Belt,
            _player.QuestInventory,
            _player.Storage,
        };

        foreach (var grid in grids)
        {
            if (grid == null) continue;
            for (int i = 0; i < grid.Length; i++)
            {
                var candidate = grid[i];
                if (candidate == null || candidate.UniqueID != uniqueId) continue;
                array = grid;
                slot = i;
                return candidate;
            }
        }
        return null;
    }

    private void ReplaceItemByUniqueId(ulong uniqueId, UserItem? item)
    {
        var replaced = FindItemByUniqueId(uniqueId, out var array, out var slot);
        if (replaced == null || array == null) return;
        array[slot] = item;
        _catalog.BindItemInfo(item);
    }

    private void ResetTrade()
    {
        var trade = _player.Trade;
        trade.Open = false;
        trade.PartnerName = string.Empty;
        for (int i = 0; i < trade.MyItems.Length; i++)
        {
            trade.MyItems[i] = null;
            trade.PartnerItems[i] = null;
        }
        trade.MyGold = 0;
        trade.PartnerGold = 0;
        trade.MyLocked = false;
        trade.PartnerLocked = false;
    }

    private static string DescribeNewAccountResult(byte result) => result switch
    {
        0 => "account creation is disabled.",
        1 => "invalid account id.",
        2 => "invalid password.",
        3 => "invalid email.",
        4 => "invalid name.",
        5 => "invalid secret question.",
        6 => "invalid secret answer.",
        7 => "account already exists.",
        _ => $"unknown error ({result}).",
    };

    private static string DescribeLoginResult(byte result) => result switch
    {
        0 => "login is disabled.",
        1 => "invalid account id.",
        2 => "invalid password.",
        3 => "account does not exist.",
        4 => "wrong password.",
        _ => $"unknown error ({result}).",
    };

    private static string DescribeNewCharacterResult(byte result) => result switch
    {
        0 => "character creation is disabled.",
        1 => "invalid character name.",
        2 => "invalid gender.",
        3 => "invalid class.",
        4 => "maximum characters reached.",
        5 => "character name already exists.",
        _ => $"unknown error ({result}).",
    };

    private void SyncPlayerVisualsFromEquipment()
    {
        if (_player.Equipment == null) return;
        int armourSlot = (int)EquipmentSlot.Armour;
        int weaponSlot = (int)EquipmentSlot.Weapon;
        if (armourSlot >= 0 && armourSlot < _player.Equipment.Length)
        {
            var armour = _player.Equipment[armourSlot];
            _player.Armour = armour?.Info != null ? armour.Info.Shape : (short)0;
            _player.WingEffect = armour?.Info != null ? armour.Info.Effect : (byte)0;
        }
        if (weaponSlot >= 0 && weaponSlot < _player.Equipment.Length)
        {
            var weapon = _player.Equipment[weaponSlot];
            _player.Weapon = weapon?.Info != null ? weapon.Info.Shape : (short)-1;
            _player.WeaponEffect = weapon?.Info != null ? weapon.Info.Effect : (short)0;
        }
    }

    private static string DescribeDeleteCharacterResult(byte result) => result switch
    {
        0 => "character deletion is disabled.",
        1 => "character not found.",
        _ => $"unknown error ({result}).",
    };
}
