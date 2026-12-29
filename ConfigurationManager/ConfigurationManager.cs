// Made by MarC0 / ManlyMarco
// Copyright 2018 GNU General Public License v3.0
// Modified for Craftopia by mksPdot

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using ConfigurationManager.UI;
using ConfigurationManager.Utilities;
using HarmonyLib;
using OcModUi;
using UnityEngine;

namespace ConfigurationManager
{
    /// <summary>
    /// An easy way to let user configure how a plugin behaves without the need to make your own GUI. The user can change any of the settings you expose, even keyboard shortcuts.
    /// https://github.com/ManlyMarco/BepInEx.ConfigurationManager
    /// </summary>
    [BepInPlugin(GUID, "Configuration Manager", Version)]
    [Browsable(false)]
    public class ConfigurationManager : BaseUnityPlugin
    {
        /// <summary>
        /// GUID of this plugin
        /// </summary>
        public const string GUID = "com.bepis.bepinex.configurationmanager";

        /// <summary>
        /// Version constant
        /// </summary>
        public const string Version = "17.0";

        private const string ShortcutsCategoryName = "Keyboard shortcuts";

        internal static new ManualLogSource Logger;

        /// <summary>Types that have their own editor and cannot be replaced</summary>
        private static readonly HashSet<Type> _builtInTypes = new HashSet<Type>
        {
            typeof(bool), typeof(KeyboardShortcut), typeof(Color),
            typeof(Vector2), typeof(Vector3), typeof(Vector4), typeof(Quaternion),
        };

        internal static Dictionary<Type, Action<SettingEntryBase>> CustomDrawers { get; } = new Dictionary<Type, Action<SettingEntryBase>>();

        /// <summary>
        /// Event fired every time the manager window is shown or hidden.
        /// </summary>
        public event EventHandler<ValueChangedEventArgs<bool>> DisplayingWindowChanged;

        /// <summary>
        /// Disable the hotkey check used by config manager. If enabled you have to set <see cref="DisplayingWindow"/> to show the manager.
        /// </summary>
        public bool OverrideHotkey;

        private readonly ConfigEntry<bool> _showAdvanced;
        private readonly ConfigEntry<bool> _showKeybinds;
        private readonly ConfigEntry<bool> _showSettings;
        private readonly ConfigEntry<KeyboardShortcut> _keybind;
        private readonly ConfigEntry<KeyboardShortcut> _closeKeybind;
        private readonly ConfigEntry<bool> _hideSingleSection;
        private readonly ConfigEntry<Vector2> _windowSize;

        private readonly SettingsWindow _window;

        private List<SettingEntryBase> _allSettings = new List<SettingEntryBase>();
        private string _searchString = string.Empty;
        private bool _displayingWindow;
        private bool _showDebug;

        /// <inheritdoc />
        public ConfigurationManager()
        {
            Logger = base.Logger;

            _showAdvanced = Config.Bind("Filtering", "Show advanced", false);
            _showKeybinds = Config.Bind("Filtering", "Show keybinds", true);
            _showSettings = Config.Bind("Filtering", "Show settings", true);
            _keybind = Config.Bind("General", "Show config manager", new KeyboardShortcut(KeyCode.F1),
                new ConfigDescription("The shortcut used to toggle the config manager window on and off.\n" +
                                      "The key can be overridden by a game-specific plugin if necessary, in that case this setting is ignored."));
            _closeKeybind = Config.Bind("General", "Close config manager", new KeyboardShortcut(KeyCode.Escape), new ConfigDescription("Close key"));
            _hideSingleSection = Config.Bind("General", "Hide single sections", false, new ConfigDescription("Show section title for plugins with only one section"));
            _windowSize = Config.Bind("General", "Window size", Vector2.zero, new ConfigDescription("Last size of the window. Set to 0 to use the default size."));

            _window = new SettingsWindow(this);
        }

        #region State shared with the window

