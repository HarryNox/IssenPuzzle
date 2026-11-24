using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    public enum CharacterPose
    {
        Idle,
        Attack,
        Damaged,
        Clear,
        GameOver,
    }

    /// <summary>
    /// 自機のキャラの表示。後ろにボール（ball。空なら描かない）、前にポーズの画像を、同じ倍率で重ねる。
    /// ドット絵がにじまないよう、決めた大きさ（box）に収まる最大の整数倍で表示する（box より大きい画像は、比率を保って縮める）。
    /// </summary>
    public sealed class CharacterView
    {
        private readonly Vector2 _center;
        private readonly Vector2 _box;
        private readonly Color? _fallback;
        private readonly float _fallbackSize;
        private CharacterSprites _character;
        private Vector2 _offset;

        public Image Body { get; }
        public Image Ball { get; }
        public CharacterPose Pose { get; private set; }

        /// <param name="fallback">画像が無い時に出す四角の色（null なら何も描かない）。</param>
        public CharacterView(string name, Transform parent, float x, float y, Vector2 box,
            Color? fallback = null, float fallbackSize = 0f, bool raycast = false)
        {
            _center = new Vector2(x, y);
            _box = box;
            _fallback = fallback;
            _fallbackSize = fallbackSize;
            Ball = UIFactory.CreateSkinImage(name + "Ball", parent, null, x, y, box.x, box.y);
            Body = UIFactory.CreateImage(name, parent, null, Color.white, x, y, box.x, box.y, raycast);
            Show(null, CharacterPose.Idle);
        }

        /// <summary>キャラとポーズを変える。キャラが null なら画像なしとして扱う。</summary>
        public void Show(CharacterSprites character, CharacterPose pose)
        {
            _character = character;
            SetPose(pose);
        }

        public void SetPose(CharacterPose pose)
        {
            Pose = pose;
            var sprite = _character != null ? _character.PoseSprite(pose) : null;
            UIFactory.SetSprite(Body, sprite, _fallback ?? Color.clear);
            Body.enabled = sprite != null || _fallback.HasValue;
            Body.rectTransform.sizeDelta = sprite != null ? PixelSize(sprite, _box) : Vector2.one * _fallbackSize;

            var ball = _character != null ? _character.ball : null;
            Ball.sprite = ball;
            Ball.enabled = ball != null;
            if (ball != null) Ball.rectTransform.sizeDelta = PixelSize(ball, _box);
            Apply();
        }

        /// <summary>元の位置からずらす（揺れなど）。</summary>
        public void SetOffset(Vector2 offset)
        {
            _offset = offset;
            Apply();
        }

        private void Apply()
        {
            Body.rectTransform.anchoredPosition = Snap(_center, Body.rectTransform.sizeDelta) + _offset;
            Ball.rectTransform.anchoredPosition = Snap(_center, Ball.rectTransform.sizeDelta) + _offset;
        }

        /// <summary>box に収まる最大の整数倍（maxScale まで）の大きさ。等倍でも収まらない画像は比率を保って box に縮める。</summary>
        public static Vector2 PixelSize(Sprite sprite, Vector2 box, int maxScale = int.MaxValue)
        {
            var size = sprite.rect.size;
            float fit = Mathf.Min(box.x / size.x, box.y / size.y);
            return size * (fit >= 1f ? Mathf.Min(Mathf.Floor(fit), Mathf.Max(1, maxScale)) : fit);
        }

        /// <summary>画像の左下の角が整数の位置に来るように中心を決める（奇数の大きさの時に半ピクセルずれないように）。</summary>
        private static Vector2 Snap(Vector2 center, Vector2 size) =>
            new Vector2(Mathf.Round(center.x - size.x / 2) + size.x / 2, Mathf.Round(center.y - size.y / 2) + size.y / 2);
    }
}
