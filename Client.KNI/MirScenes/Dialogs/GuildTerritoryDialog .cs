using Client.MirControls;
using Client.MirGraphics;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using Client.MirSounds;
using Client.MirNetwork;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{

    public class GTRow : MirImageControl
    {
        public MirLabel Idx;
        public MirLabel GuildOwner;
        public string Owner1, Owner2;
        public MirLabel OwnerName;
        public MirLabel Status;
        public MirLabel Price;

        public GTRow()
        {
            Size = new Size(550, 17);

            Idx = new MirLabel
            {
                Location = new Point(15, 0),
                AutoSize = true,
                Parent = this,
                ForeColour = Color.White,
                NotControl = true,
                BackColour = Color.Transparent,
            };

            GuildOwner = new MirLabel
            {
                Location = new Point(45, 0),
                AutoSize = true,
                Parent = this,
                ForeColour = Color.White,
                NotControl = true,
                BackColour = Color.Transparent,
            };

            OwnerName = new MirLabel
            {
                Location = new Point(150, 0),
                AutoSize = true,
                Parent = this,
                ForeColour = Color.White,
                NotControl = true,
                BackColour = Color.Transparent,
            };

            Status = new MirLabel
            {
                Location = new Point(365, 0),
                AutoSize = true,
                Parent = this,
                ForeColour = Color.White,
                NotControl = true,
                BackColour = Color.Transparent,
            };

            Price = new MirLabel
            {
                Location = new Point(460, 0),
                AutoSize = true,
                Parent = this,
                ForeColour = Color.White,
                NotControl = true,
                BackColour = Color.Transparent,
            };
        }
    }

    public sealed class GuildTerritoryDialog : MirWindowFrame
    {

        public List<ClientGTMap> GTMapList = new List<ClientGTMap>();
        public List<GTRow> GTRowList = new List<GTRow>();
        public int Page = 0, Lenght = 0;
        public MirSkinButton BuyButton;

        public int selectedIndex = -1;
        public GuildTerritoryDialog()
        {
            const int w = 584, h = 286;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("行会领地列表", "Guild Territories");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 24), Size = new Size(c.Width - 8, c.Height - 28), NotControl = true };

            var prevButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 8, f.Y + 1), Size = new Size(68, 22), Text = "◀", Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PageBack) };
            prevButton.Click += (o, e) =>
            {
                if ((Page - 1) >= 0)
                {
                    Page--;
                    Network.Enqueue(new C.GuildTerritoryPage { Page = Page });
                    Reset();
                }
            };

            var nextButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 82, f.Y + 1), Size = new Size(68, 22), Text = "▶", Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PageForward) };
            nextButton.Click += (o, e) =>
            {
                if (((Page + 1) * 7) < Lenght)
                {
                    Page++;
                    Network.Enqueue(new C.GuildTerritoryPage { Page = Page });
                    Reset();
                }
            };

            var mailButton = new MirSkinButton { Parent = this, Location = new Point(w / 2 - 56, f.Y + 1), Size = new Size(106, 22), Text = UiKit.L("致信会长", "Mail Leader"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MailGuildLeader) };
            mailButton.Click += (o, e) =>
            {
                var GT = GTRowList.FirstOrDefault(x => x.Idx.Text == selectedIndex.ToString());
                if (GT == null || GT.OwnerName.Text == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.None)) return;
                GameScene.Scene.MailComposeLetterDialog.ComposeMail(GT.Owner1);
            };

            BuyButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.Right - 106, f.Y + 1), Size = new Size(98, 22), Text = UiKit.L("购买领地", "Purchase"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Purchase), Visible = false };
            BuyButton.Click += (o, e) =>
            {
                var GT = GTRowList.FirstOrDefault(x => x.Idx.Text == selectedIndex.ToString());
                if (GT == null || GT.OwnerName.Text == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.None)) return;
                if (GT.Status.Text != GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ForSale)) return;
                Network.Enqueue(new C.PurchaseGuildTerritory { Owner = GT.GuildOwner.Text });
            };

            var __gtnumberLabel = new MirLabel { Location = new Point(c.X + 12, c.Y + 4), AutoSize = true, Parent = this, ForeColour = UiKit.GoldTitleColour, OutLine = true, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), NotControl = true, BackColour = Color.Transparent, Text = "GT #" };
            var __gtguildLabel = new MirLabel { Location = new Point(c.X + 56, c.Y + 4), AutoSize = true, Parent = this, ForeColour = UiKit.GoldTitleColour, OutLine = true, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), NotControl = true, BackColour = Color.Transparent, Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.OwningGuild) };
            var __gtguildownersLabel = new MirLabel { Location = new Point(c.X + 206, c.Y + 4), AutoSize = true, Parent = this, ForeColour = UiKit.GoldTitleColour, OutLine = true, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), NotControl = true, BackColour = Color.Transparent, Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildLeaders) };
            var __gtstatusLabel = new MirLabel { Location = new Point(c.X + 370, c.Y + 4), AutoSize = true, Parent = this, ForeColour = UiKit.GoldTitleColour, OutLine = true, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), NotControl = true, BackColour = Color.Transparent, Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GTStatus) };
            var __gtpriceLabel = new MirLabel { Location = new Point(c.X + 468, c.Y + 4), AutoSize = true, Parent = this, ForeColour = UiKit.GoldTitleColour, OutLine = true, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), NotControl = true, BackColour = Color.Transparent, Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GTPrice) };
            _ = (__gtnumberLabel, __gtguildLabel, __gtguildownersLabel, __gtstatusLabel, __gtpriceLabel);

            for (int i = 0; i < 7; i++)
            {
                GTRow gt = new GTRow
                {
                    Parent = this,
                    Location = new Point(c.X + 8, c.Y + 30 + 22 * i),
                    Border = false,
                    BorderColour = UiKit.GoldValueColour,
                };
                gt.Idx.Text = (i + 1).ToString();
                gt.GuildOwner.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.None);
                gt.OwnerName.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.None);
                gt.Status.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Available);
                gt.Price.Text = "10,000,000";

                gt.Click += (e, o) =>
                {
                    var obj = ((GTRow)e);

                    Reset();

                    if (obj.GuildOwner.Text != string.Empty)
                    {
                        int.TryParse(obj.Idx.Text, out selectedIndex);
                        obj.Border = true;
                        BuyButton.Visible = obj.Status.Text == GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ForSale);
                    }

                };

                GTRowList.Add(gt);
            }
        }

        public void Reset()
        {
            foreach (var r in GameScene.Scene.GuildTerritoryDialog.GTRowList)
            {
                r.Border = false;
            }
            selectedIndex = -1;
        }

        public override void Show()
        {
            Visible = true;
        }

        public override void Hide()
        {
            Visible = false;
        }

        public void UpdateInterface()
        {
            for (int i = 0; i < GTRowList.Count; i++)
            {
                if (GTMapList.Count > i)
                {
                    var gtMap = GTMapList[i];
                    var gtRow = GTRowList[i];

                    gtRow.Idx.Text = ((i + 1) + Page * 7).ToString();
                    gtRow.GuildOwner.Text = gtMap.Owner;
                    gtRow.Owner1 = gtMap.Leader;
                    gtRow.Owner2 = gtMap.Leader2;
                    gtRow.OwnerName.Text = gtMap.Leader;
                    if (gtMap.Leader2 != string.Empty)
                        gtRow.OwnerName.Text += GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AndPlaceholder), gtMap.Leader2);

                    if (gtMap.Owner != GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.None))
                        if (gtMap.begin > 0)
                            gtRow.Status.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SalePending);
                    else
                        gtRow.Status.Text = gtMap.price > 0 ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ForSale) : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Unavailable);
                    else
                        gtRow.Status.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Available);

                    gtRow.Price.Text = gtMap.price.ToString("###,###,##0");
                }
                else
                {
                    var gtRow = GTRowList[i];

                    gtRow.Idx.Text = string.Empty;
                    gtRow.GuildOwner.Text = string.Empty;
                    gtRow.OwnerName.Text = string.Empty;
                    gtRow.Status.Text = string.Empty;
                    gtRow.Price.Text = string.Empty;
                }

            }
        }
    }
}