        internal List<PluginSettingsData> FilteredSettings { get; private set; } = new List<PluginSettingsData>();

        internal string ModsWithoutSettings { get; private set; } = string.Empty;

        internal bool HideSingleSection => _hideSingleSection.Value;

        internal Vector2 WindowSize
        {
            get => _windowSize.Value;
            set => _windowSize.Value = value;
        }

        internal bool ShowSettings
        {
            get => _showSettings.Value;
            set { _showSettings.Value = value; BuildFilteredSettingList(); }
        }

        internal bool ShowKeybinds
        {
            get => _showKeybinds.Value;
            set { _showKeybinds.Value = value; BuildFilteredSettingList(); }
        }

        internal bool ShowAdvanced
        {
            get => _showAdvanced.Value;
            set { _showAdvanced.Value = value; BuildFilteredSettingList(); }
        }

        internal bool ShowDebug
        {
            get => _showDebug;
            set { _showDebug = value; BuildSettingList(); }
        }

        internal void OnWindowOpenChanged(bool open)
        {
            _displayingWindow = open;
            DisplayingWindowChanged?.Invoke(this, new ValueChangedEventArgs<bool>(open));
        }

        internal void OpenLog()
        {
            try { Utils.OpenLog(); }
            catch (SystemException ex) { Logger.Log(LogLevel.Message | LogLevel.Error, ex.Message); }
        }

        #endregion

        /// <summary>
        /// Is the config manager main window displayed on screen
        /// </summary>
        public bool DisplayingWindow
        {
            get => _displayingWindow;
            set
            {
                if (_displayingWindow == value)
                    return;

                try
                {
                    if (value)
                        BuildSettingList();

                    _window.SetOpen(value);
                }
                catch (Exception ex)
                {
                    _displayingWindow = false;
                    Logger.LogError("Failed to show or hide the settings window - " + ex);
                }
            }
        }

        /// <summary>
        /// Register a custom setting drawer for a given type. The action is ran in OnGui in a single setting slot.
        /// Do not use any Begin / End layout methods, and avoid raising height from standard.
        /// </summary>
        public static void RegisterCustomSettingDrawer(Type settingType, Action<SettingEntryBase> onGuiDrawer)
        {
            if (settingType == null)
                throw new ArgumentNullException(nameof(settingType));
            if (onGuiDrawer == null)
                throw new ArgumentNullException(nameof(onGuiDrawer));

            if (_builtInTypes.Contains(settingType) || CustomDrawers.ContainsKey(settingType))
                Logger.LogWarning("Tried to add a setting drawer for type " + settingType.FullName + " while one already exists.");
            else
                CustomDrawers[settingType] = onGuiDrawer;
        }

        /// <summary>
        /// Rebuild the setting list. Use to update the config manager window if config settings were removed or added while it was open.
        /// </summary>
        public void BuildSettingList()
        {
            SettingSearcher.CollectSettings(out var results, out var modsWithoutSettings, _showDebug);

            ModsWithoutSettings = string.Join(", ", modsWithoutSettings.Select(x => x.TrimStart('!')).OrderBy(x => x).ToArray());
            _allSettings = results.ToList();

            BuildFilteredSettingList();
        }

