using System;
using System.Globalization;
using System.Threading;

namespace OnTopReplica {

    /// <summary>
    /// Switches the interface language at runtime: open windows listen to <see cref="LanguageChanged"/>
    /// and re-apply their strings, so no restart is needed.
    /// </summary>
    static class Localization {

        /// <summary>Raised on the UI thread after the interface language changed.</summary>
        public static event EventHandler LanguageChanged;

        /// <summary>Sets the interface language without notifying open windows (startup).</summary>
        public static void Initialize(CultureInfo culture) {
            SetCulture(culture);
        }

        /// <summary>Switches the interface language and lets open windows re-apply their strings.</summary>
        public static void Apply(CultureInfo culture) {
            if (Equals(Thread.CurrentThread.CurrentUICulture, culture ?? CultureInfo.InvariantCulture))
                return;

            SetCulture(culture);
            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }

        static void SetCulture(CultureInfo culture) {
            culture = culture ?? CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            Strings.Culture = null;
        }

    }

}
