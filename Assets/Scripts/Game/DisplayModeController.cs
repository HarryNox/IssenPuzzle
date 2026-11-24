using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// 設定の「フルスクリーン」を画面に反映する。ON はフルスクリーン（ボーダーレス、画面の解像度のまま）、
    /// OFF は 16:9 のウィンドウ（画面に収まる大きさ。1920x1080 → 1600x900 → 1280x720 → 960x540 の順で探す）。
    /// 画面の比率が 16:9 でなくても、レイアウトは 1920x1080 の枠が中央に収まる（GameRoot の CanvasScaler）。
    /// エディタでは Game ビューを変えないよう、求めた値を覚えるだけにする。
    /// </summary>
    public sealed class DisplayModeController : MonoBehaviour
    {
        private static readonly Vector2Int[] WindowSizes =
        {
            new Vector2Int(1920, 1080),
            new Vector2Int(1600, 900),
            new Vector2Int(1280, 720),
            new Vector2Int(960, 540),
        };

        private GameSettings _settings;
        private bool _applied;

        /// <summary>最後に求めた表示モード（テスト・確認用）。</summary>
        public FullScreenMode RequestedMode { get; private set; }
        public Vector2Int RequestedSize { get; private set; }

        public void Init(GameSettings settings)
        {
            if (_settings != null) _settings.Changed -= Apply;
            _settings = settings;
            _settings.Changed += Apply;
            _applied = false;
            Apply();
        }

        private void OnDestroy()
        {
            if (_settings != null) _settings.Changed -= Apply;
        }

        public void Apply()
        {
            var mode = _settings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (_applied && mode == RequestedMode) return; // 音量などほかの設定の変更では触らない
            _applied = true;
            RequestedMode = mode;

            var display = Screen.currentResolution;
            if (mode == FullScreenMode.Windowed)
            {
                RequestedSize = WindowSizes[WindowSizes.Length - 1];
                foreach (var s in WindowSizes)
                {
                    // タイトルバー・Dock・タスクバーの分を空けて収まる大きさ
                    if (s.x <= display.width * 0.9f && s.y <= display.height * 0.85f)
                    {
                        RequestedSize = s;
                        break;
                    }
                }
            }
            else
            {
                RequestedSize = new Vector2Int(display.width, display.height);
            }

            if (Application.isEditor) return;
            Screen.SetResolution(RequestedSize.x, RequestedSize.y, mode);
        }
    }
}
