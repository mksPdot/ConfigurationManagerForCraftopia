using System;
using System.Collections.Generic;
using System.Linq;
using OcModUi;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ConfigurationManager.UI
{
    /// <summary>
    /// 設定画面。左に MOD の一覧、右に選んだ MOD の設定を並べる。
    /// 何を表示するかは <see cref="ConfigurationManager"/> が決める
    /// </summary>
    internal sealed class SettingsWindow
    {
        private const float PluginListWidth = 250f;
        private const float PollInterval = 0.2f;
        private const float ErrorSeconds = 5f;

        private static readonly Color advancedColor = new Color(1f, 0.85f, 0.45f, 1f);

        private readonly ConfigurationManager owner;
        private readonly ModWindow shell;

        private readonly List<SettingRow> rows = new List<SettingRow>();
        private readonly List<CategoryView> categories = new List<CategoryView>();
        private readonly List<PluginItem> pluginItems = new List<PluginItem>();
        private readonly List<Chip> chips = new List<Chip>();

        private List<PluginSettingsData> plugins = new List<PluginSettingsData>();
        private string selectedGuid;

        private RectTransform pluginContent;
        private RectTransform settingContent;
        private ScrollRect settingScroll;
        private TextMeshProUGUI pluginName;
        private TextMeshProUGUI withoutSettings;
        private Button websiteButton;
        private Button resetAllButton;
        private ConfirmDialog confirm;
        private TextMeshProUGUI status;

        private float nextPoll;
        private float errorUntil;
        private bool wasTyping;

        public SettingsWindow(ConfigurationManager owner)
        {
            this.owner = owner;
            this.Capture = new KeyCapture();
            this.shell = new ModWindow("ConfigurationManagerWindow", string.Empty)
            {
                DefaultSize = new Vector2(1120f, 720f),
                MinSize = new Vector2(860f, 420f),
                StoredSize = owner.WindowSize,
                BuildContent = this.build,
                OpenChanged = this.onOpenChanged,
            };
        }

        public PopupList Popup { get; private set; }

        public KeyCapture Capture { get; }

        public ImguiHost Host { get; private set; }

        /// <summary>設定一覧のうち、実際に見えている枠</summary>
        public RectTransform Viewport => this.settingScroll.viewport;

        /// <summary>文字を打っている最中か。直前のフレームで打ち終えた場合も含む</summary>
        public bool IsTyping => this.wasTyping || this.typingNow();

        // ------------------------------------------------------------------
        // 開閉
        // ------------------------------------------------------------------

        public void SetOpen(bool open)
        {
            if (open && !this.shell.IsOpen)
            {
                if (GameLanguage.Refresh())
                {
                    // 文言とフォントを入れ替えるため、次に開くときに組み立て直させる
                    this.shell.Rebuild();
                }

                this.shell.Title = UiText.Title;
            }

            try
            {
                this.shell.SetOpen(open);
            }
            catch (Exception)
            {
                // 途中まで組み立てた画面や、止めたままの操作を残さない
                PlayerInput.Refresh(false);
                this.shell.Destroy();
                throw;
            }
        }

        public void Destroy()
        {
            PlayerInput.Refresh(false);
            this.shell.Destroy();
        }

        private void onOpenChanged(bool open)
        {
            if (open)
            {
                PlayerInput.Refresh(true);
                this.RefreshAll();
            }
            else
            {
                this.Popup.Close();
                this.confirm.Close();
                this.Capture.Cancel();
                PlayerInput.Refresh(false);
                this.wasTyping = false;
                this.owner.WindowSize = this.shell.StoredSize;
            }

            this.owner.OnWindowOpenChanged(open);
        }

        /// <summary>手前に重なっているもの（確認や選択肢の一覧）があれば閉じる。閉じたら true</summary>
        public bool ClosePopup()
        {
            if (this.confirm != null && this.confirm.IsOpen)
            {
                this.confirm.Close();
                return true;
            }

            if (this.Popup == null || !this.Popup.IsOpen)
            {
                return false;
            }

            this.Popup.Close();
            return true;
        }

        public void Tick()
        {
            if (!this.shell.IsOpen)
            {
                return;
            }

            PlayerInput.Refresh(true, this.Host.HasKeyboardFocus);
            this.Capture.Tick();

            if (this.errorUntil > 0f && Time.unscaledTime >= this.errorUntil)
            {
                this.showStatus();
            }

            if (Time.unscaledTime >= this.nextPoll)
            {
                this.nextPoll = Time.unscaledTime + PollInterval;

                // MOD が自分で値を変えることもあるので、開いている間は追いかける
                foreach (SettingRow row in this.rows)
                {
                    row.Poll();
                }

                this.updateVisibility();
                this.updateResetAll();
            }
        }

        public void LateTick()
        {
            if (!this.shell.IsOpen)
            {
                return;
            }

            PlayerInput.Refresh(true, this.Host.HasKeyboardFocus);
            this.wasTyping = this.typingNow();
        }

        private bool typingNow()
        {
            if (!this.shell.IsOpen)
            {
                return false;
            }

            if (this.Host.HasKeyboardFocus)
            {
                return true;
            }

            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            TMP_InputField field = selected != null ? selected.GetComponent<TMP_InputField>() : null;
            return field != null && field.isFocused;
        }

        // ------------------------------------------------------------------
        // 組み立て
        // ------------------------------------------------------------------

        private void build()
        {
            this.rows.Clear();
            this.pluginItems.Clear();
            this.chips.Clear();

            RectTransform root = (RectTransform)this.shell.Canvas.transform;

            this.Host = root.gameObject.AddComponent<ImguiHost>();
            this.Host.Setup(this.shell.Canvas);
            this.Popup = new PopupList(root, open => this.Host.Suspended = open);
            this.confirm = new ConfirmDialog(root, open => this.Host.Suspended = open);

            this.closeByClickingOutside(root);

            UiKit.Vertical(this.shell.Content, new RectOffset(10, 10, 10, 10), 8f);
            this.buildToolbar(this.shell.Content);

            RectTransform body = UiKit.Node("Body", this.shell.Content);
            UiKit.Size(body, flexibleWidth: 1f, flexibleHeight: 1f);
            UiKit.Horizontal(body, null, 8f, expandHeight: true);

            this.buildPluginPane(body);
            this.buildSettingPane(body);
            this.buildFooter(this.shell.Footer);
        }

        private void closeByClickingOutside(Transform root)
        {
            Transform screen = root.Find("Screen");

            if (screen == null)
            {
                return;
            }

            Button button = screen.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => this.shell.SetOpen(false));
        }

        private void buildToolbar(Transform parent)
        {
            RectTransform bar = UiKit.Node("Toolbar", parent);
            UiKit.Size(bar, preferredHeight: UiTheme.ControlHeight);
            UiKit.Horizontal(bar, null, 6f);

            TMP_InputField search = UiKit.InputField("Search", bar, UiText.Search, UiTheme.FontSmall);
            UiKit.Size(search, preferredWidth: 0f, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);
            search.SetTextWithoutNotify(this.owner.SearchString);
            search.onValueChanged.AddListener(text => this.owner.SearchString = text);

            Button clear = UiKit.Button("ClearSearch", bar, "×", UiTheme.FontSmall, UiTheme.ButtonBack, UiTheme.TextSecondary, 5);
            UiKit.Size(clear, UiTheme.ControlHeight, UiTheme.ControlHeight);
            clear.onClick.AddListener(() => search.text = string.Empty);

            this.addChip(bar, UiText.FilterSettings, () => this.owner.ShowSettings, value => this.owner.ShowSettings = value);
            this.addChip(bar, UiText.FilterKeybinds, () => this.owner.ShowKeybinds, value => this.owner.ShowKeybinds = value);
            this.addChip(bar, UiText.FilterAdvanced, () => this.owner.ShowAdvanced, value => this.owner.ShowAdvanced = value);
            this.addChip(bar, UiText.FilterDebug, () => this.owner.ShowDebug, value => this.owner.ShowDebug = value);
        }

        private void addChip(Transform parent, string text, Func<bool> get, Action<bool> set)
        {
            Button button = UiKit.Button("Chip", parent, text, UiTheme.FontSmall, Color.white, UiTheme.TextPrimary, 5);
            UiKit.Size(button, 78f, UiTheme.ControlHeight);

            Chip chip = new Chip
            {
                Back = (Image)button.targetGraphic,
                Label = button.GetComponentInChildren<TextMeshProUGUI>(),
                IsOn = get,
            };

            button.onClick.AddListener(() => set(!get()));
            this.chips.Add(chip);
        }

        private void buildPluginPane(Transform parent)
        {
            Image pane = UiKit.Panel("PluginPane", parent, UiTheme.PaneBack, 7);
            UiKit.Size(pane, PluginListWidth);
            UiKit.Vertical(pane.rectTransform, new RectOffset(6, 6, 6, 6), 4f);

            this.pluginContent = UiKit.ScrollView("Plugins", pane.transform, 2f, out ScrollRect scroll);
            UiKit.Size(scroll, flexibleWidth: 1f, flexibleHeight: 1f);

            this.withoutSettings = UiKit.Label("WithoutSettings", pane.transform, string.Empty, UiTheme.FontTiny, UiTheme.TextMuted, TextAlignmentOptions.TopLeft);
            wrap(this.withoutSettings);
        }

        private void buildSettingPane(Transform parent)
        {
            Image pane = UiKit.Panel("SettingPane", parent, UiTheme.PaneBack, 7);
            UiKit.Size(pane, preferredWidth: 0f, flexibleWidth: 1f);
            UiKit.Vertical(pane.rectTransform, new RectOffset(8, 6, 6, 6), 6f);

            RectTransform head = UiKit.Node("Head", pane.transform);
            UiKit.Size(head, preferredHeight: 30f);
            UiKit.Horizontal(head, new RectOffset(6, 6, 0, 0), 8f);

            this.pluginName = UiKit.Label("PluginName", head, string.Empty, UiTheme.FontTitle, UiTheme.TextPrimary);
            UiKit.Size(this.pluginName, preferredWidth: 0f, preferredHeight: 28f, flexibleWidth: 1f);

            this.websiteButton = UiKit.Button("Website", head, UiText.OpenWebsite, UiTheme.FontTiny, UiTheme.ButtonBack, UiTheme.TextSecondary, 5);
            UiKit.Size(this.websiteButton, 68f, 24f);
            this.websiteButton.onClick.AddListener(() => Utilities.Utils.OpenWebsite(this.selected()?.Website));

            this.resetAllButton = UiKit.Button("ResetAll", head, UiText.ResetAll, UiTheme.FontTiny, UiTheme.ButtonBack, UiTheme.TextSecondary, 5);
            UiKit.Size(this.resetAllButton, 92f, 24f);
            this.resetAllButton.onClick.AddListener(this.askResetAll);

            this.settingContent = UiKit.ScrollView("Settings", pane.transform, 3f, out this.settingScroll);
            UiKit.Size(this.settingScroll, flexibleWidth: 1f, flexibleHeight: 1f);
        }

        private void buildFooter(Transform parent)
        {
            this.status = UiKit.Label("Status", parent, string.Empty, UiTheme.FontSmall, UiTheme.TextMuted);
            UiKit.Size(this.status, preferredWidth: 0f, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);

            Button log = UiKit.Button("Log", parent, UiText.OpenLog, UiTheme.FontSmall, UiTheme.ButtonBack, UiTheme.TextSecondary, 5);
            UiKit.Size(log, 96f, 26f);
            log.onClick.AddListener(this.owner.OpenLog);

            // 右下のつまみと重ならないように空けておく
            UiKit.Spacer(parent, UiTheme.GripSize, 1f);

            this.showStatus();
        }

        // ------------------------------------------------------------------
        // 中身の更新
        // ------------------------------------------------------------------

        /// <summary>絞り込みの結果を画面へ映す</summary>
        public void RefreshAll()
        {
            if (!this.shell.IsOpen)
            {
                return;
            }

            this.plugins = this.owner.FilteredSettings;

            foreach (Chip chip in this.chips)
            {
                bool on = chip.IsOn();
                chip.Back.color = on ? UiTheme.Accent : UiTheme.ButtonBack;
                chip.Label.color = on ? UiTheme.TextOnAccent : UiTheme.TextSecondary;
            }

            bool showWithout = this.owner.ShowDebug && !string.IsNullOrEmpty(this.owner.ModsWithoutSettings);
            this.withoutSettings.gameObject.SetActive(showWithout);
            this.withoutSettings.text = UiText.PluginsWithoutSettings + this.owner.ModsWithoutSettings;

            this.rebuildPlugins();
            this.rebuildSettings(keepScroll: false);
        }

        private PluginSettingsData selected()
        {
            return this.plugins.FirstOrDefault(x => x.Info.GUID == this.selectedGuid) ?? this.plugins.FirstOrDefault();
        }

        private void rebuildPlugins()
        {
            clear(this.pluginContent);
            this.pluginItems.Clear();

            PluginSettingsData current = this.selected();

            foreach (PluginSettingsData plugin in this.plugins)
            {
                PluginSettingsData captured = plugin;

                Image back = UiKit.Panel("Plugin", this.pluginContent, Color.clear, 5);
                UiKit.Size(back, preferredHeight: UiTheme.RowHeight);
                UiKit.Horizontal(back.rectTransform, new RectOffset(10, 10, 0, 0), 6f);

                TextMeshProUGUI name = UiKit.Label("Name", back.transform, plugin.DisplayName, UiTheme.FontBody, UiTheme.TextPrimary);
                UiKit.Size(name, preferredWidth: 0f, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);

                TextMeshProUGUI count = UiKit.Label("Count", back.transform, plugin.SettingCount.ToString(), UiTheme.FontTiny, UiTheme.TextMuted, TextAlignmentOptions.MidlineRight);
                UiKit.Size(count, 26f, UiTheme.ControlHeight);

                RowInteraction interaction = back.gameObject.AddComponent<RowInteraction>();
                interaction.Setup(back, Color.clear, _ => this.selectPlugin(captured));
                interaction.SetSelected(plugin == current);

                this.pluginItems.Add(new PluginItem { Plugin = plugin, Interaction = interaction });
            }
        }

        private void selectPlugin(PluginSettingsData plugin)
        {
            this.selectedGuid = plugin.Info.GUID;

            foreach (PluginItem item in this.pluginItems)
            {
                item.Interaction.SetSelected(item.Plugin == plugin);
            }

            this.rebuildSettings(keepScroll: false);
        }

        private void rebuildSettings(bool keepScroll)
        {
            this.Popup.Close();
            this.Capture.Cancel();
            this.releaseFocus(this.settingContent);
            this.Host.Clear();
            this.rows.Clear();
            this.categories.Clear();
            clear(this.settingContent);

            PluginSettingsData plugin = this.selected();

            this.websiteButton.gameObject.SetActive(plugin?.Website != null);
            this.updateResetAll();

            if (plugin == null)
            {
                this.pluginName.text = string.Empty;
                TextMeshProUGUI empty = UiKit.Label("Empty", this.settingContent, UiText.NoMatch, UiTheme.FontBody, UiTheme.TextMuted, TextAlignmentOptions.Center);
                UiKit.Size(empty, preferredHeight: 80f);
            }
            else
            {
                string guid = this.owner.ShowDebug ? "   " + plugin.Info.GUID : string.Empty;
                this.pluginName.text = $"{plugin.DisplayName}  <size=65%><color=#9DA5B3>{plugin.Info.Version}{guid}</color></size>";

                int index = 0;

                foreach (PluginSettingsData.PluginSettingsGroupData category in plugin.Categories)
                {
                    CategoryView view = new CategoryView();
                    this.categories.Add(view);

                    if (!string.IsNullOrEmpty(category.Name) && (plugin.Categories.Count > 1 || !this.owner.HideSingleSection))
                    {
                        view.Header = this.addCategory(category.DisplayName);
                    }

                    foreach (SettingEntryBase setting in category.Settings)
                    {
                        view.Settings.Add(this.addSetting(setting, index++));
                    }
                }
            }

            this.updateVisibility();
            this.shell.LayoutNow();

            if (!keepScroll)
            {
                this.settingScroll.StopMovement();
                this.settingScroll.verticalNormalizedPosition = 1f;
            }
        }

        private GameObject addCategory(string name)
        {
            RectTransform line = UiKit.Node("Category", this.settingContent);
            UiKit.Size(line, preferredHeight: 30f);
            UiKit.Horizontal(line, new RectOffset(6, 6, 8, 0), 7f);

            UiKit.Size(UiKit.Panel("Mark", line, UiTheme.Accent, 1, raycast: false), 3f, 14f);

            TextMeshProUGUI label = UiKit.Label("Name", line, name, UiTheme.FontBody, UiTheme.Accent);
            UiKit.Size(label, preferredWidth: 0f, preferredHeight: 20f, flexibleWidth: 1f);
            return line.gameObject;
        }

        private VisibleSetting addSetting(SettingEntryBase setting, int index)
        {
            TextMeshProUGUI note = null;
            Image back = UiKit.Panel("Setting", this.settingContent, index % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd, 6);
            UiKit.Horizontal(back.rectTransform, new RectOffset(12, 8, 6, 6), 14f);
            VisibleSetting view = new VisibleSetting { Setting = setting, Root = back.gameObject };

            if (!setting.HideSettingName)
            {
                RectTransform texts = UiKit.Node("Texts", back.transform);
                UiKit.Size(texts, preferredWidth: 0f, flexibleWidth: 1f);
                UiKit.Vertical(texts, null, 1f);

                Color color = setting.IsAdvanced == true ? advancedColor : UiTheme.TextPrimary;
                wrap(UiKit.Label("Name", texts, setting.GetDisplayName(), UiTheme.FontBody, color));

                string description = setting.GetDescription();

                if (!string.IsNullOrEmpty(description))
                {
                    wrap(UiKit.Label("Description", texts, description.Trim(), UiTheme.FontTiny, UiTheme.TextSecondary));
                }

                note = UiKit.Label("Note", texts, string.Empty, UiTheme.FontTiny, UiTheme.TextSecondary);
                wrap(note);
            }

            RectTransform control = UiKit.Node("Control", back.transform);
            UiKit.Size(control, preferredWidth: 0f, flexibleWidth: 1f);
            UiKit.Horizontal(control, null, 6f);

            SettingEditor editor;

            try
            {
                editor = SettingEditor.Create(setting, this, control);
            }
            catch (Exception ex)
            {
                ConfigurationManager.Logger.LogError($"Failed to draw setting {setting.DispName} - {ex}");
                clear(control);

                TextMeshProUGUI message = UiKit.Label("Failed", control, UiText.DrawFailed, UiTheme.FontTiny, UiTheme.Danger);
                UiKit.Size(message, preferredWidth: 0f, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);
                return view;
            }

            SettingRow row = new SettingRow(setting, editor, note, this.owner);

            if (!setting.HideDefaultButton && setting.Button == null)
            {
                row.AttachReset(this.addReset(back.transform, row));
            }

            this.rows.Add(row);
            return view;
        }

        private Button addReset(Transform parent, SettingRow row)
        {
            Button reset = UiKit.Button("Reset", parent, UiText.Reset, UiTheme.FontTiny, UiTheme.ButtonBack, UiTheme.TextSecondary, 5);
            UiKit.Size(reset, 52f, 24f);
            reset.onClick.AddListener(() =>
            {
                this.Capture.Cancel();
                this.Apply(row.Setting, row.Setting.DefaultValue);
                row.Refresh();
            });

            return reset;
        }

        // ------------------------------------------------------------------
        // 値の変更と知らせ
        // ------------------------------------------------------------------

        public void Apply(SettingEntryBase setting, object value)
        {
            try
            {
                if (!Equals(setting.Get(), value))
                {
                    setting.Set(value);
                }
            }
            catch (Exception ex)
            {
                ConfigurationManager.Logger.LogError($"Failed to change setting {setting.DispName} - {ex}");
                this.ShowError(UiText.ApplyFailed(setting.GetDisplayName()));
            }
        }

        public void RunButton(SettingEntryBase setting)
        {
            if (setting.ButtonClosesWindow == true)
            {
                // 操作とカーソルをゲームへ返してから、MOD の処理に渡す
                this.shell.SetOpen(false);
            }

            try
            {
                setting.Button();
            }
            catch (Exception ex)
            {
                ConfigurationManager.Logger.LogError($"Button of {setting.DispName} failed - {ex}");
                this.ShowError(UiText.ButtonFailed(setting.GetDisplayName()));
            }
        }

        private void askResetAll()
        {
            PluginSettingsData plugin = this.selected();
            List<SettingEntryBase> targets = this.owner.GetChangedSettings(plugin);

            if (targets.Count == 0)
            {
                return;
            }

            this.Popup.Close();
            this.Capture.Cancel();
            this.confirm.Show(UiText.ConfirmResetAll(plugin.DisplayName, targets.Count), UiText.ResetAll, () =>
            {
                this.owner.ResetSettings(targets);
                this.rebuildSettings(keepScroll: true);
            });
        }

        private void updateResetAll()
        {
            PluginSettingsData plugin = this.selected();
            bool available = plugin != null && this.owner.CanResetAll(plugin);

            this.resetAllButton.gameObject.SetActive(available);
            this.resetAllButton.interactable = available && this.owner.GetChangedSettings(plugin).Count > 0;
        }

        /// <summary>VisibleWhen の結果に合わせて行を出し入れし、空になったカテゴリの見出しも隠す</summary>
        private void updateVisibility()
        {
            foreach (CategoryView category in this.categories)
            {
                bool any = false;

                foreach (VisibleSetting view in category.Settings)
                {
                    bool visible = view.Setting.IsVisible();
                    any |= visible;

                    if (view.Root.activeSelf != visible)
                    {
                        if (!visible)
                        {
                            this.releaseFocus(view.Root.transform);
                        }

                        view.Root.SetActive(visible);
                    }
                }

                if (category.Header != null && category.Header.activeSelf != any)
                {
                    category.Header.SetActive(any);
                }
            }
        }

        public void ShowError(string message)
        {
            this.status.text = message;
            this.status.color = UiTheme.Danger;
            this.errorUntil = Time.unscaledTime + ErrorSeconds;
        }

        private void showStatus()
        {
            this.errorUntil = 0f;
            this.status.text = UiText.AutoSaved;
            this.status.color = UiTheme.TextMuted;
        }

        // ------------------------------------------------------------------
        // 小物
        // ------------------------------------------------------------------

        /// <summary>
        /// 消そうとしている入力欄がフォーカスを持っていたら手放させる。
        /// 持ったまま消すと、ゲーム側の「文字入力中」が解除されない
        /// </summary>
        private void releaseFocus(Transform parent)
        {
            GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

            if (focused != null && focused.transform.IsChildOf(parent))
            {
                EventSystem.current.SetSelectedGameObject(null);
                TextInputFocus.ReleaseAll();
            }
        }

        private static void clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;

                // 実際に消えるのはフレームの終わりなので、レイアウトからは先に外す
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        private static void wrap(TextMeshProUGUI label)
        {
            label.enableWordWrapping = true;
            label.overflowMode = TextOverflowModes.Overflow;
        }

        private sealed class Chip
        {
            public Image Back;
            public TextMeshProUGUI Label;
            public Func<bool> IsOn;
        }

        private sealed class PluginItem
        {
            public PluginSettingsData Plugin;
            public RowInteraction Interaction;
        }

        private sealed class CategoryView
        {
            public GameObject Header;
            public readonly List<VisibleSetting> Settings = new List<VisibleSetting>();
        }

        private sealed class VisibleSetting
        {
            public SettingEntryBase Setting;
            public GameObject Root;
        }

        /// <summary>画面に出ている設定 1 行</summary>
        private sealed class SettingRow
        {
            private readonly SettingEditor editor;
            private readonly TextMeshProUGUI note;
            private readonly ConfigurationManager owner;
            private Button reset;
            private object last;
            private bool broken;

            public SettingRow(SettingEntryBase setting, SettingEditor editor, TextMeshProUGUI note, ConfigurationManager owner)
            {
                this.Setting = setting;
                this.editor = editor;
                this.note = note;
                this.owner = owner;
                this.last = setting.Get();
                this.updateNote();
            }

            public SettingEntryBase Setting { get; }

            public void AttachReset(Button button)
            {
                this.reset = button;
                this.updateReset();
            }

            public void Refresh()
            {
                this.last = this.Setting.Get();
                this.editor.Refresh();
                this.updateReset();
                this.updateNote();
            }

            public void Poll()
            {
                if (this.broken)
                {
                    return;
                }

                try
                {
                    if (!Equals(this.Setting.Get(), this.last))
                    {
                        this.Refresh();
                    }
                }
                catch (Exception ex)
                {
                    this.broken = true;
                    ConfigurationManager.Logger.LogError($"Failed to read setting {this.Setting.DispName} - {ex}");
                }
            }

            /// <summary>再起動が要ることと、他の MOD とのキーの重なりを名前の下に出す</summary>
            private void updateNote()
            {
                if (this.note == null)
                {
                    return;
                }

                string conflicts = this.owner.DescribeShortcutConflicts(this.Setting);
                bool restart = this.Setting.RequiresRestart == true;
                bool pending = restart && this.owner.IsRestartPending(this.Setting);

                List<string> lines = new List<string>();

                if (restart)
                {
                    lines.Add(pending ? UiText.RestartPending : UiText.RestartNeeded);
                }

                if (conflicts != null)
                {
                    lines.Add(UiText.ShortcutConflict(conflicts));
                }

                this.note.gameObject.SetActive(lines.Count > 0);
                this.note.text = string.Join("\n", lines);
                this.note.color = pending || conflicts != null ? advancedColor : UiTheme.TextMuted;
            }

            /// <summary>初期値のままなら、押せないようにして目立たなくする</summary>
            private void updateReset()
            {
                if (this.reset == null)
                {
                    return;
                }

                object initial = this.Setting.DefaultValue;
                bool resettable = this.Setting.ReadOnly != true && (initial != null || this.Setting.SettingType.IsClass);

                this.reset.gameObject.SetActive(resettable);
                this.reset.interactable = this.Setting.CustomDrawer != null || !Equals(this.last, initial);
            }
        }
    }
}
