using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine.SceneManagement;
public class QuitGame : MonoBehaviour
{
    // 退出游戏方法
    public void ExitGame()
    {
#if UNITY_EDITOR
            // 在编辑器中，停止游戏运行
            EditorApplication.isPlaying = false;
#else
        // 在发布版本中，退出应用程序
        Application.Quit();
#endif
    }
    public void ReloadCurrentScene()
    {
        Scene currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.name);
    }
}