        private void BuildFilteredSettingList()
        {
            IEnumerable<SettingEntryBase> results = _allSettings;

            var searchStrings = SearchString.Split(new[] { ' ', '\u3000' }, StringSplitOptions.RemoveEmptyEntries);

            if (searchStrings.Length > 0)
            {
                results = results.Where(x => ContainsSearchString(x, searchStrings));
            }
            else
            {
                if (!_showAdvanced.Value)
                    results = results.Where(x => x.IsAdvanced != true);
                if (!_showKeybinds.Value)
                    results = results.Where(x => !IsKeyboardShortcut(x));
                if (!_showSettings.Value)
                    results = results.Where(x => x.IsAdvanced == true || IsKeyboardShortcut(x));
            }

            FilteredSettings = results
                .GroupBy(x => x.PluginInfo)
                .Select(pluginSettings => new PluginSettingsData
                {
                    Info = pluginSettings.Key,
                    // Categories stay in the order in which the plugin registered them
                    Categories = pluginSettings
                        .GroupBy(x => x.Category)
                        .OrderBy(x => string.Equals(x.Key, ShortcutsCategoryName, StringComparison.Ordinal))
                        .Select(x => new PluginSettingsData.PluginSettingsGroupData
                        {
                            Name = x.Key,
                            Settings = x.OrderByDescending(set => set.Order).ThenBy(set => set.DispName).ToList()
                        })
                        .ToList(),
                    Website = Utils.GetWebsite(pluginSettings.First().PluginInstance)
                })
                .OrderBy(x => x.DisplayName)
                .ToList();

            _window.RefreshAll();
        }

        private static bool IsKeyboardShortcut(SettingEntryBase x)
        {
            return x.SettingType == typeof(KeyboardShortcut);
        }

        private static bool ContainsSearchString(SettingEntryBase setting, string[] searchStrings)
        {
            object value = null;
            try { value = setting.Get(); }
            catch (Exception ex) { Logger.LogWarning($"Failed to read setting {setting.DispName} - {ex.Message}"); }

            var combinedSearchTarget = setting.PluginInfo.Name + "\n" +
                                       setting.PluginInfo.GUID + "\n" +
                                       setting.DispName + "\n" +
                                       setting.Category + "\n" +
                                       setting.Description + "\n" +
                                       setting.DefaultValue + "\n" +
                                       value;

            return searchStrings.All(s => combinedSearchTarget.IndexOf(s, StringComparison.InvariantCultureIgnoreCase) >= 0);
        }

        /// <summary>
        /// String currently entered into the search box
        /// </summary>
        public string SearchString
        {
            get => _searchString;
            internal set
            {
                value = value ?? string.Empty;

                if (_searchString == value)
                    return;

                _searchString = value;

                BuildFilteredSettingList();
            }
        }

        private void Awake()
        {
            UiLog.InfoSink = message => Logger.LogDebug(message);
            UiLog.WarnSink = message => Logger.LogWarning(message);
            UiLog.ExceptionSink = ex => Logger.LogError(ex);

            // Only stops the hotbar from reacting while typing, so the window has to keep working without it
            try { new Harmony(GUID).PatchAll(typeof(ConfigurationManager).Assembly); }
            catch (Exception ex) { Logger.LogWarning("Hotbar keys cannot be blocked while the window is open - " + ex.Message); }
        }

        private void Start()
        {
            // Check if user has permissions to write config files to disk
            try { Config.Save(); }
            catch (IOException ex) { Logger.Log(LogLevel.Message | LogLevel.Warning, "WARNING: Failed to write to config directory, expect issues!\nError message:" + ex.Message); }
            catch (UnauthorizedAccessException ex) { Logger.Log(LogLevel.Message | LogLevel.Warning, "WARNING: Permission denied to write to config directory, expect issues!\nError message:" + ex.Message); }
        }

        private void Update()
        {
            // The key that ends the capture must not open or close the window as well
            var capturing = _window.Capture.Active;

            _window.Tick();

            if (OverrideHotkey || capturing)
                return;

            if (IsPressed(_keybind.Value))
                DisplayingWindow = !DisplayingWindow;
            else if (DisplayingWindow && IsPressed(_closeKeybind.Value) && !_window.ClosePopup())
                DisplayingWindow = false;
        }

        private void LateUpdate()
        {
            _window.LateTick();
        }

        private void OnDestroy()
        {
            _window.Destroy();
        }

        private bool IsPressed(KeyboardShortcut shortcut)
        {
            // Keys below 256 are characters, Enter and Escape, which belong to the text box while typing
            return shortcut.IsDown() && !(_window.IsTyping && (int)shortcut.MainKey < 256);
        }
    }
}
