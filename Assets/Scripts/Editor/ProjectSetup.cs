using System.IO;
using LineBattle.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LineBattle.EditorTools
{
    /// <summary>
    /// GameConfig / Skin / Sound / Credits / Tutorial アセットと Main シーンを作る。Skin・Sound は空（素材はユーザーがスロットに入れる）。
    /// 既にあるファイルは上書きしない（入れた素材や調整した値を消さないため）。
    /// メニュー: LineBattle/設定アセットとシーンを作成（足りない物だけ）
    /// バッチ: -executeMethod LineBattle.EditorTools.ProjectSetup.Run
    /// </summary>
    public static class ProjectSetup
    {
        public const string SettingsDir = "Assets/Settings";
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string ConfigPath = SettingsDir + "/GameConfig.asset";
        public const string SkinPath = SettingsDir + "/Skin.asset";
        public const string SoundPath = SettingsDir + "/Sound.asset";
        public const string CreditsPath = SettingsDir + "/Credits.asset";
        public const string TutorialPath = SettingsDir + "/Tutorial.asset";

        /// <summary>Unity 標準 UI（GameObject → UI → Button）が使うボタン画像。</summary>
        private const string StandardUISpritePath = "UI/Skin/UISprite.psd";
        private const string StandardBackgroundPath = "UI/Skin/Background.psd";
        private const string StandardKnobPath = "UI/Skin/Knob.psd";
        private const string StandardCheckmarkPath = "UI/Skin/Checkmark.psd";
        private const string StandardMaskPath = "UI/Skin/UIMask.psd";

        [MenuItem("LineBattle/設定アセットとシーンを作成（足りない物だけ）")]
        public static void Run()
        {
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));

            LoadOrCreate<GameConfig>(ConfigPath);
            LoadOrCreate<SkinConfig>(SkinPath);
            LoadOrCreate<SoundConfig>(SoundPath);
            LoadOrCreate<CreditsConfig>(CreditsPath);
            LoadOrCreate<TutorialConfig>(TutorialPath);
            AssetDatabase.SaveAssets();

            SetupScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[LineBattle] setup finished");
        }

        /// <summary>設定アセットを今のスクリプトの形で書き直す（項目を足した後に。中身の値は変えない）。</summary>
        public static void ReserializeSettings()
        {
            AssetDatabase.ForceReserializeAssets(new[] { ConfigPath, SkinPath, SoundPath, CreditsPath, TutorialPath });
            AssetDatabase.SaveAssets();
            Debug.Log("[LineBattle] settings reserialized");
        }

        // ------------------------------------------------------------ assets

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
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
            var sound = AssetDatabase.LoadAssetAtPath<SoundConfig>(SoundPath);
            var credits = AssetDatabase.LoadAssetAtPath<CreditsConfig>(CreditsPath);
            var tutorial = AssetDatabase.LoadAssetAtPath<TutorialConfig>(TutorialPath);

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
                // 背景の消し方・色は Camera の既定のまま（こちらで色を決めない）
            }
            if (root == null) root = new GameObject("GameRoot").AddComponent<GameRoot>();

            var so = new SerializedObject(root);
            SetIfEmpty(so.FindProperty("config"), config);
            SetIfEmpty(so.FindProperty("skin"), skin);
            SetIfEmpty(so.FindProperty("sound"), sound);
            SetIfEmpty(so.FindProperty("credits"), credits);
            SetIfEmpty(so.FindProperty("tutorial"), tutorial);
            SetIfEmpty(so.FindProperty("uiCamera"), cam);
            SetIfEmpty(so.FindProperty("defaultUISprite"), AssetDatabase.GetBuiltinExtraResource<Sprite>(StandardUISpritePath));
            SetIfEmpty(so.FindProperty("defaultBackgroundSprite"), AssetDatabase.GetBuiltinExtraResource<Sprite>(StandardBackgroundPath));
            SetIfEmpty(so.FindProperty("defaultKnobSprite"), AssetDatabase.GetBuiltinExtraResource<Sprite>(StandardKnobPath));
            SetIfEmpty(so.FindProperty("defaultCheckmarkSprite"), AssetDatabase.GetBuiltinExtraResource<Sprite>(StandardCheckmarkPath));
            SetIfEmpty(so.FindProperty("defaultMaskSprite"), AssetDatabase.GetBuiltinExtraResource<Sprite>(StandardMaskPath));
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
