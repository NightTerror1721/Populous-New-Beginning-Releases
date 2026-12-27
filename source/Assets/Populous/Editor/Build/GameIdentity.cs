using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Populous.Editor.Build
{
    /// <summary>
    /// Who a build says it is by (plan F18.5.7): company, id, icon and splash screen, and the Unity account it belongs to. The product's name is the
    /// project's in both flavours. The company also names the player's data folder: a new one must be added to <c>OldDataFolder</c>.
    /// </summary>
    [Serializable]
    internal sealed class GameIdentity
    {
        /// <summary>Folder of the game's icon (the volcano), one picture for each size; both flavours have it. The default icon is the project's.</summary>
        public const string IconFolder = "Assets/Populous/Art/ShareableIcon/";

        /// <summary>Krampus's logo, for dark backgrounds.</summary>
        public const string LogoFile = "Assets/Populous/Art/KramGames/kram-games-stacked_dark_1024.png";

        private const float LogoSeconds = 2f; // the least Unity allows

        private const string PlayerFile = "ProjectSettings/ProjectSettings.asset";
        private const string ServicesFile = "ProjectSettings/UnityConnectSettings.asset";

        /// <summary>The company.</summary>
        public string Company;

        /// <summary>The application's id.</summary>
        public string Id;

        /// <summary>Paths of the icons, one for each size Unity asks for; "" for none.</summary>
        public string[] Icons;

        /// <summary>The logos of the splash screen, above Unity's.</summary>
        public Logo[] Logos = Array.Empty<Logo>();

        /// <summary>What is behind them.</summary>
        public Color Background;

        /// <summary>The project's id in Unity's services.</summary>
        public string CloudProject = string.Empty;

        /// <summary>The Unity account's organization.</summary>
        public string Organization = string.Empty;

        /// <summary>True when the engine sends diagnostics to Unity.</summary>
        public bool Diagnostics;

        /// <summary>The shareable build's: ours, and neither Bullfrog's nor EA's; no Unity account and nothing sent.</summary>
        public static GameIdentity Shareable()
        {
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
            return new GameIdentity
            {
                Company = "Kram Games",
                Id = "com.kramgames.populousnewbeginning",
                Icons = Array.ConvertAll(sizes, size => IconFolder + "icon-" + size + ".png"),
                Logos = new[] { new Logo { Path = LogoFile, Seconds = LogoSeconds } },
                Background = new Color32(0x17, 0x13, 0x1A, 0xFF),
            };
        }

        /// <summary>The project's, as it is now.</summary>
        public static GameIdentity Read() => new GameIdentity
        {
            Company = PlayerSettings.companyName,
            Id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone),
            Icons = PathsOf(NamedBuildTarget.Standalone),
            Logos = Array.ConvertAll(PlayerSettings.SplashScreen.logos, logo => new Logo
            {
                Path = logo.logo != null ? AssetDatabase.GetAssetPath(logo.logo) : string.Empty,
                Seconds = logo.duration,
            }),
            Background = PlayerSettings.SplashScreen.backgroundColor,
            CloudProject = Property(PlayerFile, "cloudProjectId").stringValue,
            Organization = Property(PlayerFile, "organizationId").stringValue,
            Diagnostics = Property(ServicesFile, "InsightsSettings.m_EngineDiagnosticsEnabled").boolValue,
        };

        /// <summary>Makes it the project's, in memory: Unity writes the files when it builds or saves the project.</summary>
        public void Apply()
        {
            PlayerSettings.companyName = Company;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, Id);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, Load(Icons), IconKind.Any);
            PlayerSettings.SplashScreen.logos = Array.ConvertAll(Logos, logo => PlayerSettings.SplashScreenLogo.Create(
                logo.Seconds, logo.Path.Length > 0 ? AssetDatabase.LoadAssetAtPath<Sprite>(logo.Path) : null));
            PlayerSettings.SplashScreen.backgroundColor = Background;
            Set(PlayerFile, "cloudProjectId", property => property.stringValue = CloudProject);
            Set(PlayerFile, "organizationId", property => property.stringValue = Organization);
            Set(ServicesFile, "InsightsSettings.m_EngineDiagnosticsEnabled", property => property.boolValue = Diagnostics);
        }

        private static void Set(string file, string name, Action<SerializedProperty> set)
        {
            SerializedProperty property = Property(file, name);
            set(property);
            property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        // Unity has no public way to these.
        private static SerializedProperty Property(string file, string name)
        {
            Object[] settings = AssetDatabase.LoadAllAssetsAtPath(file);
            return (settings.Length > 0 ? new SerializedObject(settings[0]).FindProperty(name) : null)
                ?? throw new InvalidOperationException(file + " has no " + name);
        }

        private static string[] PathsOf(NamedBuildTarget target) => Array.ConvertAll(PlayerSettings.GetIcons(target, IconKind.Any),
            icon => icon != null ? AssetDatabase.GetAssetPath(icon) : string.Empty);

        private static Texture2D[] Load(string[] paths) => Array.ConvertAll(paths,
            path => path.Length > 0 ? AssetDatabase.LoadAssetAtPath<Texture2D>(path) : null);

        /// <summary>One logo of the splash screen.</summary>
        [Serializable]
        internal struct Logo
        {
            /// <summary>Path of its sprite.</summary>
            public string Path;

            /// <summary>How long it shows.</summary>
            public float Seconds;
        }
    }
}
