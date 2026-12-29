# Configuration Manager for Craftopia

[BepInEx.ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager) v17.0 を、Craftopia 向けに改造したものです。
MOD の設定をゲーム内からまとめて変更できます。既定では F1 キーで開きます。

原作は MarC0 / ManlyMarco 氏、ライセンスは [LGPL-3.0](LICENSE) です。

## 本家との違い

- 画面を uGUI で作り直し、解像度に合わせて拡大するようにした
- 画面の文言をゲームの言語（日本語・英語・中国語）に合わせる
- 開いている間はプレイヤーの操作を止める
- MOD ごとに設定をまとめて初期値へ戻せる
- 他の MOD と同じキーを割り当てると知らせる
- MOD 開発者向けの機能を追加（下記）

## MOD 開発者向けの追加機能

[ConfigurationManagerAttributes.cs](ConfigurationManagerAttributes.cs) を自分のプロジェクトにコピーして使います。
ConfigurationManager.dll を参照する必要はありません。
本家の ConfigurationManager や、導入していない環境では、追加機能は無視されるだけでエラーにはなりません。

動く見本は [Sample](Sample/SamplePlugin.cs) にあります。

```c#
// ボタン
Config.Bind("Tools", "Reload", "", new ConfigDescription("データを読み直す", null,
    new ConfigurationManagerAttributes { Button = Reload, ButtonText = "読み直す" }));

// 自分のメニューを開くボタン。設定画面を閉じてから実行する
Config.Bind("Tools", "OpenMenu", "", new ConfigDescription("メニューを開く", null,
    new ConfigurationManagerAttributes { Button = OpenMenu, ButtonClosesWindow = true }));

// 他の設定がオンのときだけ表示する
Config.Bind("General", "Speed", 1f, new ConfigDescription("速さ", null,
    new ConfigurationManagerAttributes { VisibleWhen = () => EnableFeature.Value }));

// 再起動が必要なことを知らせる
Config.Bind("General", "SlotCount", 10, new ConfigDescription("枠の数", null,
    new ConfigurationManagerAttributes { RequiresRestart = true }));

// ゲームの言語に合わせて名前を変える
Config.Bind("General", "Speed", 1f, new ConfigDescription("Speed of the player", null,
    new ConfigurationManagerAttributes
    {
        LocalizedDispName = new Dictionary<string, string> { { "ja", "速さ" }, { "zh", "速度" } },
        LocalizedDescription = new Dictionary<string, string> { { "ja", "プレイヤーの速さ" } },
        LocalizedCategory = new Dictionary<string, string> { { "ja", "全般" } },
    }));
```

- 言語コードは `zh-CN` のような完全一致、`zh` のような前半だけの一致、`en`、`Config.Bind` に渡した文字の順に探します。
- セクション名とキー名は設定ファイルの見出しになります。公開後に変えると利用者の設定が初期値に戻るので、見た目だけを変えたいときは `Localized...` を使ってください。
- `Button` と `CustomDrawer` を両方指定すると、この版では `Button`、本家では `CustomDrawer` が使われます。

## ビルド

```
git clone --recursive https://github.com/mksPdot/ConfigurationManagerForCraftopia.git
msbuild ConfigurationManager\ConfigurationManager.csproj /p:Configuration=Release /p:SteamAppsDir="C:\Program Files (x86)\Steam\steamapps"
```

ゲームと Craftopia Mod Loader（BepInEx）が入っている必要があります。
ビルドすると Workshop のフォルダにもコピーします。不要なら `/p:DeployToGame=false` を付けてください。

---

以下は本家の README です。画面の画像は本家のものです。

## Plugin / mod configuration manager for BepInEx 5
An easy way to let user configure how a plugin behaves without the need to make your own GUI. The user can change any of the settings you expose, even keyboard shortcuts.

The configuration manager can be accessed in-game by pressing the hotkey (by default F1). Hover over the setting names to see their descriptions, if any.

![Configuration manager](Screenshot.PNG)

