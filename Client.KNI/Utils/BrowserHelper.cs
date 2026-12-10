using System.Diagnostics;

namespace Client.Utils
{
    // Opens URLs with the OS default browser, cross-platform.
    public class BrowserHelper
    {
        public static void OpenDefaultBrowser(string url)
        {
            try
            {
                if (OperatingSystem.IsMacOS())
                    Process.Start("open", url);
                else if (OperatingSystem.IsWindows())
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                else
                    Process.Start("xdg-open", url);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
    }
}
