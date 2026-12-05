namespace MementoMori.Maui
{
    public partial class App : Application
    {
        internal const string ThemeModePreferenceKey = "mementomori.theme_mode";

        public App()
        {
            InitializeComponent();
        }

        internal static string ReadSavedThemeMode()
        {
            try
            {
                var mode = Preferences.Default.Get(ThemeModePreferenceKey, "system");
                return mode is "light" or "dark" ? mode : "system";
            }
            catch (Exception)
            {
                return "system";
            }
        }

        internal static void PersistThemeMode(string? mode)
        {
            try
            {
                var normalized = mode is "light" or "dark" ? mode : "system";
                Preferences.Default.Set(ThemeModePreferenceKey, normalized);
            }
            catch (Exception)
            {
                // Ignore preference write failures on restricted storage.
            }
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new MainPage());
        }
    }
}
