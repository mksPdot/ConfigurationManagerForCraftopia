using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace ConfigurationManagerSample
{
    /// <summary>
    /// ConfigurationManager for Craftopia の見本。
    /// 設定画面に何がどう出るかを示すだけで、ゲームには何もしない
    /// </summary>
    [BepInPlugin("mksPdot.configurationmanagersample", "ConfigurationManager Sample", "1.0.0")]
    public sealed class SamplePlugin : BaseUnityPlugin
    {
        private ConfigEntry<bool> enableFeature;
        private int pressed;

        private void Awake()
        {
            // 1. 項目名・説明・カテゴリをゲームの言語に合わせる
            this.enableFeature = this.Config.Bind("Feature", "Enable", true, new ConfigDescription(
                "Turn the feature on or off", null,
                new ConfigurationManagerAttributes
                {
                    Order = 10,
                    LocalizedDispName = text("機能を使う", "启用功能"),
                    LocalizedDescription = text("オフにすると、下の項目が隠れます", "关闭后将隐藏下面的项目"),
                    LocalizedCategory = text("機能", "功能"),
                }));

            // 2. 他の設定がオンのときだけ表示する
            this.Config.Bind("Feature", "Power", 50, new ConfigDescription(
                "Only shown while the feature is enabled",
                new AcceptableValueRange<int>(0, 100),
                new ConfigurationManagerAttributes
                {
                    Order = 9,
                    VisibleWhen = () => this.enableFeature.Value,
                    LocalizedDispName = text("強さ", "强度"),
                    LocalizedDescription = text("「機能を使う」がオンの間だけ表示されます", "仅在启用功能时显示"),
                }));

            // 3. 再起動が必要なことを知らせる
            this.Config.Bind("Feature", "SlotCount", 10, new ConfigDescription(
                "Number of slots",
                new AcceptableValueRange<int>(1, 30),
                new ConfigurationManagerAttributes
                {
                    Order = 8,
                    RequiresRestart = true,
                    LocalizedDispName = text("枠の数", "栏位数量"),
                    LocalizedDescription = text("再起動が必要な設定の見本です", "需要重启的设置示例"),
                }));

            // 4. ボタン。設定ファイルにも空の項目が 1 つ作られる
            this.Config.Bind("Tools", "Count", "", new ConfigDescription(
                "Writes a line to the log", null,
                new ConfigurationManagerAttributes
                {
                    Order = 10,
                    Button = () => this.Logger.LogInfo($"Pressed {++this.pressed} time(s)"),
                    ButtonText = "Press",
                    LocalizedDispName = text("ボタンの見本", "按钮示例"),
                    LocalizedDescription = text("押した回数をログに書きます", "将按下次数写入日志"),
                    LocalizedCategory = text("道具", "工具"),
                    LocalizedButtonText = text("押す", "按下"),
                }));

            // 5. 他の MOD と同じキーにすると警告が出る。F1 は設定画面を開くキー
            this.Config.Bind("Tools", "Hotkey", new KeyboardShortcut(KeyCode.F1), new ConfigDescription(
                "Conflicts with the settings window on purpose", null,
                new ConfigurationManagerAttributes
                {
                    Order = 9,
                    LocalizedDispName = text("キーの重なり", "按键冲突"),
                    LocalizedDescription = text("わざと設定画面と同じキーにしてあります（何も起きません）", "故意与设置窗口使用相同按键（无任何作用）"),
                }));
        }

        private static Dictionary<string, string> text(string japanese, string chinese)
        {
            return new Dictionary<string, string> { { "ja", japanese }, { "zh", chinese } };
        }
    }
}
