using System;
using System.Collections;
using LineBattle.Core;
using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// ビルドした実行ファイルの起動確認用。起動引数に <c>-lbp-smoke</c> がある時だけ動き、
    /// タイトル → スコアアタック（チュートリアルなし）→ 1 本引く → 一時停止 → 再開 → タイトル、と進めてから終了する。
    /// 引数が無ければ何もしない（ふだんの起動・展示には影響しない）。
    /// </summary>
    public sealed class SmokeRunner : MonoBehaviour
    {
        public const string Flag = "-lbp-smoke";

        public static bool Requested() => Array.IndexOf(Environment.GetCommandLineArgs(), Flag) >= 0;

        private GameRoot _root;

        public void Init(GameRoot root) => _root = root;

        private IEnumerator Start()
        {
            Debug.Log("[LineBattle] smoke: start screen=" + _root.Current);
            yield return new WaitForSecondsRealtime(1f);
            _root.ShowDifficultySelect(GameMode.ScoreAttack);
            _root.StartMode(GameMode.ScoreAttack, Difficulty.Normal);
            yield return null;
            var play = _root.Play;
            var p = play.BoardToScreen(new Vec2(3.5f, 3.5f));
            play.BeginLine(p);
            play.EndLine(p);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (play.IsBusy && Time.realtimeSinceStartup < deadline) yield return null;
            Debug.Log($"[LineBattle] smoke: played turns={play.TurnsPlayed} score={_root.ScoreAttack.Session.Score} busy={play.IsBusy}");
            _root.Pause();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"[LineBattle] smoke: paused={_root.IsPaused} timeScale={Time.timeScale}");
            _root.Resume();
            _root.ShowTitle();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"[LineBattle] smoke: ok screen={_root.Current} resolution={Screen.width}x{Screen.height} mode={Screen.fullScreenMode}");
            Application.Quit();
        }
    }
}
