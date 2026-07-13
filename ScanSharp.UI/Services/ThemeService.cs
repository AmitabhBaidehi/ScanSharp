using System;
using System.Linq;
using System.Windows;

namespace ScanSharp.UI.Services
{
    public enum AppTheme { Light, Dark }

    public class ThemeService
    {
        private static ThemeService _instance;
        public static ThemeService Instance => _instance ?? (_instance = new ThemeService());

        public AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

        public void SetTheme(AppTheme theme)
        {
            var app = Application.Current;
            var themeUri = theme == AppTheme.Light 
                ? new Uri("Themes/LightTheme.xaml", UriKind.Relative)
                : new Uri("Themes/DarkTheme.xaml", UriKind.Relative);

            var oldTheme = app.Resources.MergedDictionaries.FirstOrDefault(d => d.Source != null && (d.Source.OriginalString.Contains("LightTheme") || d.Source.OriginalString.Contains("DarkTheme")));

            if (oldTheme != null)
            {
                app.Resources.MergedDictionaries.Remove(oldTheme);
            }

            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = themeUri });
            CurrentTheme = theme;
        }

        public void ToggleTheme()
        {
            SetTheme(CurrentTheme == AppTheme.Light ? AppTheme.Dark : AppTheme.Light);
        }
    }
}
