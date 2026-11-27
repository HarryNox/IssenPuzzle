using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// 起動時に必ずフルスクリーン（ボーダーレス、画面の解像度のまま）にする。サークルのランチャーから起動する前提なので切り替えは無い。
    /// 以前の版がウィンドウで保存した表示（Unity が覚えている画面モード）が残っていても上書きする。
    /// 画面の比率が 16:9 でなくても、レイアウトは 1920x1080 の枠が中央に収まる（GameRoot の CanvasScaler）。
    /// エディタでは Game ビューを変えないよう、求めた値を覚えるだけにする。
    /// </summary>
    public sealed class DisplayModeController : MonoBehaviour
    {
        /// <summary>最後に求めた表示モード（テスト・確認用）。</summary>
        public FullScreenMode RequestedMode { get; private set; }
        public Vector2Int RequestedSize { get; private set; }

        public void Apply()
        {
            var display = Screen.currentResolution;
            RequestedMode = FullScreenMode.FullScreenWindow;
            RequestedSize = new Vector2Int(display.width, display.height);
            if (Application.isEditor) return;
            Screen.SetResolution(RequestedSize.x, RequestedSize.y, RequestedMode);
        }
    }
}
