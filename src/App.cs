using System;

namespace SnapAppWindows
{
    /// <summary>What sets this app apart from SnapApp's others for Windows. They share the code in shared/.</summary>
    internal static class App
    {
        /// <summary>Its name, which its folder in %LOCALAPPDATA% has too.</summary>
        public const string Name = "SnapApp Translate";
        /// <summary>How it names itself to snapapp.im, with its version.</summary>
        public const string Agent = "SnapAppTranslate";
        /// <summary>Where its newest version stands, and what that installer's name begins with.</summary>
        public const string Feed = "https://snapapp.im/download/translate-windows.json", Setup = "SnapApp-Translate-Setup-";
        /// <summary>What a release's signature begins with, so that no other app's installer passes as this one's.</summary>
        public const string Seal = "translate-windows\n";
        /// <summary>The address its pages have inside the app, which exists nowhere else.</summary>
        public const string Origin = "https://translate.snapapp.example";
        /// <summary>What only the tests set.</summary>
        public static string Setting(string name) => Environment.GetEnvironmentVariable("SNAPAPP_TRANSLATE_" + name);
    }
}
