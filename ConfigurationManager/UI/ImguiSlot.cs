using System;
using OcModUi;
using UnityEngine;
using UnityEngine.UI;

namespace ConfigurationManager.UI
{
    /// <summary>
    /// uGUI の行の中に空けた、IMGUI を描くための場所。
    /// 実際に描くのは <see cref="ImguiHost"/>
    /// </summary>
    internal sealed class ImguiSlot : MonoBehaviour
    {
        /// <summary>続けてこの回数失敗したら、以後は描画しない</summary>
        private const int MaxFailures = 3;

        private LayoutElement element;
        private Action draw;
        private int failures;

        public RectTransform Rect { get; private set; }

        /// <summary>はみ出しを切り取る枠。スクロール領域の Viewport を渡す</summary>
        public RectTransform Clip { get; private set; }

        public string Label { get; private set; }

        public bool Disabled => this.failures >= MaxFailures;

        /// <summary>描画を諦めたときに 1 度だけ呼ばれる</summary>
        public event Action<ImguiSlot> GaveUp;

        public static ImguiSlot Create(Transform parent, RectTransform clip, string label, Action draw)
        {
            RectTransform rect = UiKit.Node("ImguiSlot", parent);

            ImguiSlot slot = rect.gameObject.AddComponent<ImguiSlot>();
            slot.Rect = rect;
            slot.Clip = clip;
            slot.Label = label;
            slot.draw = draw;
            slot.element = UiKit.Size(rect, preferredHeight: UiTheme.ControlHeight, flexibleWidth: 1f);
            return slot;
        }

        public void Draw()
        {
            this.draw();
        }

        /// <summary>中身の実寸に行の高さを合わせる</summary>
        public void ReportHeight(float height)
        {
            this.failures = 0;

            height = Mathf.Max(Mathf.Ceil(height), UiTheme.ControlHeight);

            if (Mathf.Abs(this.element.preferredHeight - height) >= 1f)
            {
                UiKit.Size(this, preferredHeight: height);
            }
        }

        public void ReportFailure(Exception ex)
        {
            this.failures++;

            if (!this.Disabled)
            {
                return;
            }

            UiLog.Warn($"Custom drawer of '{this.Label}' failed repeatedly and was disabled: {ex}");
            this.GaveUp?.Invoke(this);
        }
    }
}
