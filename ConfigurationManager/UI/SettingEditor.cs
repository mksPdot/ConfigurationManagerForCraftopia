using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using ConfigurationManager.Utilities;
using OcModUi;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ConfigurationManager.UI
{
    /// <summary>
    /// 設定 1 つぶんの入力部品。型に合わせて <see cref="Create"/> が選ぶ
    /// </summary>
    internal sealed class SettingEditor
    {
        private readonly SettingEntryBase setting;
        private readonly SettingsWindow window;
        private readonly RectTransform parent;

        /// <summary>いまの値を部品へ映す</summary>
        private Action refresh = () => { };

        private SettingEditor(SettingEntryBase setting, SettingsWindow window, RectTransform parent)
        {
            this.setting = setting;
            this.window = window;
            this.parent = parent;
        }

        public static SettingEditor Create(SettingEntryBase setting, SettingsWindow window, RectTransform parent)
        {
            SettingEditor editor = new SettingEditor(setting, window, parent);
            editor.build();
            editor.Refresh();
            return editor;
        }

        public void Refresh()
        {
            this.refresh();
        }

        private void build()
        {
            Type type = this.setting.SettingType;

            if (this.setting.Button != null)
            {
                this.buildAction();
            }
            else if (this.setting.CustomDrawer != null)
            {
                ConfigEntryBase entry = (this.setting as ConfigSettingEntry)?.Entry;
                this.buildImgui(() => this.setting.CustomDrawer(entry));
            }
            else if (this.setting.ReadOnly == true)
            {
                this.buildReadOnly();
            }
            else if (this.setting.AcceptableValueRange.Key != null && this.tryBuildRange())
            {
                return;
            }
            else if (this.setting.AcceptableValues != null)
            {
                this.buildChoices(this.setting.AcceptableValues);
            }
            else if (ConfigurationManager.CustomDrawers.TryGetValue(type, out Action<SettingEntryBase> drawer))
            {
                this.buildImgui(() => drawer(this.setting));
            }
            else if (type == typeof(bool))
            {
                this.buildSwitch();
            }
            else if (type == typeof(KeyboardShortcut))
            {
                this.buildShortcut();
            }
            else if (type == typeof(Color))
            {
                this.buildColor();
            }
            else if (type == typeof(Vector2))
            {
                this.buildVector("XY", v => { Vector2 x = (Vector2)v; return new[] { x.x, x.y }; }, f => new Vector2(f[0], f[1]));
            }
            else if (type == typeof(Vector3))
            {
                this.buildVector("XYZ", v => { Vector3 x = (Vector3)v; return new[] { x.x, x.y, x.z }; }, f => new Vector3(f[0], f[1], f[2]));
            }
            else if (type == typeof(Vector4))
            {
                this.buildVector("XYZW", v => { Vector4 x = (Vector4)v; return new[] { x.x, x.y, x.z, x.w }; }, f => new Vector4(f[0], f[1], f[2], f[3]));
            }
            else if (type == typeof(Quaternion))
            {
                this.buildVector("XYZW", v => { Quaternion x = (Quaternion)v; return new[] { x.x, x.y, x.z, x.w }; }, f => new Quaternion(f[0], f[1], f[2], f[3]));
            }
            else if (type.IsEnum && type.IsDefined(typeof(FlagsAttribute), false))
            {
                this.buildFlags();
            }
            else if (type.IsEnum)
            {
                this.buildChoices(Enum.GetValues(type).Cast<object>().Distinct().ToArray());

                if (type == typeof(KeyCode))
                {
                    this.buildKeyCodeCapture();
                }
            }
            else
            {
                this.buildText();
            }
        }

        // ------------------------------------------------------------------
        // MOD が用意した描画
        // ------------------------------------------------------------------

        private void buildImgui(Action draw)
        {
            ImguiSlot slot = ImguiSlot.Create(this.parent, this.window.Viewport, this.setting.DispName, draw);

            slot.GaveUp += failed =>
            {
                TextMeshProUGUI message = UiKit.Label("Failed", failed.transform, UiText.DrawFailed, UiTheme.FontTiny, UiTheme.Danger);
                UiKit.Stretch(message.rectTransform);
            };

            this.window.Host.Add(slot);
        }

        // ------------------------------------------------------------------
        // 標準の部品
        // ------------------------------------------------------------------

        private void buildAction()
        {
            Button button = this.button(this.setting.GetButtonText(), -1f, out _);
            button.onClick.AddListener(() => this.window.RunButton(this.setting));
        }

        private void buildReadOnly()
        {
            TextMeshProUGUI label = this.label(string.Empty, UiTheme.TextSecondary);
            label.enableWordWrapping = true;
            UiKit.Size(label, preferredWidth: 0f, flexibleWidth: 1f);

            this.refresh = () => label.text = displayName(this.setting.Get());
        }

        private void buildSwitch()
        {
            Toggle toggle = UiKit.Switch("Switch", this.parent, (bool)this.setting.Get());
            UiKit.Size(toggle, 46f, 22f);
            toggle.onValueChanged.AddListener(on => this.apply(on));

            this.refresh = () => toggle.isOn = (bool)this.setting.Get();
        }

        private bool tryBuildRange()
        {
            Type type = this.setting.SettingType;

            if (!isNumeric(type))
            {
                return false;
            }

            double min = Convert.ToDouble(this.setting.AcceptableValueRange.Key, CultureInfo.InvariantCulture);
            double max = Convert.ToDouble(this.setting.AcceptableValueRange.Value, CultureInfo.InvariantCulture);

            if (!(min < max))
            {
                return false;
            }

            bool integer = isInteger(type);
            int decimals = integer ? 0 : Mathf.Clamp(3 - (int)Math.Floor(Math.Log10(max - min)), 0, 6);
            PercentStyle percent = this.percentStyle(min, max);

            Slider slider = UiKit.Slider("Slider", this.parent, 0f);
            slider.minValue = (float)min;
            slider.maxValue = (float)max;
            slider.wholeNumbers = integer;
            UiKit.Size(slider, preferredWidth: 0f, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);

            TMP_InputField field = this.field(76f);

            string format(double value)
            {
                switch (percent)
                {
                    case PercentStyle.AsIs: return number(value) + "%";
                    case PercentStyle.Ratio: return number(Math.Round((value - min) / (max - min) * 100d, 2)) + "%";
                    default: return number(value);
                }
            }

            slider.onValueChanged.AddListener(raw =>
            {
                double value = Math.Max(min, Math.Min(max, Math.Round((double)raw, decimals)));
                this.apply(Convert.ChangeType(value, type, CultureInfo.InvariantCulture));
                this.show(field, format(this.getNumber()));
            });

            this.onCommitted(field, text =>
            {
                double value = double.Parse(text.Replace("%", string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture);

                if (percent == PercentStyle.Ratio)
                {
                    value = min + ((max - min) * value / 100d);
                }

                if (double.IsNaN(value))
                {
                    throw new FormatException();
                }

                return Convert.ChangeType(Math.Max(min, Math.Min(max, value)), type, CultureInfo.InvariantCulture);
            });

            this.refresh = () =>
            {
                double value = this.getNumber();
                slider.SetValueWithoutNotify((float)value);
                this.show(field, format(value));
            };

            return true;
        }

        private double getNumber()
        {
            // float を直接 double にすると 0.1 が 0.10000000149 になるので、文字列を挟む
            return double.Parse(Convert.ToString(this.setting.Get(), CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private PercentStyle percentStyle(double min, double max)
        {
            if (this.setting.ShowRangeAsPercent != true)
            {
                return PercentStyle.None;
            }

            // 0-100 や 1-100 は値そのものがパーセントを表している
            return max == 100d && (min == 0d || min == 1d) ? PercentStyle.AsIs : PercentStyle.Ratio;
        }

        private void buildChoices(object[] values)
        {
            if (values.Length == 0)
            {
                throw new ArgumentException("The list of acceptable values is empty.");
            }

            string[] names = values.Select(displayName).ToArray();
            Button button = this.selector(out TextMeshProUGUI label);

            button.onClick.AddListener(() => this.window.Popup.Show(
                (RectTransform)button.transform,
                names,
                index => Equals(values[index], this.setting.Get()),
                index =>
                {
                    this.apply(values[index]);
                    this.Refresh();
                },
                keepOpen: false));

            this.refresh = () => label.text = displayName(this.setting.Get());
        }

        private void buildFlags()
        {
            Type type = this.setting.SettingType;

            // 0（なし）は全部外せば表せるので、選択肢には出さない
            object[] values = Enum.GetValues(type).Cast<object>().Distinct().Where(x => bits(x) != 0).ToArray();
            string[] names = values.Select(displayName).ToArray();
            Button button = this.selector(out TextMeshProUGUI label);

            bool isOn(int index)
            {
                ulong flag = bits(values[index]);
                return (bits(this.setting.Get()) & flag) == flag;
            }

            button.onClick.AddListener(() => this.window.Popup.Show(
                (RectTransform)button.transform,
                names,
                isOn,
                index =>
                {
                    ulong flag = bits(values[index]);
                    ulong current = bits(this.setting.Get());
                    this.apply(Enum.ToObject(type, isOn(index) ? current & ~flag : current | flag));
                    this.Refresh();
                },
                keepOpen: true));

            this.refresh = () => label.text = bits(this.setting.Get()) == 0 ? UiText.NothingSelected : this.setting.Get().ToString();
        }

        private void buildShortcut()
        {
            Button button = this.button(string.Empty, -1f, out TextMeshProUGUI label);
            Button clear = this.button(UiText.Clear, 54f, out _);

            button.onClick.AddListener(() => this.toggleCapture(shortcut => this.apply(shortcut)));
            clear.onClick.AddListener(() =>
            {
                this.cancelCapture();
                this.apply(KeyboardShortcut.Empty);
                this.Refresh();
            });

            this.refresh = () =>
            {
                bool capturing = this.window.Capture.IsOwner(this);
                KeyboardShortcut value = (KeyboardShortcut)this.setting.Get();

                label.text = capturing ? UiText.PressKey
                    : value.MainKey == KeyCode.None ? UiText.NoKey
                    : value.ToString();
                label.color = capturing ? UiTheme.Accent : UiTheme.TextPrimary;
            };
        }

        /// <summary>KeyCode は選択肢が 300 以上あるので、押して選ぶこともできるようにする</summary>
        private void buildKeyCodeCapture()
        {
            Action refreshList = this.refresh;
            Button button = this.button(UiText.AssignKey, 74f, out TextMeshProUGUI label);

            button.onClick.AddListener(() => this.toggleCapture(shortcut => this.apply(shortcut.MainKey)));

            this.refresh = () =>
            {
                refreshList();
                label.text = this.window.Capture.IsOwner(this) ? "…" : UiText.AssignKey;
            };
        }

        private void toggleCapture(Action<KeyboardShortcut> captured)
        {
            if (this.window.Capture.IsOwner(this))
            {
                this.cancelCapture();
                return;
            }

            this.window.Capture.Begin(this, captured, this.Refresh);
            this.Refresh();
        }

        private void cancelCapture()
        {
            if (this.window.Capture.IsOwner(this))
            {
                this.window.Capture.Cancel();
            }
        }

        private void buildColor()
        {
            RectTransform column = UiKit.Node("Color", this.parent);
            UiKit.Size(column, preferredWidth: 0f, flexibleWidth: 1f);
            UiKit.Vertical(column, null, 2f);

            RectTransform top = this.line(column, UiTheme.ControlHeight);
            Image swatch = UiKit.Panel("Swatch", top, Color.white, 5, raycast: false);
            UiKit.Size(swatch, 54f, 22f);

            TMP_InputField hex = UiKit.InputField("Hex", top, string.Empty, UiTheme.FontSmall);
            UiKit.Size(hex, preferredWidth: 0f, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);

            this.onCommitted(hex, text =>
            {
                if (!text.StartsWith("#", StringComparison.Ordinal))
                {
                    text = "#" + text;
                }

                return ColorUtility.TryParseHtmlString(text, out Color parsed) ? parsed : throw new FormatException();
            });

            Slider[] sliders = new Slider[4];
            TextMeshProUGUI[] values = new TextMeshProUGUI[4];

            for (int i = 0; i < 4; i++)
            {
                int channel = i;
                RectTransform row = this.line(column, 22f);

                UiKit.Size(UiKit.Label("Channel", row, "RGBA"[i].ToString(), UiTheme.FontSmall, UiTheme.TextSecondary), 14f, 20f);

                sliders[i] = UiKit.Slider("Slider", row, 0f);
                UiKit.Size(sliders[i], preferredWidth: 0f, preferredHeight: 20f, flexibleWidth: 1f);
                sliders[i].onValueChanged.AddListener(value =>
                {
                    Color color = (Color)this.setting.Get();
                    color[channel] = value;
                    this.apply(color);
                    this.Refresh();
                });

                values[i] = UiKit.Label("Value", row, string.Empty, UiTheme.FontTiny, UiTheme.TextSecondary, TextAlignmentOptions.MidlineRight);
                UiKit.Size(values[i], 36f, 20f);
            }

            this.refresh = () =>
            {
                Color color = (Color)this.setting.Get();
                swatch.color = color;
                this.show(hex, "#" + ColorUtility.ToHtmlStringRGBA(color));

                for (int i = 0; i < 4; i++)
                {
                    sliders[i].SetValueWithoutNotify(color[i]);
                    values[i].text = color[i].ToString("0.00", CultureInfo.InvariantCulture);
                }
            };
        }

        private void buildVector(string axes, Func<object, float[]> split, Func<float[], object> join)
        {
            TMP_InputField[] fields = new TMP_InputField[axes.Length];

            for (int i = 0; i < axes.Length; i++)
            {
                int axis = i;
                UiKit.Size(this.label(axes[i].ToString(), UiTheme.TextSecondary), 12f, UiTheme.ControlHeight);

                fields[i] = this.field(-1f);

                // 触った軸だけを書き換え、他の軸の細かい桁はそのまま残す
                this.onCommitted(fields[i], text =>
                {
                    float[] parts = split(this.setting.Get());
                    parts[axis] = float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                    return join(parts);
                });
            }

            this.refresh = () =>
            {
                float[] parts = split(this.setting.Get());

                for (int i = 0; i < fields.Length; i++)
                {
                    this.show(fields[i], parts[i].ToString("R", CultureInfo.InvariantCulture));
                }
            };
        }

        private void buildText()
        {
            Type type = this.setting.SettingType;
            Func<object, string> toText = this.setting.ObjToStr;
            Func<string, object> toValue = this.setting.StrToObj;

            if (toText == null || toValue == null)
            {
                if (type != typeof(string) && !typeof(IConvertible).IsAssignableFrom(type))
                {
                    this.buildReadOnly();
                    return;
                }

                toText = value => Convert.ToString(value, CultureInfo.InvariantCulture);
                toValue = text => Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            }

            TMP_InputField field = this.field(-1f);
            this.onCommitted(field, toValue);

            this.refresh = () =>
            {
                object value = this.setting.Get();
                this.show(field, value == null ? string.Empty : toText(value));
            };
        }

        // ------------------------------------------------------------------
        // 値の受け渡し
        // ------------------------------------------------------------------

        private void apply(object value)
        {
            this.window.Apply(this.setting, value);
        }

        /// <summary>打ち終わってから確定する。途中の「-」や空欄を値として扱わないため</summary>
        private void onCommitted(TMP_InputField field, Func<string, object> parse)
        {
            field.onEndEdit.AddListener(text =>
            {
                // 触っていない欄を書き戻すと、表示で丸めた桁が値に入ってしまう
                if (this.shown.TryGetValue(field, out string before) && before == text)
                {
                    return;
                }

                // 日本語入力のまま打った全角の数字も受け付ける
                string source = this.setting.SettingType == typeof(string) ? text : text.Normalize(NormalizationForm.FormKC).Trim();

                try
                {
                    this.apply(parse(source));
                }
                catch (Exception)
                {
                    this.window.ShowError(UiText.InvalidValue(text));
                }

                this.shown.Remove(field);
                this.Refresh();
            });
        }

        /// <summary>入力欄ごとの、最後に映した文字</summary>
        private readonly Dictionary<TMP_InputField, string> shown = new Dictionary<TMP_InputField, string>();

        private void show(TMP_InputField field, string text)
        {
            // 打っている最中の欄は書き換えない
            if (field.isFocused && this.shown.ContainsKey(field))
            {
                return;
            }

            field.SetTextWithoutNotify(text);
            this.shown[field] = field.text;
        }

        // ------------------------------------------------------------------
        // 小物
        // ------------------------------------------------------------------

        private RectTransform line(Transform target, float height)
        {
            RectTransform row = UiKit.Node("Line", target);
            UiKit.Size(row, preferredHeight: height);
            UiKit.Horizontal(row, null, 8f);
            return row;
        }

        private TextMeshProUGUI label(string text, Color color)
        {
            return UiKit.Label("Label", this.parent, text, UiTheme.FontSmall, color);
        }

        /// <param name="width">負なら余りいっぱいに広げる</param>
        private TMP_InputField field(float width)
        {
            TMP_InputField field = UiKit.InputField("Field", this.parent, string.Empty, UiTheme.FontSmall);
            this.sized(field, width);
            return field;
        }

        private Button button(string text, float width, out TextMeshProUGUI label)
        {
            Button button = UiKit.Button("Button", this.parent, text, UiTheme.FontSmall, UiTheme.ButtonBack, UiTheme.TextPrimary, 5);
            this.sized(button, width);
            label = button.GetComponentInChildren<TextMeshProUGUI>();
            return button;
        }

        private Button selector(out TextMeshProUGUI label)
        {
            Button button = this.button(string.Empty, -1f, out label);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.offsetMin = new Vector2(10f, 0f);
            label.rectTransform.offsetMax = new Vector2(-24f, 0f);

            // 三角はフォントに無いことがあるので、図形を回して作る
            Image mark = UiKit.Panel("Mark", button.transform, UiTheme.TextSecondary, raycast: false);
            RectTransform rect = mark.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(6f, 6f);
            rect.anchoredPosition = new Vector2(-13f, 0f);
            rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return button;
        }

        private void sized(UnityEngine.Component target, float width)
        {
            if (width < 0f)
            {
                UiKit.Size(target, preferredWidth: 0f, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);
            }
            else
            {
                UiKit.Size(target, width, UiTheme.ControlHeight);
            }
        }

        private static string number(double value)
        {
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        private static ulong bits(object value)
        {
            return Enum.GetUnderlyingType(value.GetType()) == typeof(ulong)
                ? Convert.ToUInt64(value)
                : unchecked((ulong)Convert.ToInt64(value));
        }

        private static bool isInteger(Type type)
        {
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                    return !type.IsEnum;
                default:
                    return false;
            }
        }

        private static bool isNumeric(Type type)
        {
            return isInteger(type) || type == typeof(float) || type == typeof(double) || type == typeof(decimal);
        }

        private static string displayName(object value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            if (value is Enum)
            {
                DescriptionAttribute attribute = value.GetType().GetMember(value.ToString()).FirstOrDefault()?
                    .GetCustomAttributes(typeof(DescriptionAttribute), false).Cast<DescriptionAttribute>().FirstOrDefault();

                return attribute != null ? attribute.Description : value.ToString().ToProperCase();
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private enum PercentStyle
        {
            None,

            /// <summary>値そのものに % を付ける</summary>
            AsIs,

            /// <summary>範囲の中での割合を出す</summary>
            Ratio,
        }
    }
}
