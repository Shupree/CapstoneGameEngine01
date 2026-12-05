using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuManager : SingletonMono<MenuManager>
{
    public ESceneType currentScene { get; set; } = ESceneType.NONE;

    public string GetCurrentSceneName() => SceneManager.GetActiveScene().name;

    public ESceneType GetCurrentScene() => currentScene;

    public ESceneType GetNextScene()
    {
        return currentScene switch
        {
            ESceneType.Lobby => ESceneType.MainGame,
            _ => ESceneType.NONE            // 게임 화면 -> 로비 화면으로 돌아가는 경우 일시 제거
        };
    }

    // 로비에서 새 게임을 시작할 때 일차를 초기화합니다. 게임오버 Retry는 MiniGameManager의 별도 경로입니다.
    public void NextScene()
    {
        ESceneType nextScene = GetNextScene();
        Debug.Log(nextScene);

        if (nextScene == ESceneType.NONE)
        {
            return;
        }

        if (nextScene == ESceneType.MainGame) MainGameDayTransition.BeginNewSession();
        SceneManager.LoadScene(nextScene.ToString());
    }
}
