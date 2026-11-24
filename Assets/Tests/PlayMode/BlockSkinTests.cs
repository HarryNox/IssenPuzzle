using System.Collections;
using System.IO;
using LineBattle.Core;
using LineBattle.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LineBattle.Tests
{
    /// <summary>
    /// Skin.asset の blocks に入れたブロックの画像が、盤面のマスに色の順どおり出ること（赤・青・黄・緑・紫・水色）。
    /// 線を引いている最中の盤面を score_attack_block_skin.png に保存する（列ごとに 赤→青→黄→緑→紫→水色→赤）。
    /// </summary>
    public class BlockSkinTests : PlayModeTestBase
    {
        private static readonly string[] ExpectedSpriteNames =
            { "Red_Block", "Blue_Block", "Yellow_Block", "Green_Block", "Paple_Block", "Water_Block" };

        [Test]
        public void Skin_blocks_are_the_drawn_images_in_color_order()
        {
            var blocks = _root.Skin.blocks;
            Assert.That(blocks.Length, Is.EqualTo(6));
            for (int i = 0; i < 6; i++)
            {
                Assert.That(blocks[i], Is.Not.Null, $"blocks[{i}] が入っている");
                Assert.That(blocks[i].name, Is.EqualTo(ExpectedSpriteNames[i]), $"blocks[{i}] の画像");
                var tex = blocks[i].texture;
                Assert.That(tex.filterMode, Is.EqualTo(FilterMode.Point), $"{tex.name} はぼかしなし");
                Assert.That(tex.mipmapCount, Is.EqualTo(1), $"{tex.name} は mipmap なし");
                Assert.That(tex.width, Is.EqualTo(256));
                Assert.That(blocks[i].rect.size, Is.EqualTo(new Vector2(256, 256)), $"{tex.name} は 1 枚絵（Single）");
            }
        }

        [UnityTest]
        public IEnumerator Board_cells_show_the_block_image_of_their_color()
        {
            var cam = _root.UICamera;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            _config.normalColorCount = 6;
            yield return StartScoreAttack(Difficulty.Normal);

            // ふつうの盤面（6 色）で、どのマスも自分の色の画像
            AssertCellsMatchSkin();

            // 列 c を色 c % 6 で塗る（左から 赤・青・黄・緑・紫・水色・赤）
            var board = Play.PuzzleBoard;
            for (int c = 0; c < board.Width; c++)
                for (int r = 0; r < board.Height; r++)
                    board[c, r] = c % 6;
            Play.RefreshBoardView();
            AssertCellsMatchSkin();
            for (int c = 0; c < board.Width; c++)
                Assert.That(FindImage($"Cell_{c}_0").sprite.name, Is.EqualTo(ExpectedSpriteNames[c % 6]), $"{c} 列目");

            var target = PointerDown(S(0.4f, 1.3f));
            Drag(target, S(5.6f, 5.2f));
            yield return null;
            Assert.That(Play.IsDragging, Is.True);
            yield return SaveCapture(cam, rt, Path.Combine(ScreenshotDir(), "score_attack_block_skin.png"));
            PointerUp(target, S(5.6f, 5.2f));
            yield return WaitTurnEnd();
            AssertCellsMatchSkin(); // 消えて落ちて補充された後も

            cam.targetTexture = null;
            Object.Destroy(rt);
        }

        private void AssertCellsMatchSkin()
        {
            var shown = Play.ShownBoard;
            int w = Play.PuzzleBoard.Width;
            for (int i = 0; i < shown.Length; i++)
            {
                if (shown[i] == Board.Empty) continue;
                var img = FindImage($"Cell_{i % w}_{i / w}");
                Assert.That(img.sprite, Is.SameAs(_root.Skin.blocks[shown[i]]), $"{img.name} の色 {shown[i]}");
                Assert.That(img.color, Is.EqualTo(Color.white), $"{img.name} は画像の色のまま（色を掛けない）");
            }
        }
    }
}
