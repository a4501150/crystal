using System.Diagnostics;
using Client.Resolution;

namespace Client
{
    internal static class Program
    {
        public static CMain Form;

        public static bool Restart;

        private static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                foreach (var arg in args)
                {
                    if (arg.ToLower() == "-tc") Settings.UseTestConfig = true;
                }
            }

#if DEBUG
            Settings.UseTestConfig = true;
#endif

            try
            {
                Packet.IsServer = false;
                Settings.Load();

#if DEBUG
                Client.Debug.DebugServer.Start(8777);
#endif
                CheckResolutionSetting();

                using (Form = new CMain())
                    Form.Run();

                Settings.Save();

                if (Restart)
                {
                    // re-exec instead of the WinForms Application.Restart
                    string executable = Environment.ProcessPath ??
                        Process.GetCurrentProcess().MainModule?.FileName;
                    if (executable != null)
                        Process.Start(executable, Environment.CommandLine);
                }
            }
            catch (Exception ex)
            {
                CMain.SaveError(ex.ToString());
            }
        }

        public static void CheckResolutionSetting()
        {
            var parsedOK = DisplayResolutions.GetDisplayResolutions();
            if (!parsedOK)
            {
                MessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CouldNotGetDisplayResolutions), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GetDisplayResolutionIssue), MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(0);
            }

            if (!DisplayResolutions.IsSupported(Settings.Resolution))
            {
                MessageBox.Show(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ClientNotSupportSettingResolution), Settings.Resolution),
                    GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InvalidClientResolution),
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);

                Settings.Resolution = (int)eSupportedResolution.w1024h768;
                Settings.Save();
            }

            // classic Chinese art is authored for 800x600
            if (Settings.Resolution == (int)eSupportedResolution.w800h600)
            {
                Settings.ScreenWidth = 800;
                Settings.ScreenHeight = 600;
            }
        }
    }
}
