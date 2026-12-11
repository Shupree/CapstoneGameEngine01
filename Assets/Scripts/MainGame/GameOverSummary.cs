using TMPro;
using UnityEngine;

// 게임오버 화면(GameOverOverlay의 자식)에 그 판의 일차와 클리어 진행도를 한 줄로 보여 줍니다.
// 매니저·일차 값을 읽기만 하며, 오버레이가 켜져 있을 때만(게임오버) 갱신됩니다. 실패 원인 문구는 MainGameArtworkHUD가 씁니다.
// 씬 배치는 Tools > Art > Place MainGame Feedback FX가 만듭니다.
public sealed class GameOverSummary : MonoBehaviour
{
    [SerializeField] private MiniGameManager manager;
    [SerializeField] private TMP_Text label;
    [Tooltip("{0}=일차, {1}=클리어 수, {2}=목표 클리어 수")]
    [SerializeField] private string format = "{0}일차 · 클리어 {1}/{2}";

    private void LateUpdate()
    {
        if (manager == null || label == null || !manager.IsGameOver) return;
        label.text = string.Format(format, MainGameDayTransition.CurrentDay, manager.CurrentClearedCount, manager.TotalMiniGamesToClear);
    }
}
