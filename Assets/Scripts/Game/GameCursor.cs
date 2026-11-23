using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// ゲーム内カーソル。設定の「ゲーム内カーソルの適用」が ON で、Skin の cursor に画像が入っている時だけ、
    /// その画像をマウスカーソルにする。画像が空なら何もしない（OS のカーソルのまま）。
    /// 具体的な見た目・挙動は後で作り込む前提の最小限の配線。
    /// </summary>
    public sealed class GameCursor : MonoBehaviour
    {
        private GameSettings _settings;
        private SkinConfig _skin;

        /// <summary>今ゲーム内カーソルの画像を出しているか。</summary>
        public bool IsApplied { get; private set; }

        /// <summary>設定が ON か（画像の有無に関係なく、設定の値そのもの）。</summary>
        public bool Enabled => _settings != null && _settings.UseGameCursor;

        public void Init(GameSettings settings, SkinConfig skin)
        {
            if (_settings != null) _settings.Changed -= Apply;
            _settings = settings;
            _skin = skin;
            _settings.Changed += Apply;
            Apply();
        }

        private void OnDestroy()
        {
            if (_settings != null) _settings.Changed -= Apply;
            if (IsApplied) Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        public void Apply()
        {
            var tex = _skin != null ? _skin.cursor : null;
            if (Enabled && tex != null)
            {
                Cursor.SetCursor(tex, _skin.cursorHotspot, CursorMode.Auto);
                IsApplied = true;
            }
            else if (IsApplied)
            {
                // 自分で変えたカーソルだけ元に戻す
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                IsApplied = false;
            }
        }
    }
}
