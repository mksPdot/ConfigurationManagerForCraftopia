using System;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using ConfigurationManager.UI;
using HarmonyLib;
using OcModUi;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ImguiOverlayProbe
{
    /// <summary>
    /// uGUI の一覧に IMGUI の独自描画を重ねられるかを確かめる試作。配信はしない。
    /// 設定の保存もアイテムの生成も行わない
    /// </summary>
    [BepInPlugin(Guid, "ImguiOverlayProbe", "0.1.0")]
    public sealed class ProbePlugin : BaseUnityPlugin
    {
        private const string Guid = "mksPdot.imguioverlayprobe";

        private readonly KeyboardShortcut openKey = new KeyboardShortcut(KeyCode.F8, KeyCode.LeftControl);
        private readonly MenuInputGuard guard = new MenuInputGuard();

        private ModWindow shell;
        private ImguiHost host;
        private TextMeshProUGUI status;

        private int clicks;
        private bool toggle;
        private float slider = 0.5f;
        private string text = "ここに日本語を入力";
        private bool expanded;

        private void Awake()
        {
            UiLog.InfoSink = message => this.Logger.LogInfo(message);
            UiLog.WarnSink = message => this.Logger.LogWarning(message);
            UiLog.ExceptionSink = ex => this.Logger.LogError(ex);

            new Harmony(Guid).PatchAll(typeof(ProbePlugin).Assembly);
        }

        private void Update()
        {
            if (this.openKey.IsDown())
            {
                this.toggleWindow();
            }

            if (this.shell != null && this.shell.IsOpen)
            {
                this.guard.Hold(this.host.HasKeyboardFocus);
                this.status.text = $"{Screen.width} x {Screen.height}   拡大 x{this.shell.Canvas.scaleFactor:0.00}   ボタンを押した回数 {this.clicks}";
            }
        }

        private void LateUpdate()
        {
            if (this.shell != null && this.shell.IsOpen)
            {
                this.guard.Hold(this.host.HasKeyboardFocus);
            }
        }

        private void toggleWindow()
        {
            if (this.shell == null)
            {
                GameLanguage.Refresh();
                this.logCustomDrawerUsers();
                this.shell = new ModWindow("ImguiOverlayProbe", "独自ボタンの重ね表示テスト")
                {
                    DefaultSize = new Vector2(900f, 560f),
                    MinSize = new Vector2(600f, 360f),
                    BuildContent = this.build,
                    OpenChanged = open =>
                    {
                        if (open)
                        {
                            this.guard.Open();
                        }
                        else
                        {
                            this.guard.Close();
                        }
                    },
                };
            }

            this.shell.Toggle();
        }

        private void build()
        {
            this.host = this.shell.Canvas.gameObject.AddComponent<ImguiHost>();
            this.host.Setup(this.shell.Canvas);

            RectTransform content = UiKit.ScrollView("List", this.shell.Content, 4f, out ScrollRect scroll);
            UiKit.Stretch((RectTransform)scroll.transform, 10f);

            this.row(content, scroll, "1. ボタン2つ", this.drawButtons);
            this.row(content, scroll, "2. スイッチとスライダー", this.drawToggleAndSlider);
            this.row(content, scroll, "3. 文字入力", () => this.text = GUILayout.TextField(this.text));
            this.row(content, scroll, "4. 高さが変わる", this.drawExpandable);
            this.row(content, scroll, "5. わざとエラー", () => throw new InvalidOperationException("Intentional failure"));
            this.row(content, scroll, "6. 幅を固定した部品", this.drawFixedWidth);

            for (int i = 1; i <= 14; i++)
            {
                RectTransform filler = this.line(content, $"通常の行 {i}");
                UiKit.Size(UiKit.Switch("Switch", filler, i % 2 == 0), 46f, 22f);
            }

            this.row(content, scroll, "7. 一番下のボタン", this.drawButtons);

            this.status = UiKit.Label("Status", this.shell.Footer, string.Empty, UiTheme.FontSmall, UiTheme.TextSecondary);
            UiKit.Size(this.status, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);
        }

        private RectTransform line(Transform parent, string label)
        {
            Image back = UiKit.Panel("Row", parent, UiTheme.RowOdd, 6);
            UiKit.Horizontal(back.rectTransform, new RectOffset(12, 12, 5, 5), 12f);

            TextMeshProUGUI name = UiKit.Label("Name", back.transform, label, UiTheme.FontBody, UiTheme.TextPrimary);
            UiKit.Size(name, 240f, UiTheme.ControlHeight);
            return back.rectTransform;
        }

        private void row(Transform parent, ScrollRect scroll, string label, Action draw)
        {
            RectTransform line = this.line(parent, label);
            ImguiSlot slot = ImguiSlot.Create(line, scroll.viewport, label, draw);

            slot.GaveUp += failed =>
            {
                TextMeshProUGUI message = UiKit.Label("Failed", failed.transform, "この項目は表示できませんでした", UiTheme.FontSmall, UiTheme.Danger);
                UiKit.Stretch(message.rectTransform);
            };

            this.host.Add(slot);
        }

        private void drawButtons()
        {
            if (GUILayout.Button("Seamless"))
            {
                this.clicks++;
            }

            if (GUILayout.Button("Legacy"))
            {
                this.clicks++;
            }
        }

        private void drawToggleAndSlider()
        {
            this.toggle = GUILayout.Toggle(this.toggle, this.toggle ? "Enabled" : "Disabled", GUILayout.Width(100f));
            this.slider = GUILayout.HorizontalSlider(this.slider, 0f, 1f, GUILayout.ExpandWidth(true));
            GUILayout.Label(this.slider.ToString("0.00"), GUILayout.Width(50f));
        }

        private void drawExpandable()
        {
            GUILayout.BeginVertical();

            if (GUILayout.Button(this.expanded ? "たたむ" : "ひろげる"))
            {
                this.expanded = !this.expanded;
            }

            if (this.expanded)
            {
                for (int i = 1; i <= 4; i++)
                {
                    GUILayout.Label("増えた行 " + i);
                }
            }

            GUILayout.EndVertical();
        }

        private void drawFixedWidth()
        {
            GUILayout.Label("幅50 →", GUILayout.Width(60f));

            if (GUILayout.Button("押す", GUILayout.Width(50f)))
            {
                this.clicks++;
            }

            GUILayout.FlexibleSpace();
        }

        /// <summary>導入済みの MOD のうち、独自描画を登録しているものを調べる。描画はしない</summary>
        private void logCustomDrawerUsers()
        {
            foreach (PluginInfo plugin in Chainloader.PluginInfos.Values.Where(x => x.Instance != null))
            {
                int count = plugin.Instance.Config.Count(pair => hasCustomDrawer(pair.Value));

                if (count > 0)
                {
                    this.Logger.LogInfo($"{plugin.Metadata.Name}: {count} custom drawer(s)");
                }
            }
        }

        private static bool hasCustomDrawer(ConfigEntryBase entry)
        {
            object[] tags = entry.Description?.Tags;

            return tags != null && tags.Any(tag => tag != null
                && tag.GetType().GetField("CustomDrawer")?.GetValue(tag) != null);
        }
    }
}
