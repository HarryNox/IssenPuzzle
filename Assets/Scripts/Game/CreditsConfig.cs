using UnityEngine;

namespace LineBattle.Game
{
    /// <summary>
    /// クレジット画面に出す文章。Assets/Settings/Credits.asset の Text を Inspector で書き換えると、そのまま表示される。
    /// 長い時は画面の中でスクロールする。
    /// </summary>
    [CreateAssetMenu(menuName = "LineBattle/Credits", fileName = "Credits")]
    public sealed class CreditsConfig : ScriptableObject
    {
        public const string DefaultText = "ここに表示する文章は Assets/Settings/Credits.asset の Text で書き換えられます。";

        [TextArea(10, 40)]
        public string text = DefaultText;
    }
}
