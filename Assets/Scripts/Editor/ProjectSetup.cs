using System.IO;
using LineBattle.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LineBattle.EditorTools
{
    /// <summary>
    /// 仮素材（単色の四角・丸の PNG）、GameConfig / Skin アセット、Main シーンを作る。
    /// 既にあるファイルは上書きしない（差し替えた画像を消さないため）。
    /// メニュー: LineBattle/仮素材とシーンを作成（足りない物だけ）
    /// バッチ: -executeMethod LineBattle.EditorTools.ProjectSetup.Run
    /// </summary>
    public static class ProjectSetup
    {
        public const string PlaceholderDir = "Assets/Art/Placeholder";
        public const string SettingsDir = "Assets/Settings";
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string ConfigPath = SettingsDir + "/GameConfig.asset";
        public const string SkinPath = SettingsDir + "/Skin.asset";

        private static readonly string[] BlockNames = { "red", "blue", "yellow", "green", "purple", "cyan" };

        private static readonly Color32[] BlockColors =
        {
            new Color32(0xE9, 0x48, 0x3F, 0xFF),
            new Color32(0x5B, 0x72, 0xF2, 0xFF),
            new Color32(0xF9, 0xDC, 0x6E, 0xFF),
            new Color32(0x4C, 0xBF, 0x6B, 0xFF),
            new Color32(0xA3, 0x66, 0xD9, 0xFF),
            new Color32(0x4F, 0xD0, 0xE8, 0xFF),
        };

        [MenuItem("LineBattle/仮素材とシーンを作成（足りない物だけ）")]
        public static void Run()
        {
            Directory.CreateDirectory(PlaceholderDir);
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));

            GeneratePlaceholderPngs();
            AssetDatabase.Refresh();
            ConfigureSpriteImports();

            LoadOrCreate<GameConfig>(ConfigPath);
            LoadOrCreate<SkinConfig>(SkinPath, s => AssignPlaceholders(s));
            AssetDatabase.SaveAssets();

            SetupScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[LineBattle] setup finished");
        }

        // ------------------------------------------------------------ PNG

        private static void GeneratePlaceholderPngs()
        {
            for (int i = 0; i < BlockNames.Length; i++)
                Write($"block_{BlockNames[i]}", RoundRect(128, 128, 18, BlockColors[i], Darken(BlockColors[i], 0.75f), 6));

            Write("player_idle", Circle(512, new Color32(0x2B, 0x4C, 0xC9, 0xFF), new Color32(0x14, 0x24, 0x66, 0xFF)));
            Write("player_attack", Circle(512, new Color32(0x4F, 0x8B, 0xFF, 0xFF), new Color32(0xF9, 0xDC, 0x6E, 0xFF)));
            Write("player_damaged", Circle(512, new Color32(0xF0, 0xF0, 0xF0, 0xFF), new Color32(0x2B, 0x4C, 0xC9, 0xFF)));

            string[] enemyIds = { "enemy_a", "enemy_b", "enemy_boss" };
            Color32[] enemyBase =
            {
                new Color32(0x22, 0x22, 0x22, 0xFF),
                new Color32(0x3A, 0x2A, 0x4A, 0xFF),
                new Color32(0x11, 0x11, 0x11, 0xFF),
            };
            for (int i = 0; i < enemyIds.Length; i++)
            {
                int size = i == 2 ? 768 : 512;
                Write(enemyIds[i] + "_idle", Circle(size, enemyBase[i], new Color32(0x00, 0x00, 0x00, 0xFF)));
                Write(enemyIds[i] + "_attack", Circle(size, new Color32(0xC0, 0x39, 0x2B, 0xFF), new Color32(0x55, 0x10, 0x10, 0xFF)));
                Write(enemyIds[i] + "_damaged", Circle(size, new Color32(0xF5, 0xF5, 0xF5, 0xFF), enemyBase[i]));
                Write(enemyIds[i] + "_defeated", Circle(size, new Color32(0x88, 0x88, 0x88, 0x90), new Color32(0x55, 0x55, 0x55, 0x90)));
            }

            Write("battle_background", Solid(480, 1080, new Color32(0xEE, 0xE9, 0xDF, 0xFF)));
            Write("puzzle_background", Solid(1440, 1080, new Color32(0xFA, 0xFA, 0xF7, 0xFF)));
            Write("board_frame", RoundRect(940, 940, 16, new Color32(0x3A, 0x3A, 0x3A, 0xFF), new Color32(0x11, 0x11, 0x11, 0xFF), 4));
            Write("title_background", Solid(1920, 1080, new Color32(0xF4, 0xF1, 0xEA, 0xFF)));
            Write("hpbar_frame", RoundRect(400, 40, 8, new Color32(0x26, 0x26, 0x26, 0xFF), new Color32(0x00, 0x00, 0x00, 0xFF), 2));
            Write("hpbar_fill_player", RoundRect(400, 40, 6, new Color32(0x4C, 0xBF, 0x6B, 0xFF), new Color32(0x4C, 0xBF, 0x6B, 0xFF), 0));
            Write("hpbar_fill_enemy", RoundRect(400, 40, 6, new Color32(0xE9, 0x48, 0x3F, 0xFF), new Color32(0xE9, 0x48, 0x3F, 0xFF), 0));
            Write("count_plate", RoundRect(160, 64, 14, new Color32(0xE9, 0x48, 0x3F, 0xFF), new Color32(0xA0, 0x20, 0x18, 0xFF), 3));
            Write("preview_frame", Frame(128, 128, 12, new Color32(0xFF, 0xFF, 0xFF, 0xFF), new Color32(0xFF, 0xF5, 0x9D, 0x80)));
            Write("button_normal", RoundRect(400, 120, 24, new Color32(0x33, 0x33, 0x33, 0xFF), new Color32(0x11, 0x11, 0x11, 0xFF), 4));
            Write("button_pressed", RoundRect(400, 120, 24, new Color32(0x66, 0x66, 0x66, 0xFF), new Color32(0x11, 0x11, 0x11, 0xFF), 4));
            Write("line", Solid(64, 32, new Color32(0x22, 0x22, 0x22, 0xD8)));
            Write("effect_clear", Circle(256, new Color32(0xFF, 0xFF, 0xFF, 0xB0), new Color32(0xFF, 0xFF, 0xFF, 0x00)));
            Write("effect_projectile", Circle(256, new Color32(0xF9, 0xDC, 0x6E, 0xFF), new Color32(0xE0, 0x8A, 0x10, 0xFF)));
            Write("effect_hit", Circle(256, new Color32(0xFF, 0xF5, 0x9D, 0xC0), new Color32(0xFF, 0xFF, 0xFF, 0x00)));
        }

        private static void Write(string name, Texture2D tex)
        {
            string path = $"{PlaceholderDir}/{name}.png";
            if (!File.Exists(path)) File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static Color32 Darken(Color32 c, float k) =>
            new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);

        private static Texture2D NewTex(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false);

        private static Texture2D Solid(int w, int h, Color32 c)
        {
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>角丸の四角（border ピクセルの縁つき）。</summary>
        private static Texture2D RoundRect(int w, int h, int radius, Color32 fill, Color32 edge, int border)
        {
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = RoundRectDistance(x + 0.5f, y + 0.5f, w, h, radius); // 内側ほど大きい
                    Color32 c = d < border ? edge : fill;
                    float a = Mathf.Clamp01(d + 0.5f);
                    c.a = (byte)(c.a * a);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>縁だけ太い枠（消去予告用）。中は薄く塗る。</summary>
        private static Texture2D Frame(int w, int h, int border, Color32 edge, Color32 inner)
        {
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = RoundRectDistance(x + 0.5f, y + 0.5f, w, h, 18);
                    Color32 c = d < border ? edge : inner;
                    c.a = (byte)(c.a * Mathf.Clamp01(d + 0.5f));
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static float RoundRectDistance(float x, float y, int w, int h, int r)
        {
            float dx = Mathf.Min(x, w - x);
            float dy = Mathf.Min(y, h - y);
            if (dx < r && dy < r)
            {
                float cx = r - dx, cy = r - dy;
                return r - Mathf.Sqrt(cx * cx + cy * cy);
            }
            return Mathf.Min(dx, dy);
        }

        private static Texture2D Circle(int size, Color32 fill, Color32 edge)
        {
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float rad = size * 0.5f - 2f;
            float border = size * 0.04f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    float d = rad - Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = d < border ? edge : fill;
                    c.a = (byte)(c.a * Mathf.Clamp01(d + 0.5f));
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static void ConfigureSpriteImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PlaceholderDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                    !importer.mipmapEnabled) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------ assets

        private static T LoadOrCreate<T>(string path, System.Action<T> init = null) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Sprite S(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{PlaceholderDir}/{name}.png");

        private static void AssignPlaceholders(SkinConfig s)
        {
            s.blocks = new Sprite[BlockNames.Length];
            for (int i = 0; i < BlockNames.Length; i++) s.blocks[i] = S($"block_{BlockNames[i]}");

            s.player = new PlayerSprites { idle = S("player_idle"), attack = S("player_attack"), damaged = S("player_damaged") };
            string[] ids = { "enemy_a", "enemy_b", "enemy_boss" };
            s.enemies = new EnemySprites[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                s.enemies[i] = new EnemySprites
                {
                    idle = S(ids[i] + "_idle"),
                    attack = S(ids[i] + "_attack"),
                    damaged = S(ids[i] + "_damaged"),
                    defeated = S(ids[i] + "_defeated"),
                };
            }

            s.battleBackground = S("battle_background");
            s.puzzleBackground = S("puzzle_background");
            s.boardFrame = S("board_frame");
            s.titleBackground = S("title_background");
            s.hpBarFrame = S("hpbar_frame");
            s.hpBarFillPlayer = S("hpbar_fill_player");
            s.hpBarFillEnemy = S("hpbar_fill_enemy");
            s.countPlate = S("count_plate");
            s.previewFrame = S("preview_frame");
            s.line = S("line");
            s.clearEffect = S("effect_clear");
            s.attackProjectile = S("effect_projectile");
            s.attackHit = S("effect_hit");
            s.buttonNormal = S("button_normal");
            s.buttonPressed = S("button_pressed");
        }

        /// <summary>シーンが無ければ作り、GameRoot の参照が空ならつなぐ（既存の設定は変えない）。</summary>
        private static void SetupScene()
        {
            var scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // シーンを開くと読み込み済みのアセットが解放されるので、開いた後に読む
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            var skin = AssetDatabase.LoadAssetAtPath<SkinConfig>(SkinPath);

            var root = Object.FindAnyObjectByType<GameRoot>();
            var cam = Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                camGo.transform.position = new Vector3(0, 0, -10);
                cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.12f, 0.12f);
            }
            if (root == null) root = new GameObject("GameRoot").AddComponent<GameRoot>();

            var so = new SerializedObject(root);
            SetIfEmpty(so.FindProperty("config"), config);
            SetIfEmpty(so.FindProperty("skin"), skin);
            SetIfEmpty(so.FindProperty("uiCamera"), cam);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void SetIfEmpty(SerializedProperty prop, Object value)
        {
            if (prop.objectReferenceValue == null) prop.objectReferenceValue = value;
        }
    }
}
