using System;
using System.Collections.Generic;
using System.Linq;

namespace Client.Resolution
{
    // Cross-platform replacement for the Win32 EnumDisplaySettings probe: the
    // client runs windowed at fixed sizes, so every supported enum entry is a
    // valid choice regardless of the host display.
    internal static class DisplayResolutions
    {
        internal static List<eSupportedResolution> DisplaySupportedResolutions = new List<eSupportedResolution>();

        internal static bool GetDisplayResolutions()
        {
            try
            {
                DisplaySupportedResolutions.Clear();

                foreach (string name in Enum.GetNames(typeof(eSupportedResolution)))
                {
                    if (Enum.TryParse(name, true, out eSupportedResolution resolution))
                        DisplaySupportedResolutions.Add(resolution);
                }

                return DisplaySupportedResolutions.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsSupported(int resolution)
        {
            return IsSupported(resolution.ToString());
        }

        internal static bool IsSupported(string resolution)
        {
            if (!Enum.TryParse(resolution, true, out eSupportedResolution res))
                return false;

            return Enum.IsDefined(typeof(eSupportedResolution), res);
        }
    }
}
