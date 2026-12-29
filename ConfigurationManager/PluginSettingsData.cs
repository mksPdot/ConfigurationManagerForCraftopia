using System.Collections.Generic;
using System.Linq;
using BepInEx;

namespace ConfigurationManager
{
    /// <summary>画面に出す MOD 1 つぶんの設定</summary>
    internal sealed class PluginSettingsData
    {
        public BepInPlugin Info;
        public List<PluginSettingsGroupData> Categories;
        public string Website;

        public string DisplayName => this.Info.Name.TrimStart('!');

        public int SettingCount => this.Categories.Sum(x => x.Settings.Count);

        public sealed class PluginSettingsGroupData
        {
            public string Name;
            public List<SettingEntryBase> Settings;
        }
    }
}
