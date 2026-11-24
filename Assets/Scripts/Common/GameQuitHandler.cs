using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 特定のキー入力でゲームを終了します。
/// シーン内に配置しなくても、プロジェクトフォルダ内に入れるだけで自動実行されます。
/// </summary>
public sealed class GameQuitHandler : MonoBehaviour
{
#if ENABLE_INPUT_SYSTEM
    private const Key QuitKey = Key.Escape;
#else
    private const KeyCode LegacyQuitKey = KeyCode.Escape;
#endif

    static bool isEnabled;

    private void Awake()
    {
        isEnabled = true;
    }
    private void OnDestroy()
    {
        isEnabled = false;
    }

    private void Update()
    {
        if (
#if ENABLE_INPUT_SYSTEM
            Keyboard.current != null && Keyboard.current[QuitKey].wasPressedThisFrame
#else
            Input.GetKeyDown(LegacyQuitKey)
#endif
            && isEnabled
        )
        {
            QuitGame();
        }
    }

    /// <summary>
    /// キー終了の有効化を設定します。
    /// InputFieldを使用する際などに一時的に無効化するといった使い方を想定しています。
    /// </summary>
    public static void SetIsEnabled(bool isEnabled)
    {
        GameQuitHandler.isEnabled = isEnabled;
    }

    public static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ゲームの開始時にインスタンスを作成します
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateInstanceOnLoad()
    {
#if UNITY_EDITOR
        // 既にある場合は生成しない
        GameQuitHandler other = FindAnyObjectByType<GameQuitHandler>();
        if (other != null)
        {
            Debug.LogWarning($"{nameof(GameQuitHandler)} is multiple created");
            return;
        }
#endif

        GameObject instance = new GameObject(nameof(GameQuitHandler), typeof(GameQuitHandler));
        DontDestroyOnLoad(instance);
    }
}