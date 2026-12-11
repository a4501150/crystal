using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Client.MirControls;
using Client.MirObjects;
using Client.MirScenes;
using Client.MirScenes.Dialogs;

namespace Client.Debug
{
    // Demo/review data injection for the debug UI previewer (/ui).
    // Dialogs normally read live client state (User stats, item arrays,
    // NPC text...). Before an offscreen render UiDemoData.Apply swaps that
    // state with fabricated data — from a per-dialog JSON supplied via
    // POST /ui/data?dialog=X or from a built-in preset — and returns an
    // undo action so the previous state is restored right after the draw.
    public static class UiDemoData
    {
        // ---- JSON helpers -------------------------------------------------

        static JsonElement? Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var el = JsonSerializer.Deserialize<JsonElement>(json);
                return el.ValueKind == JsonValueKind.Object ? el : null;
            }
            catch
            {
                return null;
            }
        }

        static string Str(JsonElement obj, string key, string def = null)
        {
            if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
                return v.GetString();
            return def;
        }

        static int Int(JsonElement obj, string key, int def = 0)
        {
            if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(key, out var v)) return def;
            if (v.ValueKind == JsonValueKind.Number) return v.GetInt32();
            if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out int i)) return i;
            return def;
        }

        static bool Bool(JsonElement obj, string key, bool def = false)
        {
            if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(key, out var v)) return def;
            if (v.ValueKind == JsonValueKind.True) return true;
            if (v.ValueKind == JsonValueKind.False) return false;
            if (v.ValueKind == JsonValueKind.String && bool.TryParse(v.GetString(), out bool b)) return b;
            return def;
        }

        static IEnumerable<JsonElement> Elements(JsonElement obj, string key)
        {
            if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(key, out var v)) yield break;
            if (v.ValueKind == JsonValueKind.Array)
                foreach (var e in v.EnumerateArray()) yield return e;
        }

        static bool Has(JsonElement obj, string key)
        {
            return obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out _) &&
                   obj.GetProperty(key).ValueKind != JsonValueKind.Null;
        }

        // ---- public entry --------------------------------------------------

        public static string Canonicalize(string name)
        {
            return new string(name.ToLowerInvariant().Where(c => c != '-' && c != '_').ToArray());
        }

        // Applies built-in preset when json is null/empty. Returns an undo
        // action, or null when nothing was applied.
        public static Action Apply(GameScene scene, string canonicalName, MirControl dialog, string json)
        {
            string canonical = Canonicalize(canonicalName);
            JsonElement? parsed = Parse(json) ?? Parse(PresetFor(canonical));
            if (parsed == null) return null;
            var data = parsed.Value;

            var undos = new List<Action>();
            try
            {
                ApplyActor(data, "user", undos);
                ApplyActor(data, "hero", undos);

                ApplyArray("inventory", () => MapObject.User?.Inventory, v => MapObject.User.Inventory = v, data, undos);
                ApplyArray("equipment", () => MapObject.User?.Equipment, v => MapObject.User.Equipment = v, data, undos);
                ApplyArray("trade", () => MapObject.User?.Trade, v => MapObject.User.Trade = v, data, undos);
                ApplyArray("questinventory", () => MapObject.User?.QuestInventory, v => MapObject.User.QuestInventory = v, data, undos);
                ApplyArray("storage", () => GameScene.Storage, v => GameScene.Storage = v, data, undos);
                ApplyArray("guildstorage", () => GameScene.GuildStorage, v => GameScene.GuildStorage = v, data, undos);
                ApplyArray("refine", () => GameScene.Refine, v => GameScene.Refine = v, data, undos);
                ApplyArray("inspect", () => InspectDialog.Items, v => InspectDialog.Items = v, data, undos);
                ApplyArray("awake", () => NPCAwakeDialog.Items, v => NPCAwakeDialog.Items = v, data, undos);
                ApplyArray("mailparcel", () => MailComposeParcelDialog.Items, v => MailComposeParcelDialog.Items = v, data, undos);
                ApplyArray("craft", () => CraftDialog.Slots, v => CraftDialog.Slots = v, data, undos);
                ApplyArray("guesttrade", () => GuestTradeDialog.GuestItems, v => GuestTradeDialog.GuestItems = v, data, undos);
                ApplyArray("heroinventory", () => MapObject.Hero?.Inventory, v => MapObject.Hero.Inventory = v, data, undos);
                ApplyArray("heroequipment", () => MapObject.Hero?.Equipment, v => MapObject.Hero.Equipment = v, data, undos);

                if (Has(data, "magics")) ApplyMagics(data, undos);
                if (Has(data, "npctext")) ApplyNpcText(scene, data, undos);
                if (Has(data, "goods")) ApplyGoods(scene, canonical, data, undos);
                if (Has(data, "listings")) ApplyListings(scene, data, undos);
                if (Has(data, "storagegold"))
                {
                    var oldSg = GameScene.StorageGold;
                    GameScene.StorageGold = (uint)Int(data, "storagegold", (int)oldSg);
                    undos.Add(() => GameScene.StorageGold = oldSg);
                }
                if (Has(data, "guestname") && scene.GuestTradeDialog != null)
                {
                    var oldGn = scene.GuestTradeDialog.GuestName;
                    scene.GuestTradeDialog.GuestName = Str(data, "guestname", oldGn);
                    undos.Add(() => scene.GuestTradeDialog.GuestName = oldGn);
                }
                if (Has(data, "guestgold") && scene.GuestTradeDialog != null)
                {
                    var oldGg = scene.GuestTradeDialog.GuestGold;
                    scene.GuestTradeDialog.GuestGold = (uint)Int(data, "guestgold", (int)oldGg);
                    undos.Add(() => scene.GuestTradeDialog.GuestGold = oldGg);
                }
                if (Has(data, "mails")) ApplyMails(scene, data, undos);
                if (Has(data, "quests")) ApplyQuests(scene, data, undos);
                if (Has(data, "labels") && dialog != null) ApplyLabels(dialog, data, undos);
                if (Has(data, "page") && dialog is CharacterDialog charDialog) ApplyPage(charDialog, data, undos);
                if (Has(data, "selecteditem")) ApplySelectedItem(data, undos);

                if (dialog != null) RefreshDialog(dialog, undos);
            }
            catch
            {
                Undo(undos);
                throw;
            }

            if (undos.Count == 0) return null;
            return () => Undo(undos);
        }

        static void Undo(List<Action> undos)
        {
            for (int i = undos.Count - 1; i >= 0; i--) undos[i]();
        }

        // Re-run the dialog's label refresh so text derived from the injected
        // state (trade name/gold, goods prices...) is recomputed before the
        // draw; also re-run it after the undo so labels return to live state.
        static void RefreshDialog(MirControl dialog, List<Action> undos)
        {
            var mi = dialog.GetType().GetMethod("RefreshInterface",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (mi == null) return;
            try { mi.Invoke(dialog, null); } catch { return; }
            undos.Add(() => { try { mi.Invoke(dialog, null); } catch { } });
        }

        // ---- actor (user / hero) ------------------------------------------

        static void ApplyActor(JsonElement data, string key, List<Action> undos)
        {
            if (!Has(data, key)) return;
            var spec = data.GetProperty(key);
            if (spec.ValueKind != JsonValueKind.Object) return;

            UserObject actor = key == "hero" ? MapObject.Hero : MapObject.User;
            if (actor == null) return;

            Set(actor, nameof(actor.Name), Str(spec, "name", actor.Name), undos);
            if (Has(spec, "gender") && Enum.TryParse<MirGender>(Str(spec, "gender"), true, out var gender))
                Set(actor, nameof(actor.Gender), gender, undos);
            if (Has(spec, "class") && Enum.TryParse<MirClass>(Str(spec, "class"), true, out var cls))
                Set(actor, nameof(actor.Class), cls, undos);
            if (Has(spec, "hair")) Set(actor, nameof(actor.Hair), (byte)Int(spec, "hair", actor.Hair), undos);
            if (Has(spec, "level")) Set(actor, nameof(actor.Level), (ushort)Int(spec, "level", actor.Level), undos);
            if (Has(spec, "hp")) Set(actor, nameof(actor.HP), Int(spec, "hp", actor.HP), undos);
            if (Has(spec, "mp")) Set(actor, nameof(actor.MP), Int(spec, "mp", actor.MP), undos);
            if (Has(spec, "gold"))
            {
                // the wallet lives in the static GameScene.Gold, not on UserObject
                var oldGold = GameScene.Gold;
                GameScene.Gold = (uint)Int(spec, "gold", (int)oldGold);
                undos.Add(() => GameScene.Gold = oldGold);
            }
            if (Has(spec, "experience")) Set(actor, nameof(actor.Experience), (long)Int(spec, "experience"), undos);
            if (Has(spec, "maxexperience")) Set(actor, nameof(actor.MaxExperience), (long)Int(spec, "maxexperience", (int)actor.MaxExperience), undos);
            if (Has(spec, "guildname")) Set(actor, nameof(actor.GuildName), Str(spec, "guildname", actor.GuildName), undos);
            if (Has(spec, "guildrank")) Set(actor, nameof(actor.GuildRankName), Str(spec, "guildrank", actor.GuildRankName), undos);
            if (Has(spec, "tradegold")) Set(actor, nameof(actor.TradeGoldAmount), (uint)Int(spec, "tradegold", (int)actor.TradeGoldAmount), undos);
            if (Has(spec, "tradelocked")) Set(actor, nameof(actor.TradeLocked), Bool(spec, "tradelocked", actor.TradeLocked), undos);

            if (Has(spec, "stats"))
            {
                var statsSpec = spec.GetProperty("stats");
                if (statsSpec.ValueKind == JsonValueKind.Object)
                {
                    var old = actor.Stats;
                    var next = old != null ? new Stats(old) : new Stats();
                    foreach (var pair in statsSpec.EnumerateObject())
                    {
                        string statKey = pair.Name;
                        if (pair.Value.ValueKind == JsonValueKind.Number)
                        {
                            if (TryStat(statKey, out var stat)) next[stat] = pair.Value.GetInt32();
                        }
                        else if (pair.Value.ValueKind == JsonValueKind.Array && pair.Value.GetArrayLength() == 2)
                        {
                            // convenience pair "AC":[min,max] -> Stat.MinAC/Stat.MaxAC
                            if (TryStat("Min" + statKey, out var min) && TryStat("Max" + statKey, out var max))
                            {
                                next[min] = pair.Value[0].GetInt32();
                                next[max] = pair.Value[1].GetInt32();
                            }
                        }
                    }
                    Set(actor, nameof(actor.Stats), next, undos);
                }
            }
        }

        static bool TryStat(string name, out Stat stat)
        {
            return Enum.TryParse(name, true, out stat) && Enum.IsDefined(typeof(Stat), stat);
        }

        static void Set(object obj, string field, object value, List<Action> undos)
        {
            var type = obj.GetType();
            System.Reflection.FieldInfo f = null;
            for (var t = type; t != null && f == null; t = t.BaseType)
                f = t.GetField(field, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                                  System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
            if (f == null) return;
            var old = f.GetValue(obj);
            if (object.Equals(old, value)) return;
            f.SetValue(obj, value);
            undos.Add(() => f.SetValue(obj, old));
        }

        // ---- item arrays ----------------------------------------------------

        static void ApplyArray(string key, Func<UserItem[]> get, Action<UserItem[]> set,
                               JsonElement data, List<Action> undos)
        {
            if (!Has(data, key)) return;
            var current = get();
            if (current == null) return; // not logged in / dialog not usable

            var next = new UserItem[current.Length];
            int autoSlot = 0;
            foreach (var spec in Elements(data, key))
            {
                int slot = Has(spec, "slot") ? Int(spec, "slot", autoSlot) : autoSlot;
                if (slot < 0 || slot >= next.Length) continue;
                next[slot] = MakeItem(spec);
                autoSlot = slot + 1;
            }

            var old = current;
            undos.Add(() => set(old));
            set(next);
        }

        static UserItem MakeItem(JsonElement spec)
        {
            var info = FindInfo(spec);
            if (info == null) return null;
            var item = new UserItem(info);
            int count = Int(spec, "count", 1);
            item.Count = (ushort)Math.Max(1, count);
            if (Has(spec, "dura")) item.CurrentDura = (ushort)Int(spec, "dura", item.CurrentDura);
            if (Has(spec, "maxdura")) item.MaxDura = (ushort)Int(spec, "maxdura", item.MaxDura);
            return item;
        }

        static ItemInfo FindInfo(JsonElement spec)
        {
            var list = GameScene.ItemInfoList;
            if (list == null || list.Count == 0) return null;

            if (Has(spec, "index"))
            {
                int index = Int(spec, "index");
                return list.FirstOrDefault(x => x.Index == index);
            }

            string name = Str(spec, "name");
            if (!string.IsNullOrEmpty(name))
            {
                var match = list.FirstOrDefault(x =>
                    string.Equals(x.FriendlyName, name, StringComparison.Ordinal)) ??
                             list.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.Ordinal));
                if (match != null) return match;
                return list.FirstOrDefault(x => x.FriendlyName != null && x.FriendlyName.Contains(name));
            }

            string byType = Str(spec, "byType");
            if (!string.IsNullOrEmpty(byType) && Enum.TryParse<ItemType>(byType, true, out var type))
            {
                int pick = Int(spec, "pick", 0);
                return list.Where(x => x.Type == type).Skip(pick).FirstOrDefault();
            }

            return null;
        }

        // ---- skills ---------------------------------------------------------

        static void ApplyMagics(JsonElement data, List<Action> undos)
        {
            var actor = MapObject.User;
            if (actor == null) return;

            var next = new List<ClientMagic>();
            foreach (var spec in Elements(data, "magics"))
            {
                string name = Str(spec, "name") ?? "技能";
                // clone the live magic when the name matches so icons stay real
                var magic = actor.Magics.FirstOrDefault(m => m.Name == name)?.MagicClone() ?? new ClientMagic { Name = name };
                if (Has(spec, "level")) magic.Level = (byte)Int(spec, "level", magic.Level);
                if (Has(spec, "key")) magic.Key = (byte)Int(spec, "key", magic.Key);
                if (Has(spec, "icon")) magic.Icon = (byte)Int(spec, "icon", magic.Icon);
                if (Has(spec, "exp")) magic.Experience = (ushort)Int(spec, "exp", magic.Experience);
                next.Add(magic);
            }

            Set(actor, nameof(actor.Magics), next, undos);
        }

        static ClientMagic MagicClone(this ClientMagic m)
        {
            return new ClientMagic
            {
                Name = m.Name,
                Spell = m.Spell,
                BaseCost = m.BaseCost,
                LevelCost = m.LevelCost,
                Icon = m.Icon,
                Level1 = m.Level1,
                Level2 = m.Level2,
                Level3 = m.Level3,
                Need1 = m.Need1,
                Need2 = m.Need2,
                Need3 = m.Need3,
                Level = m.Level,
                Key = m.Key,
                Experience = m.Experience,
                Delay = m.Delay,
                Range = m.Range,
                CastTime = m.CastTime,
            };
        }

        // ---- NPC dialog text -------------------------------------------------

        static void ApplyNpcText(GameScene scene, JsonElement data, List<Action> undos)
        {
            var dialog = scene.NPCDialog;
            if (dialog == null) return;

            var el = data.GetProperty("npctext");
            var lines = new List<string>();
            void AddLine(string raw)
            {
                if (raw == null) return;
                // accept embedded newlines so a single JSON string can carry a
                // whole page: split on \r\n, \n and literal \n escapes
                foreach (var part in raw.Replace("\\r\\n", "\n").Replace("\\n", "\n")
                                        .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
                    lines.Add(part);
            }
            if (el.ValueKind == JsonValueKind.String) AddLine(el.GetString());
            else foreach (var e in Elements(data, "npctext")) AddLine(e.ValueKind == JsonValueKind.String ? e.GetString() : e.ToString());
            if (lines.Count == 0) return;

            var old = new List<string>(dialog.CurrentLines);
            dialog.NewText(lines, true);
            undos.Add(() => { if (old.Count > 0) dialog.NewText(old, false); });
        }

        // ---- NPC goods ---------------------------------------------------------

        // ---- trust merchant listings -------------------------------------------

        static void ApplyListings(GameScene scene, JsonElement data, List<Action> undos)
        {
            var dialog = scene.TrustMerchantDialog;
            if (dialog == null) return;

            var list = new List<ClientAuction>();
            int autoId = 1;
            foreach (var spec in Elements(data, "listings"))
            {
                var item = MakeItem(spec);
                if (item == null) continue;
                var seller = Str(spec, "seller") ?? "演示·商人";
                Enum.TryParse(Str(spec, "itemtype") ?? "Consign", true, out MarketItemType itemType);
                list.Add(new ClientAuction
                {
                    AuctionID = (ulong)autoId++,
                    Item = item,
                    Seller = seller,
                    Price = (uint)Int(spec, "price", 10000),
                    ConsignmentDate = DateTime.Now,
                    ItemType = itemType,
                });
            }
            if (list.Count == 0) return;

            var oldListings = dialog.Listings;
            var oldGameShop = dialog.GameShopListings;
            int oldPage = dialog.Page, oldPageCount = dialog.PageCount;

            dialog.Listings = list;
            dialog.Page = 0;
            dialog.PageCount = 1;
            dialog.UpdateInterface();
            undos.Add(() =>
            {
                dialog.Listings = oldListings;
                dialog.GameShopListings = oldGameShop;
                dialog.Page = oldPage;
                dialog.PageCount = oldPageCount;
                dialog.UpdateInterface();
            });
        }

        // ---- synthesized hero (hero-only dialogs on a hero-less character) ------

        static readonly HashSet<string> HeroDialogNames = new HashSet<string>
        { "herodialog", "heroinventorydialog", "herobeltdialog", "herobuffsdialog" };

        // Creates a fabricated UserHeroObject plus the four hero dialogs when the
        // character has none, so /ui can still review them. Returns an undo action.
        public static Action EnsureHeroDialogs(GameScene scene, string name)
        {
            if (!HeroDialogNames.Contains(Canonicalize(name))) return null;
            if (MapObject.Hero != null) return null;

            var hero = new UserHeroObject(999999)
            {
                Name = "演示·英雄",
                Level = 40,
                Class = MirClass.Warrior,
                Gender = MirGender.Male,
                Hair = 1,
                Stats = new Stats(),
            };
            var oldHero = MapObject.Hero;
            MapObject.Hero = hero;

            // undo entries are registered incrementally so a failure part-way
            // through still cleans up everything created so far
            var undo = new List<Action> { () => MapObject.Hero = oldHero };
            try
            {
                CreateHeroDialog<CharacterDialog>(scene, () => scene.HeroDialog, v => scene.HeroDialog = v,
                    () => new CharacterDialog(MirGridType.HeroEquipment, hero) { Visible = false }, undo);
                CreateHeroDialog<HeroInventoryDialog>(scene, () => scene.HeroInventoryDialog, v => scene.HeroInventoryDialog = v,
                    () => new HeroInventoryDialog { Visible = false }, undo);
                CreateHeroDialog<HeroBeltDialog>(scene, () => scene.HeroBeltDialog, v => scene.HeroBeltDialog = v,
                    () => new HeroBeltDialog { Visible = false }, undo);
                CreateHeroDialog<BuffDialog>(scene, () => scene.HeroBuffsDialog, v => scene.HeroBuffsDialog = v,
                    () => new BuffDialog
                    {
                        Visible = false,
                        Location = new System.Drawing.Point(Settings.ScreenWidth - 170, 80),
                        GetExpandedParameter = () => Settings.ExpandedHeroBuffWindow,
                        SetExpandedParameter = (value) => Settings.ExpandedHeroBuffWindow = value,
                    }, undo);
            }
            catch
            {
                Undo(undo);
                throw;
            }

            return () => Undo(undo);
        }

        static void CreateHeroDialog<T>(GameScene scene, Func<T> get, Action<T> set,
                                        Func<T> create, List<Action> undo) where T : MirControl
        {
            var old = get();
            if (old != null) return; // already exists from an earlier render
            var dialog = create();
            dialog.Parent = scene;
            set(dialog);
            undo.Add(() =>
            {
                dialog.Dispose();
                set(old);
            });
        }

        static void ApplyGoods(GameScene scene, string canonical, JsonElement data, List<Action> undos)
        {
            NPCGoodsDialog dialog =
                canonical == "npcsubgoods" ? scene.NPCSubGoodsDialog :
                canonical == "npccraftgoods" ? scene.NPCCraftGoodsDialog :
                scene.NPCGoodsDialog;
            if (dialog == null) return;

            var list = new List<UserItem>();
            foreach (var spec in Elements(data, "goods"))
            {
                var item = MakeItem(spec);
                if (item != null) list.Add(item);
            }
            if (list.Count == 0) return;

            var oldGoods = dialog.Goods.ToList();
            var oldDisplay = dialog.DisplayGoods.ToList();
            dialog.NewGoods(list);
            // goods prices are rendered as Price() * GameScene.NPCRate, which is
            // zero outside a live NPC session — fake a normal rate for review
            var oldRate = GameScene.NPCRate;
            if (GameScene.NPCRate <= 0)
            {
                GameScene.NPCRate = 1f;
                undos.Add(() => GameScene.NPCRate = oldRate);
            }
            undos.Add(() =>
            {
                dialog.Goods.Clear();
                dialog.Goods.AddRange(oldGoods);
                dialog.DisplayGoods.Clear();
                dialog.DisplayGoods.AddRange(oldDisplay);
                dialog.Update();
            });
        }

        // ---- labels --------------------------------------------------------

        static void ApplyLabels(MirControl dialog, JsonElement data, List<Action> undos)
        {
            foreach (var pair in data.GetProperty("labels").EnumerateObject())
            {
                if (pair.Value.ValueKind != JsonValueKind.String) continue;
                var label = FindLabel(dialog, pair.Name);
                if (label == null) continue;
                string old = label.Text;
                label.Text = pair.Value.GetString();
                undos.Add(() => label.Text = old);
            }
        }

        static MirLabel FindLabel(MirControl root, string fieldName)
        {
            var type = root.GetType();
            for (var t = type; t != null; t = t.BaseType)
            {
                var f = t.GetField(fieldName,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
                if (f != null && typeof(MirLabel).IsAssignableFrom(f.FieldType))
                    return f.GetValue(root) as MirLabel;
            }
            return null;
        }

        // ---- character dialog page ------------------------------------------

        static void ApplyPage(CharacterDialog dialog, JsonElement data, List<Action> undos)
        {
            string page = Str(data, "page") ?? "character";
            var pages = new[] { dialog.CharacterPage, dialog.StatusPage, dialog.StatePage, dialog.SkillPage };
            var saved = pages.Select(p => p.Visible).ToList();

            switch (page.ToLowerInvariant())
            {
                case "status": dialog.ShowStatusPage(); break;
                case "state": dialog.ShowStatePage(); break;
                case "skill": dialog.ShowSkillPage(); break;
                default: dialog.ShowCharacterPage(); break;
            }

            undos.Add(() =>
            {
                for (int i = 0; i < pages.Length; i++) pages[i].Visible = saved[i];
            });
        }

        static void ApplyMails(GameScene scene, JsonElement data, List<Action> undos)
        {
            var actor = MapObject.User;
            if (actor == null) return;
            var list = new List<ClientMail>();
            ulong id = 9001;
            foreach (var spec in Elements(data, "mails"))
            {
                var mail = new ClientMail
                {
                    MailID = id++,
                    SenderName = Str(spec, "sender") ?? "寄售拍卖行",
                    Message = Str(spec, "message") ?? "",
                    Gold = (uint)Int(spec, "gold", 0),
                    Opened = Bool(spec, "opened", false),
                    Collected = Bool(spec, "collected", false),
                    CanReply = Bool(spec, "canreply", true),
                    DateSent = DateTime.Now.AddMinutes(-Int(spec, "minsago", 15)),
                };
                foreach (var itemSpec in Elements(spec, "items"))
                {
                    var it = MakeItem(itemSpec);
                    if (it != null) mail.Items.Add(it);
                }
                list.Add(mail);
            }
            if (list.Count == 0) return;
            var oldMail = actor.Mail;
            actor.Mail = list;
            scene.MailListDialog?.UpdateInterface();
            undos.Add(() => { actor.Mail = oldMail; scene.MailListDialog?.UpdateInterface(); });
        }

        static void ApplyQuests(GameScene scene, JsonElement data, List<Action> undos)
        {
            var actor = MapObject.User;
            if (actor == null) return;
            var list = new List<ClientQuestProgress>();
            int id = 9001;
            foreach (var spec in Elements(data, "quests"))
            {
                var info = new ClientQuestInfo
                {
                    Index = id++,
                    Name = Str(spec, "name") ?? "沃玛教主的威胁",
                    Group = Str(spec, "group") ?? "主线",
                    MinLevelNeeded = Int(spec, "level", 30),
                    RewardExp = (uint)Int(spec, "exp", 80000),
                    RewardGold = (uint)Int(spec, "gold", 50000),
                    Description = new List<string> { Str(spec, "desc") ?? "前往沃玛寺庙清剿魔物并带回战利品。" },
                    ReturnDescription = new List<string> { Str(spec, "ret") ?? "返回比奇省安全区交付任务。" },
                };
                foreach (var rSpec in Elements(spec, "rewards"))
                {
                    var itemInfo = FindInfo(rSpec);
                    if (itemInfo != null)
                        info.RewardsFixedItem.Add(new QuestItemReward { Item = itemInfo, Count = (ushort)Int(rSpec, "count", 1) });
                }
                var prog = new ClientQuestProgress
                {
                    Id = info.Index,
                    QuestInfo = info,
                    Taken = true,
                    Completed = Bool(spec, "completed", false),
                    TaskList = new List<string> { Str(spec, "task") ?? "击杀沃玛护卫 7 / 10" },
                };
                list.Add(prog);
            }
            if (list.Count == 0) return;
            var oldQuests = actor.CurrentQuests;
            actor.CurrentQuests = list;
            scene.QuestLogDialog?.DisplayQuests();
            undos.Add(() => { actor.CurrentQuests = oldQuests; scene.QuestLogDialog?.DisplayQuests(); });
        }

        // ---- socket dialog selected item --------------------------------------

        static void ApplySelectedItem(JsonElement data, List<Action> undos)
        {
            foreach (var spec in Elements(data, "selecteditem"))
            {
                var item = MakeItem(spec);
                if (item == null) continue;
                var old = GameScene.SelectedItem;
                GameScene.SelectedItem = item;
                undos.Add(() => GameScene.SelectedItem = old);
                break;
            }
        }

        // ---- built-in presets ---------------------------------------------------
        // Items are selected byType+pick (deterministic positions in the live
        // ItemInfoList) so presets work with any server data language.

        public static string PresetFor(string canonical)
        {
            switch (canonical)
            {
                case "character":
                    return "{" +
                        "\"user\":{\"name\":\"演示·战神\",\"level\":45,\"class\":\"Warrior\",\"gender\":\"Male\",\"hair\":1," +
                        "\"hp\":812,\"mp\":126,\"gold\":1234567,\"guildname\":\"天下第一会\",\"guildrank\":\"会长\"," +
                        "\"stats\":{\"AC\":[12,45],\"MAC\":[8,28],\"DC\":[15,68],\"MC\":[3,9],\"SC\":[3,9],\"HP\":812,\"MP\":126," +
                        "\"Accuracy\":8,\"Agility\":12,\"Luck\":5,\"AttackSpeed\":3,\"CriticalRate\":6,\"CriticalDamage\":12," +
                        "\"BagWeight\":300,\"WearWeight\":120,\"HandWeight\":80}}," +
                        "\"equipment\":[" +
                        "{\"byType\":\"Weapon\",\"slot\":0,\"dura\":8000,\"maxdura\":10000}," +
                        "{\"byType\":\"Armour\",\"slot\":1,\"dura\":9000,\"maxdura\":12000}," +
                        "{\"byType\":\"Helmet\",\"slot\":2}," +
                        "{\"byType\":\"Necklace\",\"slot\":4}," +
                        "{\"byType\":\"Bracelet\",\"slot\":5},{\"byType\":\"Bracelet\",\"slot\":6}," +
                        "{\"byType\":\"Ring\",\"slot\":7},{\"byType\":\"Ring\",\"slot\":8}," +
                        "{\"byType\":\"Belt\",\"slot\":10},{\"byType\":\"Boots\",\"slot\":11}]," +
                        "\"page\":\"character\"}";

                case "herodialog":
                    return "{" +
                        "\"hero\":{\"name\":\"演示·英雄\",\"level\":40,\"class\":\"Warrior\",\"gender\":\"Male\",\"hair\":1," +
                        "\"hp\":601,\"mp\":85," +
                        "\"stats\":{\"AC\":[10,38],\"MAC\":[6,22],\"DC\":[12,55],\"MC\":[2,7],\"SC\":[2,7],\"HP\":601,\"MP\":85," +
                        "\"Accuracy\":6,\"Agility\":10,\"Luck\":3}}," +
                        "\"heroequipment\":[" +
                        "{\"byType\":\"Weapon\",\"slot\":0,\"dura\":7000,\"maxdura\":9000}," +
                        "{\"byType\":\"Armour\",\"slot\":1,\"dura\":8000,\"maxdura\":11000}," +
                        "{\"byType\":\"Helmet\",\"slot\":2}," +
                        "{\"byType\":\"Necklace\",\"slot\":4},{\"byType\":\"Belt\",\"slot\":10},{\"byType\":\"Boots\",\"slot\":11}]," +
                        "\"page\":\"character\"}";

                case "trustmerchant":
                    return "{" +
                        "\"user\":{\"gold\":5234567}," +
                        "\"listings\":[" +
                        "{\"byType\":\"Weapon\",\"price\":12500000,\"seller\":\"演示·战神\",\"itemtype\":\"Consign\",\"dura\":8000,\"maxdura\":10000}," +
                        "{\"byType\":\"Armour\",\"price\":1200000,\"seller\":\"演示·商人B\",\"itemtype\":\"Auction\",\"dura\":9000,\"maxdura\":12000}," +
                        "{\"byType\":\"Ring\",\"price\":150000,\"seller\":\"演示·商人A\",\"itemtype\":\"Consign\"}," +
                        "{\"byType\":\"Potion\",\"count\":3,\"price\":50000,\"seller\":\"演示·商人C\",\"itemtype\":\"Consign\"}," +
                        "{\"byType\":\"Book\",\"price\":5000,\"seller\":\"演示·商人B\",\"itemtype\":\"Auction\"}]}";

                case "characterstatus":
                    return "{" +
                        "\"user\":{\"name\":\"演示·战神\",\"level\":45,\"class\":\"Warrior\",\"gender\":\"Male\"," +
                        "\"hp\":812,\"mp\":126,\"experience\":3450000,\"maxexperience\":9000000," +
                        "\"stats\":{\"AC\":[12,45],\"MAC\":[8,28],\"DC\":[15,68],\"MC\":[3,9],\"SC\":[3,9],\"HP\":812,\"MP\":126," +
                        "\"Accuracy\":8,\"Agility\":12,\"Luck\":5,\"AttackSpeed\":3,\"CriticalRate\":6,\"CriticalDamage\":12," +
                        "\"MagicResist\":4,\"PoisonResist\":2,\"HealthRecovery\":3,\"SpellRecovery\":2,\"PoisonRecovery\":2," +
                        "\"Holy\":1,\"Freezing\":2,\"PoisonAttack\":3," +
                        "\"BagWeight\":300,\"WearWeight\":120,\"HandWeight\":80}}," +
                        "\"page\":\"status\"}";

                case "characterskill":
                    return "{" +
                        "\"page\":\"skill\"," +
                        "\"magics\":[{" +
                        "\"name\":\"基本剑术\",\"level\":3,\"key\":1},{\"name\":\"攻杀剑术\",\"level\":3,\"key\":2}," +
                        "{\"name\":\"刺杀剑术\",\"level\":3,\"key\":3},{\"name\":\"半月弯刀\",\"level\":3,\"key\":4}," +
                        "{\"name\":\"野蛮冲撞\",\"level\":2,\"key\":5},{\"name\":\"烈火剑法\",\"level\":3,\"key\":6}," +
                        "{\"name\":\"翔空剑法\",\"level\":2,\"key\":7},{\"name\":\"开天斩\",\"level\":1,\"key\":8}]}";

                case "characterstate":
                    return "{\"page\":\"state\",\"user\":{\"level\":45,\"class\":\"Warrior\"}}";

                case "inventory":
                    return "{" +
                        "\"user\":{\"gold\":1284500}," +
                        "\"inventory\":[" +
                        "{\"slot\":0,\"byType\":\"Potion\",\"count\":12,\"dura\":100,\"maxdura\":100}," +
                        "{\"slot\":1,\"byType\":\"Potion\",\"pick\":1,\"count\":12,\"dura\":100,\"maxdura\":100}," +
                        "{\"slot\":2,\"byType\":\"Scroll\",\"count\":5}," +
                        "{\"slot\":3,\"byType\":\"Scroll\",\"pick\":1,\"count\":5}," +
                        "{\"slot\":6,\"byType\":\"Weapon\",\"dura\":5000,\"maxdura\":9000}," +
                        "{\"slot\":7,\"byType\":\"Armour\",\"dura\":6000,\"maxdura\":11000}," +
                        "{\"slot\":8,\"byType\":\"Helmet\"},{\"slot\":9,\"byType\":\"Necklace\"}," +
                        "{\"slot\":10,\"byType\":\"Ring\"},{\"slot\":11,\"byType\":\"Bracelet\"}," +
                        "{\"slot\":12,\"byType\":\"Boots\"},{\"slot\":13,\"byType\":\"Belt\"}," +
                        "{\"slot\":14,\"byType\":\"Potion\",\"count\":18},{\"slot\":15,\"byType\":\"Potion\",\"pick\":1,\"count\":18}," +
                        "{\"slot\":16,\"byType\":\"Scroll\",\"count\":6},{\"slot\":17,\"byType\":\"Scroll\",\"pick\":1,\"count\":6}," +
                        "{\"slot\":18,\"byType\":\"Ore\",\"count\":10},{\"slot\":19,\"byType\":\"Gem\",\"count\":3}," +
                        "{\"slot\":20,\"byType\":\"Book\"},{\"slot\":21,\"byType\":\"Meat\",\"count\":5}]}";

                case "trade":
                    return "{" +
                        "\"user\":{\"name\":\"MacWar1\",\"tradegold\":80000,\"tradeLocked\":false}," +
                        "\"guestname\":\"铁血狂刀\",\"guestgold\":250000," +
                        "\"guesttrade\":[" +
                        "{\"byType\":\"Weapon\",\"dura\":8000,\"maxdura\":10000}," +
                        "{\"byType\":\"Ring\"},{\"byType\":\"Gem\",\"count\":3},{\"byType\":\"Book\"}]," +
                        "\"trade\":[" +
                        "{\"byType\":\"Armour\",\"dura\":7000,\"maxdura\":9000}," +
                        "{\"byType\":\"Necklace\"}," +
                        "{\"byType\":\"Potion\",\"count\":20}]}";

                case "guesttrade":
                    return "{" +
                        "\"guesttrade\":[" +
                        "{\"byType\":\"Armour\",\"dura\":8000,\"maxdura\":10000}," +
                        "{\"byType\":\"Ring\"},{\"byType\":\"Gem\",\"count\":3}]}";

                case "storage":
                    return "{" +
                        "\"storagegold\":12500000," +
                        "\"storage\":[" +
                        "{\"byType\":\"Weapon\",\"dura\":6000,\"maxdura\":9000}," +
                        "{\"byType\":\"Weapon\",\"pick\":1,\"dura\":8000,\"maxdura\":10000}," +
                        "{\"byType\":\"Armour\",\"dura\":7000,\"maxdura\":11000}," +
                        "{\"byType\":\"Helmet\"},{\"byType\":\"Necklace\"},{\"byType\":\"Ring\"}," +
                        "{\"byType\":\"Ore\",\"count\":20},{\"byType\":\"Gem\",\"count\":5}," +
                        "{\"byType\":\"Potion\",\"count\":18},{\"byType\":\"Belt\"},{\"byType\":\"Boots\"}," +
                        "{\"byType\":\"Book\"},{\"byType\":\"Stone\",\"slot\":16}]}";

                case "questlog":
                case "questdiary":
                    return "{" +
                        "\"quests\":[" +
                        "{\"name\":\"沃玛教主的威胁\",\"group\":\"主线\",\"level\":30,\"exp\":80000,\"gold\":50000,\"task\":\"击杀沃玛护卫 7 / 10\",\"desc\":\"比奇城主委托你前往沃玛寺庙，清剿沃玛护卫并带回沃玛号角。\",\"ret\":\"接取/交付 NPC：比奇城主 (332, 268)\",\"rewards\":[{\"byType\":\"Weapon\"},{\"byType\":\"Ring\"},{\"byType\":\"Potion\",\"count\":10}]}," +
                        "{\"name\":\"收集黑铁矿石\",\"group\":\"支线\",\"level\":22,\"exp\":25000,\"gold\":15000,\"completed\":true,\"task\":\"黑铁矿石 5 / 5\",\"desc\":\"铁匠铺需要纯度优良的黑铁矿石锻造新武器。\",\"rewards\":[{\"byType\":\"Ore\",\"count\":5}]}," +
                        "{\"name\":\"比奇城防巡逻\",\"group\":\"日常\",\"level\":15,\"exp\":12000,\"gold\":8000,\"task\":\"巡逻哨塔 2 / 3\"}," +
                        "{\"name\":\"毒蛇山谷清剿\",\"group\":\"悬赏\",\"level\":26,\"exp\":40000,\"gold\":20000,\"task\":\"击杀红蛇 0 / 15\"}]}";

                case "maillist":
                    return "{" +
                        "\"mails\":[" +
                        "{\"sender\":\"寄售拍卖行\",\"message\":\"尊敬的战神无双：您寄售的物品「裁决之杖」已被拍下，扣除手续费后实得货款 237,500 金币及赠品包裹已附在下方。\",\"gold\":237500,\"opened\":false,\"minsago\":10,\"items\":[{\"byType\":\"Gem\"},{\"byType\":\"Potion\",\"count\":15}]}," +
                        "{\"sender\":\"沙巴克城主\",\"message\":\"今晚 20:00 攻城战补给包裹已发放，请提前查收药水。\",\"gold\":50000,\"opened\":false,\"minsago\":120,\"items\":[{\"byType\":\"Potion\",\"count\":20}]}," +
                        "{\"sender\":\"铁血狂刀\",\"message\":\"黑铁矿石已寄出，请查收！\",\"gold\":0,\"opened\":true,\"collected\":true,\"minsago\":1440}]}";

                case "guildstorage":
                    return "{\"guildstorage\":[{\"byType\":\"Weapon\"},{\"byType\":\"Armour\"},{\"byType\":\"Potion\",\"count\":9}]}";

                case "inspect":
                    return "{" +
                        "\"labels\":{\"NameLabel\":\"演示·对手\",\"LevelLabel\":\"42\",\"ClassLabel\":\"道士\"}," +
                        "\"inspect\":[" +
                        "{\"byType\":\"Weapon\",\"dura\":7000,\"maxdura\":9000}," +
                        "{\"byType\":\"Armour\",\"dura\":8000,\"maxdura\":10000}," +
                        "{\"byType\":\"Helmet\"},{\"byType\":\"Necklace\"}," +
                        "{\"byType\":\"Bracelet\",\"slot\":5},{\"byType\":\"Bracelet\",\"slot\":6}," +
                        "{\"byType\":\"Ring\",\"slot\":7},{\"byType\":\"Ring\",\"slot\":8}]}";

                case "npcdialog":
                    return "{\"npctext\":\"欢迎来到比奇省武器店。\\n这里出售各类兵刃和护甲，也可以修理装备。\\n\\n<购买/@@buy> <出售/@@sell> <修理/@@repair>\\n<离开/@@exit>\"}";

                case "npcgoods":
                case "npcsubgoods":
                case "npccraftgoods":
                    return "{" +
                        "\"user\":{\"gold\":1234567}," +
                        "\"goods\":[" +
                        "{\"byType\":\"Potion\",\"count\":1,\"dura\":100,\"maxdura\":100}," +
                        "{\"byType\":\"Potion\",\"pick\":1,\"count\":1,\"dura\":100,\"maxdura\":100}," +
                        "{\"byType\":\"Potion\",\"pick\":2,\"count\":1,\"dura\":100,\"maxdura\":100}," +
                        "{\"byType\":\"Scroll\",\"count\":1}," +
                        "{\"byType\":\"Weapon\",\"count\":1,\"dura\":9000,\"maxdura\":10000}," +
                        "{\"byType\":\"Weapon\",\"pick\":1,\"count\":1,\"dura\":9000,\"maxdura\":10000}," +
                        "{\"byType\":\"Armour\",\"count\":1,\"dura\":9000,\"maxdura\":12000}," +
                        "{\"byType\":\"Helmet\",\"count\":1},{\"byType\":\"Belt\",\"count\":1}]}";

                case "refine":
                    return "{\"refine\":[{\"byType\":\"Ore\",\"count\":2,\"slot\":0},{\"byType\":\"Ore\",\"pick\":1,\"count\":2,\"slot\":1},{\"byType\":\"Weapon\",\"dura\":8000,\"maxdura\":10000,\"slot\":2}]}";

                case "craft":
                    return "{\"craft\":[{\"byType\":\"Ore\",\"count\":3},{\"byType\":\"Meat\",\"count\":2},{\"byType\":\"Gem\"}]}";

                case "mailparcel":
                    return "{\"mailparcel\":[{\"byType\":\"Weapon\"},{\"byType\":\"Potion\",\"count\":5}]}";

                case "socket":
                    return "{\"selecteditem\":[{\"byType\":\"Weapon\",\"dura\":8000,\"maxdura\":10000}]}";

                default:
                    return null;
            }
        }
    }
}
