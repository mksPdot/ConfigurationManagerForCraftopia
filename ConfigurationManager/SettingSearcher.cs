using System;
using BepInEx;
using BepInEx.Configuration;
using ConfigurationManager.Utilities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace ConfigurationManager
{
    internal static class SettingSearcher
    {
        private static readonly ICollection<string> _updateMethodNames = new[]
        {
            "Update",
            "FixedUpdate",
            "LateUpdate",
            "OnGUI"
        };

        public static void CollectSettings(out IEnumerable<SettingEntryBase> results, out List<string> modsWithoutSettings, bool showDebug)
        {
            modsWithoutSettings = new List<string>();

            try
            {
                results = GetBepInExCoreConfig();
            }
            catch (Exception ex)
            {
                results = Enumerable.Empty<SettingEntryBase>();
                ConfigurationManager.Logger.LogError(ex);
            }

            foreach (var plugin in Utils.FindPlugins())
            {
                try
                {
                    var detected = CollectPluginSettings(plugin, showDebug);

                    if (detected.Count > 0)
                        results = results.Concat(detected);
                    else
                        modsWithoutSettings.Add(plugin.Info.Metadata.Name);
                }
                catch (Exception ex)
                {
                    // One broken plugin must not hide the settings of the others
                    ConfigurationManager.Logger.LogError($"Failed to collect settings of {plugin.GetType().FullName} - {ex}");
                }
            }
        }

        private static List<SettingEntryBase> CollectPluginSettings(BaseUnityPlugin plugin, bool showDebug)
        {
            var type = plugin.GetType();
            var detected = new List<SettingEntryBase>();

            if (type.GetCustomAttributes(typeof(BrowsableAttribute), false).Cast<BrowsableAttribute>().Any(x => !x.Browsable))
                return detected;

            detected.AddRange(GetPluginConfig(plugin).Where(x => x.Browsable != false).Cast<SettingEntryBase>());

            // Allow to enable/disable plugin if it uses any update methods ------
            if (showDebug && type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(x => _updateMethodNames.Contains(x.Name)))
            {
                detected.Add(new PropertySettingEntry(plugin, type.GetProperty("enabled"), plugin)
                {
                    DispName = "!Allow plugin to run on every frame",
                    Description = "Disabling this will disable some or all of the plugin's functionality.\nHooks and event-based functionality will not be disabled.\nThis setting will be lost after game restart.",
                    IsAdvanced = true
                });
            }

            return detected;
        }

        /// <summary>
        /// Get entries for all core BepInEx settings
        /// </summary>
        private static IEnumerable<SettingEntryBase> GetBepInExCoreConfig()
        {
            var coreConfigProp = typeof(ConfigFile).GetProperty("CoreConfig", BindingFlags.Static | BindingFlags.NonPublic);
            if (coreConfigProp == null) throw new ArgumentNullException(nameof(coreConfigProp));

            var coreConfig = (ConfigFile)coreConfigProp.GetValue(null, null);
            var bepinMeta = new BepInPlugin("BepInEx", "BepInEx", typeof(BepInEx.Bootstrap.Chainloader).Assembly.GetName().Version.ToString());
            
            return coreConfig.Select(x => x.Value)
                .Select(x => new ConfigSettingEntry(x, null) { IsAdvanced = true, PluginInfo = bepinMeta })
                .Cast<SettingEntryBase>();
        }

        /// <summary>
        /// Get entries for all settings of a plugin
        /// </summary>
        private static IEnumerable<ConfigSettingEntry> GetPluginConfig(BaseUnityPlugin plugin)
        {
            return plugin.Config.Select(x => new ConfigSettingEntry(x.Value, plugin));
        }
    }
}