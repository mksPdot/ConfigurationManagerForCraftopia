using OcModUi;

namespace ConfigurationManager.UI
{
    /// <summary>設定画面の文言。ゲームの言語に合わせて切り替わる</summary>
    internal static class UiText
    {
        public static string Title => GameLanguage.Pick("Mod Settings", "MOD 設定", "MOD 设置");

        public static string Search => GameLanguage.Pick("Search settings...", "設定を検索…", "搜索设置…");

        public static string FilterSettings => GameLanguage.Pick("Settings", "設定", "设置");

        public static string FilterKeybinds => GameLanguage.Pick("Hotkeys", "キー", "按键");

        public static string FilterAdvanced => GameLanguage.Pick("Advanced", "詳細", "高级");

        public static string FilterDebug => GameLanguage.Pick("Debug", "デバッグ", "调试");

        public static string Reset => GameLanguage.Pick("Reset", "初期値", "重置");

        public static string Clear => GameLanguage.Pick("Clear", "解除", "清除");

        public static string OpenLog => GameLanguage.Pick("Open log", "ログを開く", "打开日志");

        public static string OpenWebsite => GameLanguage.Pick("Website", "サイト", "网站");

        public static string AutoSaved => GameLanguage.Pick("Changes are saved immediately", "変更はすぐに保存されます", "更改会立即保存");

        public static string PressKey => GameLanguage.Pick("Press a key (click to cancel)", "キーを押してください（クリックで取消）", "请按键（点击取消）");

        public static string AssignKey => GameLanguage.Pick("Set", "キー入力", "录入");

        public static string NoKey => GameLanguage.Pick("Not set", "未設定", "未设置");

        public static string NothingSelected => GameLanguage.Pick("None", "なし", "无");

        public static string NoMatch => GameLanguage.Pick("No matching settings", "該当する設定がありません", "没有匹配的设置");

        public static string DrawFailed => GameLanguage.Pick("This setting could not be displayed. See the log.", "この項目は表示できませんでした（詳細はログ）", "无法显示此项（详见日志）");

        public static string PluginsWithoutSettings => GameLanguage.Pick("No settings: ", "設定なし: ", "无设置: ");

        public static string ResetAll => GameLanguage.Pick("Reset all", "全部初期値に", "全部重置");

        public static string Cancel => GameLanguage.Pick("Cancel", "やめる", "取消");

        public static string RestartNeeded => GameLanguage.Pick("Takes effect after restarting the game", "変更はゲームの再起動後に反映されます", "重启游戏后生效");

        public static string RestartPending => GameLanguage.Pick("Changed - restart the game to apply", "変更済み：ゲームを再起動すると反映されます", "已更改：重启游戏后生效");

        public static string ConfirmResetAll(string plugin, int count)
        {
            return GameLanguage.Pick(
                $"Reset {count} changed setting(s) of {plugin} to default?\nHidden and advanced settings are included. This cannot be undone.",
                $"{plugin} の設定のうち、変更されている {count} 件を初期値に戻しますか？\n詳細設定や、いま隠れている設定も含みます。元には戻せません。",
                $"要将 {plugin} 中已更改的 {count} 项设置恢复为默认值吗？\n包括高级设置和当前隐藏的设置。此操作无法撤销。");
        }

        public static string ShortcutConflict(string others)
        {
            return GameLanguage.Pick("Same key as: ", "同じキーを使用中: ", "按键冲突: ") + others;
        }

        public static string InvalidValue(string text)
        {
            return GameLanguage.Pick("Invalid value: ", "使えない値です: ", "无效的值: ") + text;
        }

        public static string ButtonFailed(string name)
        {
            return GameLanguage.Pick("Action failed (see the log): ", "実行中にエラーが起きました（詳細はログ）: ", "执行失败（详见日志）: ") + name;
        }

        public static string ApplyFailed(string name)
        {
            return GameLanguage.Pick("Could not change: ", "変更できませんでした: ", "无法更改: ") + name;
        }
    }
}
