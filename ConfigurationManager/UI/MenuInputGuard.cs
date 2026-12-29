using System.Reflection;
using HarmonyLib;
using Oc;
using Oc.OcInput;
using OcModUi;
using UnityEngine;
using Cursor = UnityEngine.Cursor;

namespace ConfigurationManager.UI
{
    /// <summary>
    /// 設定画面を開いている間だけ、ゲームの操作を止めてカーソルを出す。
    ///
    /// 設定画面はタイトルや持ち物画面の上でも開けるため、閉じたときに
    /// 無条件で操作を戻すと、カーソルが消えたりキャラが動いたりする。
    /// ゲーム側のいまの状態を見て、戻してよいものだけを戻す
    /// </summary>
    internal sealed class MenuInputGuard
    {
        private static readonly FieldInfo inGameField = AccessTools.Field(typeof(OcInputTrack), "_inGame");
        private static readonly FieldInfo menuEnabledField = AccessTools.Field(typeof(OcInputTrack), "_enableMenuControll");

        private bool menuWasEnabled;
        private bool typing;
        private CursorLockMode previousLock;
        private bool previousVisible;

        public bool Active { get; private set; }

        public void Open()
        {
            if (this.Active)
            {
                return;
            }

            this.Active = true;
            this.previousLock = Cursor.lockState;
            this.previousVisible = Cursor.visible;

            OcInputTrack input = SingletonMonoBehaviour<OcInputTrack>.Inst;
            this.menuWasEnabled = input != null && read(menuEnabledField, input, true);

            this.Hold(false);
        }

        /// <summary>
        /// ゲーム側が操作とカーソルを握り直してくるので、開いている間は毎フレーム呼ぶ
        /// </summary>
        /// <param name="imguiTyping">IMGUI の入力欄に文字を打っているか</param>
        public void Hold(bool imguiTyping)
        {
            if (!this.Active)
            {
                return;
            }

            HotkeySuppressPatch.Allow = false;

            OcInputTrack input = SingletonMonoBehaviour<OcInputTrack>.Inst;

            if (input != null)
            {
                this.setTyping(input, imguiTyping);
                input.DisablePlayerControll();
                input.DisableMenuControll();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            if (!this.Active)
            {
                return;
            }

            this.Active = false;
            HotkeySuppressPatch.Allow = true;
            TextInputFocus.ReleaseAll();

            OcInputTrack input = SingletonMonoBehaviour<OcInputTrack>.Inst;

            if (input == null)
            {
                Cursor.lockState = this.previousLock;
                Cursor.visible = this.previousVisible;
                return;
            }

            this.setTyping(input, false);

            // 入力欄を手放すと操作が戻ることがあるため、いったん止めてから戻し直す
            input.DisablePlayerControll();
            input.DisableMenuControll();

            bool playing = read(inGameField, input, OcPlMng.LocalPl != null) && !input.ShowingUI;

            if (playing)
            {
                input.EnablePlayerControll();
            }

            if (playing || this.menuWasEnabled)
            {
                input.EnableMenuControll();
            }

            // 名前と違い、場面に合わせてカーソルを出し入れするだけの処理
            input.OnHideDebugPanel();
        }

        /// <summary>ゲームの更新で名前が変わっていたら fallback を返す</summary>
        private static bool read(FieldInfo field, OcInputTrack input, bool fallback)
        {
            return field == null ? fallback : (bool)field.GetValue(input);
        }

        /// <summary>
        /// uGUI の入力欄は TextInputFocus が面倒を見るが、IMGUI の入力欄は対象外なので
        /// ここで伝える。伝えないと Enter でゲームのチャットが開く
        /// </summary>
        private void setTyping(OcInputTrack input, bool value)
        {
            if (this.typing == value)
            {
                return;
            }

            this.typing = value;

            if (value)
            {
                input.OnTextInputStart(null);
            }
            else
            {
                input.OnTextInputEnd();
            }
        }
    }
}
