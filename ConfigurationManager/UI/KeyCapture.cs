using System;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ConfigurationManager.UI
{
    /// <summary>次に押されたキーの組み合わせを受け取る</summary>
    internal sealed class KeyCapture
    {
        // 左クリックは取り消しに使うので割り当てられない
        private static readonly KeyCode[] keys =
            KeyboardShortcut.AllKeyCodes.Except(new[] { KeyCode.Mouse0, KeyCode.None }).Distinct().ToArray();

        private object owner;
        private Action<KeyboardShortcut> captured;
        private Action ended;

        public bool Active => this.owner != null;

        public bool IsOwner(object target)
        {
            return target != null && ReferenceEquals(this.owner, target);
        }

        public void Begin(object target, Action<KeyboardShortcut> onCaptured, Action onEnded)
        {
            this.Cancel();

            // ボタンが選ばれたままだと、Enter や Space がボタンの再クリックになってしまう
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            this.owner = target;
            this.captured = onCaptured;
            this.ended = onEnded;
        }

        public void Cancel()
        {
            Action callback = this.ended;

            this.owner = null;
            this.captured = null;
            this.ended = null;

            callback?.Invoke();
        }

        public void Tick()
        {
            if (!this.Active)
            {
                return;
            }

            // 修飾キーと一緒に押せるよう、離した瞬間に確定する
            foreach (KeyCode key in keys)
            {
                if (Input.GetKeyUp(key))
                {
                    KeyboardShortcut result = new KeyboardShortcut(key, keys.Where(Input.GetKey).ToArray());
                    Action<KeyboardShortcut> callback = this.captured;

                    callback(result);
                    this.Cancel();
                    return;
                }
            }
        }
    }
}
