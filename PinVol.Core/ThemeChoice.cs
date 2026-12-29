namespace PinVol.Core
{
    // The Theme setting (PinVolExtras.ini: Theme = Follow / Light / Dark)
    public static class ThemeChoice
    {
        public const string Name = "Theme";
        public static readonly string[] Names = { "Follow", "Light", "Dark" };

        public static string Parse(string value)
        {
            foreach (string n in Names)
                if (string.Equals(n, (value ?? "").Trim(), System.StringComparison.OrdinalIgnoreCase))
                    return n;
            return "Follow";
        }

        // appsUseLight: Windows' "apps use light theme" (true when it can't be read). High contrast wins: PinVol
        // then leaves Windows' own colors.
        public static bool Dark(string choice, bool appsUseLight, bool highContrast)
        {
            if (highContrast)
                return false;
            string c = Parse(choice);
            return c == "Dark" || (c == "Follow" && !appsUseLight);
        }
    }
}
