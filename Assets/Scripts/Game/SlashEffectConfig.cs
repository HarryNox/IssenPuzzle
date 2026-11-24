using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// ブロックを消す時の「斬る」演出の設定。Assets/Resources/SlashEffect.asset を編集する。
    /// 画像のスロットが空なら、コードで描いたドット調の仮の斬撃・火花を出す。
    /// 割れたブロックがずれて消える時間は GameConfig.clearTime を使う。
    /// </summary>
    [CreateAssetMenu(menuName = "LineBattle/Slash Effect Config", fileName = "SlashEffect")]
    public sealed class SlashEffectConfig : ScriptableObject
    {
        /// <summary>Resources から読む時の名前（Assets/Resources/SlashEffect.asset）。</summary>
        public const string ResourcePath = "SlashEffect";

        [Header("画像（空ならコードで描いたドットの仮演出。複数入れるとコマ送り。Filter Mode は Point にする）")]
        [Tooltip("線で斬る時の太刀筋。線の始点→終点いっぱいに横に伸ばして置き、斬撃の時間で先頭から順にコマを送る")]
        public Sprite[] slashFrames;
        [Tooltip("連鎖で消える時、1マスごとの斜めの一閃。空なら slashFrames を使う")]
        public Sprite[] cutFrames;
        [Tooltip("割れる瞬間の火花。斬った所に置き、火花の時間でコマを送る")]
        public Sprite[] sparkFrames;

        [Header("画像の大きさ（px。1920x1080 の画面での大きさ）")]
        [Min(1f)] public float slashSpriteThickness = 96f;
        [Min(1f)] public float cutSpriteThickness = 64f;
        [Min(1f)] public float sparkSpriteSize = 96f;

        [Header("ドット（コードで描く仮演出）")]
        [Tooltip("1ドットの大きさ（px）。ゲームの4倍表示に合わせて 4")]
        [Min(1)] public int dotSize = 4;
        [Tooltip("太刀筋の先頭の太さの半分（ドット）")]
        [Min(0.5f)] public float slashHalfWidth = 3.5f;
        public Color slashCoreColor = Color.white;
        public Color slashEdgeColor = new Color(0.62f, 0.9f, 1f, 1f);
        public Color sparkColor = Color.white;
        public Color sparkFadeColor = new Color(1f, 0.9f, 0.5f, 1f);
        [Tooltip("1マス斬るごとに散る火花の数")]
        [Min(0)] public int sparksPerCut = 6;
        [Tooltip("火花の速さ（ドット/秒）の最小と最大")]
        public Vector2 sparkSpeed = new Vector2(30f, 75f);

        [Header("割れ方（px）")]
        [Tooltip("割れた2つが、斬った向きにそって反対へずれる距離")]
        [Min(0f)] public float splitSlide = 28f;
        [Tooltip("割れた2つが、斬った線から離れる距離")]
        [Min(0f)] public float splitGap = 12f;

        [Header("時間（秒）")]
        [Tooltip("線の太刀筋が始点から終点まで走る時間。ブロックは太刀筋が通った時に割れる")]
        [Min(0f)] public float slashTime = 0.12f;
        [Tooltip("太刀筋の尻尾が先頭を追いかける遅れ（slashTime に対する割合）")]
        [Min(0f)] public float slashTrail = 0.4f;
        [Tooltip("連鎖の一閃が1マスを走る時間（真ん中を通った時に割れる）")]
        [Min(0f)] public float cutTime = 0.08f;
        [Tooltip("火花が消えるまでの時間")]
        [Min(0f)] public float sparkLife = 0.22f;

        /// <summary>テストなどで差し替える時に入れる。null なら Resources の SlashEffect.asset（無ければ初期値）。</summary>
        public static SlashEffectConfig Override { get; set; }

        private static SlashEffectConfig _loaded;

        public static SlashEffectConfig Current
        {
            get
            {
                if (Override != null) return Override;
                if (_loaded == null)
                {
                    _loaded = Resources.Load<SlashEffectConfig>(ResourcePath);
                    if (_loaded == null)
                    {
                        _loaded = CreateInstance<SlashEffectConfig>();
                        _loaded.hideFlags = HideFlags.DontSave;
                    }
                }
                return _loaded;
            }
        }

        public Sprite[] CutFramesOrSlash => cutFrames != null && cutFrames.Length > 0 ? cutFrames : slashFrames;

        /// <summary>演出時間をすべて同じにする（テスト用）。</summary>
        public void SetAllTimes(float seconds)
        {
            slashTime = cutTime = sparkLife = seconds;
        }
    }
}
