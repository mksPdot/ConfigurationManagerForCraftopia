using System;
using System.Collections.Generic;
using OcModUi;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ConfigurationManager.UI
{
    /// <summary>ボタンの下（入りきらなければ上）に開く選択肢の一覧</summary>
    internal sealed class PopupList
    {
        private const float RowHeight = 28f;
        private const float Padding = 5f;
        private const float MaxHeight = 330f;
        private const float MinWidth = 180f;

        private readonly RectTransform root;
        private readonly Action<bool> openChanged;

        private RectTransform blocker;

        public PopupList(RectTransform root, Action<bool> openChanged)
        {
            this.root = root;
            this.openChanged = openChanged;
        }

        public bool IsOpen => this.blocker != null;

        /// <param name="anchor">開く位置の基準にする部品</param>
        /// <param name="items">選択肢</param>
        /// <param name="isSelected">選択中か</param>
        /// <param name="picked">選ばれたとき</param>
        /// <param name="keepOpen">選んでも閉じない（複数選択用）</param>
        public void Show(RectTransform anchor, IList<string> items, Func<int, bool> isSelected, Action<int> picked, bool keepOpen)
        {
            this.Close();

            // 外側のクリックを受け止めて閉じるための透明な板
            Image back = UiKit.Panel("PopupBlocker", this.root, Color.clear);
            UiKit.Stretch(back.rectTransform);
            this.blocker = back.rectTransform;

            Button close = back.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.onClick.AddListener(this.Close);

            Image frame = UiKit.Panel("Popup", this.blocker, UiTheme.ButtonHover, 7);
            this.place(frame.rectTransform, anchor, items.Count);

            Image panel = UiKit.Panel("Body", frame.transform, UiTheme.HeaderBack, 6);
            UiKit.Stretch(panel.rectTransform, 1f);

            RectTransform host = UiKit.Node("Host", panel.transform);
            UiKit.Stretch(host, Padding - 1f);

            VirtualList<string, Row> list = null;

            list = new VirtualList<string, Row>(
                host,
                RowHeight,
                0f,
                parent => new Row(parent, index =>
                {
                    picked(index);

                    if (keepOpen)
                    {
                        list.RefreshVisible();
                    }
                    else
                    {
                        this.Close();
                    }
                }),
                row => row.Rect,
                (row, item, index) => row.Bind(item, index, isSelected(index)));

            list.Items.AddRange(items);
            list.Refresh();

            for (int i = 0; i < items.Count; i++)
            {
                if (isSelected(i))
                {
                    list.ScrollTo(i);
                    break;
                }
            }

            this.openChanged(true);
        }

        public void Close()
        {
            if (this.blocker == null)
            {
                return;
            }

            this.blocker.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(this.blocker.gameObject);
            this.blocker = null;
            this.openChanged(false);
        }

        private void place(RectTransform frame, RectTransform anchor, int count)
        {
            const float Gap = 3f;

            Vector3[] corners = new Vector3[4];
            anchor.GetWorldCorners(corners);

            // 位置は root の座標系（中心が原点）で決める
            Vector2 bottomLeft = this.root.InverseTransformPoint(corners[0]);
            Vector2 topRight = this.root.InverseTransformPoint(corners[2]);
            Rect area = this.root.rect;

            float width = Mathf.Max(topRight.x - bottomLeft.x, MinWidth);
            float height = Mathf.Min((count * RowHeight) + (Padding * 2f), MaxHeight);
            float below = bottomLeft.y - Gap - area.yMin;
            float above = area.yMax - topRight.y - Gap;
            bool downward = below >= height || below >= above;

            height = Mathf.Min(height, Mathf.Max(downward ? below : above, RowHeight * 2f));

            frame.anchorMin = new Vector2(0.5f, 0.5f);
            frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0f, downward ? 1f : 0f);
            frame.sizeDelta = new Vector2(width, height);
            frame.anchoredPosition = new Vector2(
                Mathf.Clamp(bottomLeft.x, area.xMin, Mathf.Max(area.xMin, area.xMax - width)),
                downward ? bottomLeft.y - Gap : topRight.y + Gap) - area.center;
        }

        private sealed class Row
        {
            private readonly RowInteraction interaction;
            private readonly TextMeshProUGUI label;
            private int index;

            public Row(RectTransform parent, Action<int> clicked)
            {
                Image back = VirtualList<string, Row>.CreateRowBackground(parent, RowHeight, 4);
                this.Rect = back.rectTransform;

                this.label = UiKit.Label("Text", back.transform, string.Empty, UiTheme.FontSmall, UiTheme.TextPrimary);
                UiKit.Stretch(this.label.rectTransform);
                this.label.rectTransform.offsetMin = new Vector2(10f, 0f);
                this.label.rectTransform.offsetMax = new Vector2(-10f, 0f);

                this.interaction = back.gameObject.AddComponent<RowInteraction>();
                this.interaction.Setup(back, Color.clear, _ => clicked(this.index));
            }

            public RectTransform Rect { get; }

            public void Bind(string text, int newIndex, bool selected)
            {
                this.index = newIndex;
                this.label.text = text;
                this.interaction.SetSelected(selected);
            }
        }
    }
}