## How to use
- Install a build of BepInEx 5 from at least 26/09/2019 (older won't work).
- Download latest release from the Releases tab above.
- Place the .dll inside your BepInEx\Plugins folder.
- Start the game and press F1.

Note: The .xml file is useful for plugin developers when referencing ConfigurationManager.dll in your plugin, it will provide descriptions for types and methods to your IDE. Users can ignore it.

## How to make my mod compatible?
ConfigurationManager will automatically display all settings from your plugin's `Config`. All metadata (e.g. description, value range) will be used by ConfigurationManager to display the settings to the user.

In most cases you don't have to reference ConfigurationManager.dll or do anything special with your settings. Simply make sure to add as much metadata as possible (doing so will help all users, even if they use the config files directly). Always add descriptive section and key names, descriptions, and acceptable value lists or ranges (wherever applicable).

### How to make my setting into a slider?
Specify `AcceptableValueRange` when creating your setting. If the range is 0f - 1f or 0 - 100 the slider will be shown as % (this can be overridden below).
```c#
CaptureWidth = Config.AddSetting("Section", "Key", 1, new ConfigDescription("Description", new AcceptableValueRange<int>(0, 100)));
```

### How to make my setting into a drop-down list?
Specify `AcceptableValueList` when creating your setting. If you use an enum you don't need to specify AcceptableValueList, all of the enum values will be shown. If you want to hide some values, you will have to use the attribute.

Note: You can add `System.ComponentModel.DescriptionAttribute` to your enum's items to override their displayed names. For example:
```c#
public enum MyEnum
{
    // Entry1 will be shown in the combo box as Entry1
    Entry1,
    [Description("Entry2 will be shown in the combo box as this string")]
    Entry2
}
```

### How to allow user to change my keyboard shorcuts / How to easily check for key presses?
Add a setting of type KeyboardShortcut. Use the value of this setting to check for inputs (recommend using IsDown) inside of your Update method.

The KeyboardShortcut class supports modifier keys - Shift, Control and Alt. They are properly handled, preventing common problems like K+Shift+Control triggering K+Shift when it shouldn't have.
```c#
private ConfigEntry<KeyboardShortcut> ShowCounter { get; set; }

public Constructor()
{
    ShowCounter = Config.AddSetting("Hotkeys", "Show FPS counter", new KeyboardShortcut(KeyCode.U, KeyCode.LeftShift));
}

private void Update()
{
    if (ShowCounter.Value.IsDown())
    {
        // Handle the key press
    }
}
```

## Overriding default Configuration Manager behavior
You can change how a setting is shown inside the configuration manager window by passing an instance of a special class as a tag of the setting. The special class code can be downloaded [here](ConfigurationManagerAttributes.cs). Simply download the .cs file and drag it into your project.
- You do not have to reference ConfigurationManager.dll for this to work.
- The class will work as long as name of the class and declarations of its fields remain unchanged. 
- Avoid making the class public to prevent conflicts with other plugins. If you want to share it between your plugins either give each a copy, or move it to your custom namespace.
- If the ConfigurationManager plugin is not installed in the game, this class will be safely ignored and your plugin will work as normal.

Here's an example of overriding order of settings and marking one of the settings as advanced:
```c#
// Override IsAdvanced and Order
Config.AddSetting("X", "1", 1, new ConfigDescription("", null, new ConfigurationManagerAttributes { IsAdvanced = true, Order = 3 }));
// Override only Order, IsAdvanced stays as the default value assigned by ConfigManager
Config.AddSetting("X", "2", 2, new ConfigDescription("", null, new ConfigurationManagerAttributes { Order = 1 }));
Config.AddSetting("X", "3", 3, new ConfigDescription("", null, new ConfigurationManagerAttributes { Order = 2 }));
```

### How to make a custom editor for my setting?
If you are using a setting type that is not supported by ConfigurationManager, you can add a drawer Action for it. The Action will be executed inside OnGUI, use GUILayout to draw your setting as shown in the example below.

To use a custom seting drawer for an individual setting, use the `CustomDrawer` field in the attribute class. See above for more info on the attribute class.
```c#
void Start()
{
    // Add the drawer as a tag to this setting.
    Config.AddSetting("Section", "Key", "Some value" 
        new ConfigDescription("Desc", null, new ConfigurationManagerAttributes{ CustomDrawer = MyDrawer });
}

static void MyDrawer(BepInEx.Configuration.ConfigEntryBase entry)
{
    // Make sure to use GUILayout.ExpandWidth(true) to use all available space
    GUILayout.Label(entry.BoxedValue, GUILayout.ExpandWidth(true));
}
```
#### Add a custom editor globally
You can specify a drawer for all settings of a setting type. Do this by using `ConfigurationManager.RegisterCustomSettingDrawer(Type, Action<SettingEntryBase>)`.

**Warning:** This requires you to reference ConfigurationManager.dll in your project and is not recommended unless you are sure all users will have it installed. It's usually better to use the above method to add the custom drawer to each setting individually instead.
```c#
void Start()
{
    ConfigurationManager.RegisterCustomSettingDrawer(typeof(MyType), CustomDrawer);
}

static void CustomDrawer(SettingEntryBase entry)
{
    GUILayout.Label((MyType)entry.Get(), GUILayout.ExpandWidth(true));
}
```
