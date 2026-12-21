using System.Globalization;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// Qi in icons (Chan, 2026-12-21): the sheets write every Qi amount in icons, to one decimal place (a hit earns 0.2, 铁砂掌
    /// with Qi costs 3), and the screen shows one bead per icon. Inside, the core counts tenths of an icon, so Qi stays a whole
    /// number: one tenth is one of the old Qi points.
    /// </summary>
    public static class QiIcons
    {
        /// <summary>Tenths of an icon in one icon.</summary>
        public const int Tenths = 10;

        /// <summary>
        /// Reads <paramref name="raw"/> (icons, 0 or more, at most one decimal place: "3", "0.2", "1.5") as tenths of an icon.
        /// </summary>
        public static bool TryParse(string raw, out int tenths)
        {
            tenths = 0;
            if (string.IsNullOrEmpty(raw)) return false;
            int dot = raw.IndexOf('.');
            string whole = dot < 0 ? raw : raw.Substring(0, dot);
            string part = dot < 0 ? string.Empty : raw.Substring(dot + 1);
            if (whole.Length == 0 || whole.Length > 6 || !Digits(whole)) return false;
            if (dot >= 0 && (part.Length != 1 || !Digits(part))) return false;
            tenths = int.Parse(whole, NumberStyles.None, CultureInfo.InvariantCulture) * Tenths
                + (part.Length == 0 ? 0 : part[0] - '0');
            return true;
        }

        /// <summary>The words a sheet error uses for what <see cref="TryParse"/> takes.</summary>
        public const string Expected = "a number of Qi icons, 0 or more, to one decimal place (such as 3 or 0.2)";

        /// <summary><paramref name="tenths"/> written as icons: "3", "0.2", "1.5".</summary>
        public static string Format(int tenths)
        {
            string sign = tenths < 0 ? "-" : string.Empty;
            int t = tenths < 0 ? -tenths : tenths;
            return t % Tenths == 0
                ? sign + (t / Tenths).ToString(CultureInfo.InvariantCulture)
                : sign + (t / Tenths).ToString(CultureInfo.InvariantCulture) + "." + (t % Tenths).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The full icons in <paramref name="tenths"/>, in tenths: what "all your Qi" spends (the charging icon stays).</summary>
        public static int FullPart(int tenths) => tenths <= 0 ? 0 : tenths / Tenths * Tenths;

        private static bool Digits(string s)
        {
            foreach (char c in s)
                if (c < '0' || c > '9') return false;
            return true;
        }
    }
}
