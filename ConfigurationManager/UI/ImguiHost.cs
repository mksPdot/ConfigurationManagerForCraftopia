using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConfigurationManager.UI
{
    /// <summary>
    /// <see cref="ImguiSlot"/> の位置に、MOD が登録した IMGUI の描画処理を重ねる。
    ///
    /// IMGUI は常に uGUI より手前に出るため、ドロップダウンなどを重ねる間は
    /// <see cref="Suspended"/> を立てて引っ込めること。
    /// Canvas と同じ GameObject に付けると、ウィンドウを閉じている間は動かない
    /// </summary>
    internal sealed class ImguiHost : MonoBehaviour
    {
        /// <summary>高さを測るために渡す、十分に大きい高さ</summary>
        private const float MeasureHeight = 2000f;

        private static readonly Vector3[] corners = new Vector3[4];

        private readonly List<ImguiSlot> slots = new List<ImguiSlot>();
        private readonly List<ImguiSlot> visible = new List<ImguiSlot>();

        private Canvas canvas;
        private bool layoutReady;

        public bool Suspended { get; set; }

        /// <summary>IMGUI の入力欄にフォーカスがあるか</summary>
        public bool HasKeyboardFocus { get; private set; }

        public void Setup(Canvas owner)
        {
            this.canvas = owner;
        }

        public void Add(ImguiSlot slot)
        {
            this.slots.Add(slot);
        }

        public void Clear()
        {
            this.slots.Clear();
            this.visible.Clear();
            this.layoutReady = false;
        }

        private void OnDisable()
        {
            this.HasKeyboardFocus = false;
            this.layoutReady = false;
        }

        private void OnGUI()
        {
            if (this.canvas == null || this.Suspended)
            {
                this.HasKeyboardFocus = false;
                this.layoutReady = false;
                return;
            }

            // IMGUI は Layout とその後のイベントで同じ部品が並ぶ前提なので、
            // 描く対象は Layout のときにだけ決め直す
            if (Event.current.type == EventType.Layout)
            {
                this.layoutReady = false;
                this.collectVisible();
            }
            else if (!this.layoutReady)
            {
                return;
            }

            GUISkin skin = GUI.skin;
            Matrix4x4 matrix = GUI.matrix;
            float scale = this.canvas.scaleFactor;

            GUI.skin = ImguiSkin.Get(skin);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            foreach (ImguiSlot slot in this.visible)
            {
                if (slot != null)
                {
                    this.drawSlot(slot, scale);
                }
            }

            GUI.matrix = matrix;
            GUI.skin = skin;

            // IMGUI は外側をクリックしても入力欄のフォーカスを手放さないので、こちらで外す
            Event current = Event.current;

            if (current.type == EventType.MouseDown || (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape))
            {
                GUIUtility.keyboardControl = 0;
            }

            this.layoutReady = true;
            this.HasKeyboardFocus = GUIUtility.keyboardControl != 0;
        }

        private void collectVisible()
        {
            this.slots.RemoveAll(slot => slot == null);
            this.visible.Clear();

            foreach (ImguiSlot slot in this.slots)
            {
                if (slot.isActiveAndEnabled && !slot.Disabled && toGui(slot.Rect, 1f).Overlaps(toGui(slot.Clip, 1f)))
                {
                    this.visible.Add(slot);
                }
            }
        }

        private void drawSlot(ImguiSlot slot, float scale)
        {
            Rect full = toGui(slot.Rect, scale);
            Rect clipped = intersect(full, toGui(slot.Clip, scale));

            Color color = GUI.color;
            Color background = GUI.backgroundColor;
            Color content = GUI.contentColor;
            bool enabled = GUI.enabled;

            try
            {
                GUI.BeginGroup(clipped);
                GUILayout.BeginArea(new Rect(full.x - clipped.x, full.y - clipped.y, full.width, MeasureHeight));

                // 元の設定画面では横並びの中で呼ばれていたので、それに合わせる
                GUILayout.BeginHorizontal(GUILayout.ExpandHeight(false));
                slot.Draw();
                GUILayout.EndHorizontal();

                if (Event.current.type == EventType.Repaint)
                {
                    slot.ReportHeight(GUILayoutUtility.GetLastRect().height);
                }

                GUILayout.EndArea();
                GUI.EndGroup();
            }
            catch (ExitGUIException)
            {
                this.layoutReady = false;
                throw;
            }
            catch (Exception ex)
            {
                this.layoutReady = false;
                slot.ReportFailure(ex);

                // Begin / End の対応が崩れているので、このイベントの残りは捨てる。
                // 後始末は Unity が行い、次の Layout から描き直しになる
                GUIUtility.ExitGUI();
            }
            finally
            {
                GUI.color = color;
                GUI.backgroundColor = background;
                GUI.contentColor = content;
                GUI.enabled = enabled;
            }
        }

        /// <summary>Overlay の Canvas ではワールド座標がそのまま画面のピクセルになる</summary>
        private static Rect toGui(RectTransform target, float scale)
        {
            target.GetWorldCorners(corners);

            return Rect.MinMaxRect(
                corners[0].x / scale,
                (Screen.height - corners[1].y) / scale,
                corners[2].x / scale,
                (Screen.height - corners[0].y) / scale);
        }

        private static Rect intersect(Rect a, Rect b)
        {
            float xMin = Mathf.Max(a.xMin, b.xMin);
            float yMin = Mathf.Max(a.yMin, b.yMin);

            return Rect.MinMaxRect(
                xMin,
                yMin,
                Mathf.Max(xMin, Mathf.Min(a.xMax, b.xMax)),
                Mathf.Max(yMin, Mathf.Min(a.yMax, b.yMax)));
        }
    }
}
