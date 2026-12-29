using System;
using OcModUi;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ConfigurationManager.UI
{
    /// <summary>取り返しのつかない操作の前に出す確認</summary>
    internal sealed class ConfirmDialog
    {
        private readonly RectTransform root;
        private readonly Action<bool> openChanged;

        private GameObject screen;

        public ConfirmDialog(RectTransform root, Action<bool> openChanged)
        {
            this.root = root;
            this.openChanged = openChanged;
        }

        public bool IsOpen => this.screen != null;

        public void Show(string message, string acceptText, Action accepted)
        {
            this.Close();

            // 後ろを触れないように全体を覆う
            Image back = UiKit.Panel("ConfirmScreen", this.root, new Color(0f, 0f, 0f, 0.55f));
            UiKit.Stretch(back.rectTransform);
            this.screen = back.gameObject;

            Image frame = UiKit.Panel("Confirm", back.transform, UiTheme.ButtonHover, 9);
            frame.rectTransform.sizeDelta = new Vector2(500f, 170f);

            Image panel = UiKit.Panel("Body", frame.transform, UiTheme.HeaderBack, 8);
            UiKit.Stretch(panel.rectTransform, 1f);
            UiKit.Vertical(panel.rectTransform, new RectOffset(22, 22, 18, 16), 12f);

            TextMeshProUGUI text = UiKit.Label("Message", panel.transform, message, UiTheme.FontBody, UiTheme.TextPrimary);
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Overflow;
            UiKit.Size(text, flexibleHeight: 1f);

            RectTransform buttons = UiKit.Node("Buttons", panel.transform);
            UiKit.Size(buttons, preferredHeight: 32f);
            UiKit.Horizontal(buttons, null, 10f);
            UiKit.Spacer(buttons, height: 1f);

            Button cancel = UiKit.Button("Cancel", buttons, UiText.Cancel, UiTheme.FontSmall, UiTheme.ButtonBack, UiTheme.TextPrimary, 5);
            UiKit.Size(cancel, 110f, 30f);
            cancel.onClick.AddListener(this.Close);

            Button accept = UiKit.Button("Accept", buttons, acceptText, UiTheme.FontSmall, UiTheme.Danger, UiTheme.TextOnAccent, 5);
            UiKit.Size(accept, 130f, 30f);
            accept.onClick.AddListener(() =>
            {
                this.Close();
                accepted();
            });

            this.openChanged(true);
        }

        public void Close()
        {
            if (this.screen == null)
            {
                return;
            }

            this.screen.SetActive(false);
            UnityEngine.Object.Destroy(this.screen);
            this.screen = null;
            this.openChanged(false);
        }
    }
}
