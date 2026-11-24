using System;
using LineBattle.Core;
using UnityEngine;

namespace LineBattle.Game
{
    [Serializable]
    public sealed class TutorialStep
    {
        [TextArea(2, 6)] public string message = "";

        [Tooltip("Next = 「次へ」で進む / DrawLine = 練習盤面に線を1本引くと進む / TapForChain = 連鎖が起きる盤面で、光っているマスを押すと進む")]
        public TutorialAction action = TutorialAction.Next;

        public TutorialStep() { }

        public TutorialStep(TutorialAction action, string message)
        {
            this.action = action;
            this.message = message;
        }
    }

    /// <summary>
    /// モードごとのチュートリアルの案内文と進め方。Assets/Settings/Tutorial.asset を Inspector で書き換えると反映される。
    /// 盤面（練習用・連鎖用）は TutorialBoards の決まった盤面を使う。
    /// </summary>
    [CreateAssetMenu(menuName = "LineBattle/Tutorial", fileName = "Tutorial")]
    public sealed class TutorialConfig : ScriptableObject
    {
        private const string DrawLineText = "盤面の上でマウスを押したまま動かし、離すと線を引けます。線に重なったブロックが消えます。線を1本引いてみましょう。";
        private const string FallText = "消えた所には上のブロックが落ち、上から新しいブロックが補充されます。";
        private const string ChainText = "落ちたブロックが縦か横に同じ色で3つ以上並ぶと消えて「連鎖」になります。光っているマスを押してすぐ離してみましょう。";

        [Header("スコアアタック")]
        public TutorialStep[] scoreAttackSteps =
        {
            new TutorialStep(TutorialAction.DrawLine, DrawLineText),
            new TutorialStep(TutorialAction.Next, FallText),
            new TutorialStep(TutorialAction.TapForChain, ChainText),
            new TutorialStep(TutorialAction.Next, "（線で消した数＋連鎖で消した数）×連鎖倍率がスコアになります。決められた本数の線を引き終わるまでに、できるだけ高いスコアを目指しましょう。"),
        };

        [Header("バトル")]
        public TutorialStep[] battleSteps =
        {
            new TutorialStep(TutorialAction.DrawLine, DrawLineText),
            new TutorialStep(TutorialAction.Next, FallText),
            new TutorialStep(TutorialAction.TapForChain, ChainText),
            new TutorialStep(TutorialAction.Next, "（線で消した数＋連鎖で消した数）×連鎖倍率が敵へのダメージになります。敵の「あと○」が0になると攻撃してきます。敵6体を倒すとクリアです。"),
        };

        public TutorialStep[] Steps(GameMode mode) => mode == GameMode.Battle ? battleSteps : scoreAttackSteps;
    }
}
