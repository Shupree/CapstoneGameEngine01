using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 졸음 게이지가 가득 차 잠들었을 때(EGameOverReason.FellAsleep) 게임오버 화면 위에 "눈을 몇 번 깜빡이다 잠드는" 장면을 보여 주고 다음 일차로 넘깁니다.
//
// 연결 계약
// - MiniGameManager.GameOverTriggered만 구독합니다. 판정(PlayerDrowsiness)·timeScale 0·Retry 화면 표시는 기존 경로 그대로이며,
//   이 컴포넌트는 GameOverOverlay의 마지막 자식(JumpscareView, 클릭을 받지 않는 RawImage)만 잠시 덮습니다. 그래서 R·Retry?로 건너뛸 수 있습니다.
// - 화면은 발각 점프스케어·목숨 소진 장면과 같은 연출 전용 카메라(JumpscareCamera)와 JumpscareView를 빌려 씁니다. 게임오버 원인이 달라 동시에 재생되지 않습니다.
//   연출 카메라는 MainGame 카메라처럼 후처리가 켜져 있어 졸음 비네트(PlayerDrowsiness의 전역 Volume)가 그대로 보입니다.
// - 눈꺼풀은 새 Image 없이 JumpscareView의 색(흰색 → 검정)으로 표현합니다.
// - 게임기는 HandheldConsoleView.SetForceLowered로 내린 채 고정합니다(게임오버가 숨김을 풀어도 다시 들지 않게). 숨김·발각 판정은 바꾸지 않습니다.
// - 전역 시간이 0이므로 unscaled time으로 진행하고 한 프레임에 더하는 시간을 1/30초로 제한합니다.
// - 끝나면 GAME OVER 화면(원인 설명)이 드러나고 GameOverCauseScreen이 잠시 보여 준 뒤 다음 일차로 넘깁니다.
//   advanceToNextDay를 켜면 원인 화면 없이 끝나는 즉시 RestartMainGame()을 호출합니다.
// 씬 배치는 Tools > Art > Place Drowsiness가 만듭니다.
[DisallowMultipleComponent]
public sealed class FallAsleepScene : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private MiniGameManager miniGameManager;
    [Tooltip("시선을 복사할 MainGame 카메라(Base/Main Camera). 손에 든 게임기 리그도 이 카메라 아래에서 찾습니다.")]
    [SerializeField] private Camera sourceCamera;
    [Tooltip("점프스케어·목숨 소진 장면과 함께 쓰는 연출 전용 카메라(평소 꺼짐).")]
    [SerializeField] private Camera sceneCamera;
    [Tooltip("GameOverOverlay의 마지막 자식 JumpscareView. 클릭은 받지 않습니다.")]
    [SerializeField] private RawImage view;

    [Header("깜빡임 (초, 실제 시간)")]
    [Tooltip("잠들기 전 깜빡이는 횟수. 뒤로 갈수록 오래 감고 덜 뜹니다.")]
    [SerializeField, Range(0, 6)] private int blinkCount = 3;
    [Tooltip("눈을 감는 데 걸리는 시간.")]
    [SerializeField, Min(0.01f)] private float closeSeconds = 0.12f;
    [Tooltip("첫 깜빡임에서 감고 있는 시간.")]
    [SerializeField, Min(0f)] private float firstClosedSeconds = 0.1f;
    [Tooltip("마지막 깜빡임에서 감고 있는 시간.")]
    [SerializeField, Min(0f)] private float lastClosedSeconds = 0.55f;
    [Tooltip("다시 뜨는 데 걸리는 시간. 뒤로 갈수록 이 값보다 느려집니다.")]
    [SerializeField, Min(0.01f)] private float openSeconds = 0.25f;
    [Tooltip("깜빡임 사이에 눈을 뜨고 있는 시간.")]
    [SerializeField, Min(0f)] private float awakeSeconds = 0.55f;
    [Tooltip("마지막 깜빡임 뒤 눈을 뜨는 정도(1 = 다 뜸). 첫 깜빡임은 다 뜹니다.")]
    [SerializeField, Range(0f, 1f)] private float lastOpenAmount = 0.45f;
    [Tooltip("깜빡임이 끝난 뒤 천천히 눈을 감는 시간.")]
    [SerializeField, Min(0.01f)] private float finalCloseSeconds = 1.6f;
    [Tooltip("완전히 감은 뒤 다음 일차로 넘어가기 전 검은 화면 시간.")]
    [SerializeField, Min(0f)] private float blackHoldSeconds = 1f;
    [Tooltip("켜면 연출이 끝나는 즉시 다음 일차를 시작합니다. 끄면(기본) 원인 화면(GameOverCauseScreen)을 거쳐 넘어갑니다.")]
    [SerializeField] private bool advanceToNextDay = false;

    [Header("고개 (도)")]
    [Tooltip("잠들며 고개가 아래로 처지는 각도.")]
    [SerializeField, Range(0f, 30f)] private float headDropDegrees = 9f;
    [Tooltip("잠들며 고개가 옆으로 기우는 각도.")]
    [SerializeField, Range(0f, 20f)] private float headTiltDegrees = 5f;
    [Tooltip("연출 카메라의 레트로 화면 효과 강도. MainGame 카메라와 같은 1이면 평소 방 화면과 같습니다.")]
    [SerializeField, Range(0f, 1f)] private float screenEffectIntensity = 1f;

    private Coroutine routine;
    private RenderTexture renderTexture;
    private HandheldConsoleView consoleView;
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private float elapsed, totalSeconds;
    private bool playing;
    private const float MaxFrameStep = 1f / 30f;

    public bool IsPlaying => playing;
    /// <summary>현재 눈 감은 정도(0 = 뜸, 1 = 감음). 테스트에서 읽기 전용으로 사용합니다.</summary>
    public float Closedness { get; private set; }

    private void OnEnable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered += HandleGameOver;
    }

    private void OnDisable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered -= HandleGameOver;
        Stop();
    }

    private void OnDestroy()
    {
        if (renderTexture == null) return;
        renderTexture.Release();
        Destroy(renderTexture);
        renderTexture = null;
    }

    private void HandleGameOver(EGameOverReason reason)
    {
        if (reason == EGameOverReason.FellAsleep) Play();
    }

    // 잠듦 게임오버에서 자동으로 호출됩니다. 확인·조절용으로 직접 호출해도 처음부터 재생합니다.
    public void Play()
    {
        if (!isActiveAndEnabled || sourceCamera == null || sceneCamera == null || view == null) return;
        Stop();
        routine = StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        if (consoleView == null) consoleView = sourceCamera.GetComponentInChildren<HandheldConsoleView>(true);
        // 매니저가 게임오버에서 숨김을 풀어도 게임기를 다시 들지 않게 같은 프레임에 내린 채 고정합니다.
        if (consoleView != null) consoleView.SetForceLowered(true, true);
        PrepareCamera();
        playing = true;
        elapsed = 0f;
        totalSeconds = EstimateSeconds();
        SetClosed(0f);
        view.texture = renderTexture;
        view.gameObject.SetActive(true);

        // 1) 깜빡임: 뒤로 갈수록 오래 감고, 느리게, 덜 뜹니다.
        float open = 1f;
        for (int i = 0; i < blinkCount; i++)
        {
            float k = blinkCount > 1 ? i / (blinkCount - 1f) : 1f;
            yield return Ease(1f - open, 1f, closeSeconds * (1f + k));
            yield return Hold(Mathf.Lerp(firstClosedSeconds, lastClosedSeconds, k));
            open = Mathf.Lerp(1f, lastOpenAmount, k);
            yield return Ease(1f, 1f - open, openSeconds * (1f + k));
            if (i < blinkCount - 1) yield return Hold(awakeSeconds * (1f - 0.4f * k));
        }

        // 2) 천천히 감고 검은 화면으로 잠듭니다.
        yield return Ease(1f - open, 1f, finalCloseSeconds);
        yield return Hold(blackHoldSeconds);

        // 3) 기본은 원인 화면으로 넘기고, advanceToNextDay면 매니저가 일차 화면을 먼저 덮은 뒤 MainGame을 다시 로드합니다.
        routine = null;
        if (advanceToNextDay && miniGameManager != null && miniGameManager.IsGameOver) miniGameManager.RestartMainGame();
        Stop();
    }

    // 눈 감은 정도를 from에서 to로 부드럽게 옮깁니다.
    private IEnumerator Ease(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Step())
        {
            float p = t / seconds;
            SetClosed(Mathf.Lerp(from, to, p * p * (3f - 2f * p)));
            yield return null;
        }
        SetClosed(to);
    }

    private IEnumerator Hold(float seconds)
    {
        for (float t = 0f; t < seconds; t += Step()) yield return null;
    }

    private float Step()
    {
        float step = Mathf.Min(Time.unscaledDeltaTime, MaxFrameStep);
        elapsed += step;
        return step;
    }

    private float EstimateSeconds()
    {
        float sum = finalCloseSeconds + blackHoldSeconds;
        for (int i = 0; i < blinkCount; i++)
        {
            float k = blinkCount > 1 ? i / (blinkCount - 1f) : 1f;
            sum += closeSeconds * (1f + k) + Mathf.Lerp(firstClosedSeconds, lastClosedSeconds, k) + openSeconds * (1f + k);
            if (i < blinkCount - 1) sum += awakeSeconds * (1f - 0.4f * k);
        }
        return Mathf.Max(0.01f, sum);
    }

    private void SetClosed(float value)
    {
        Closedness = Mathf.Clamp01(value);
        if (view != null) view.color = Color.Lerp(Color.white, Color.black, Closedness);
    }

    // 고개는 연출 전체에 걸쳐 천천히 아래·옆으로 처집니다(베개에 머리를 묻는 느낌).
    private void LateUpdate()
    {
        if (!playing || sceneCamera == null) return;
        float p = Mathf.Clamp01(elapsed / totalSeconds);
        p = p * p * (3f - 2f * p);
        Quaternion droop = Quaternion.Euler(headDropDegrees * p, 0f, -headTiltDegrees * p);
        sceneCamera.transform.SetPositionAndRotation(basePosition, baseRotation * droop);
    }

    // 연출을 즉시 끝내고 빌린 화면·카메라·게임기 상태를 원래대로 돌립니다.
    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        bool wasPlaying = playing;
        playing = false;
        Closedness = 0f;
        if (!wasPlaying) return;
        // 공유 오브젝트는 재생한 경우에만 끕니다. 다른 게임오버 연출이 쓰는 중이면 건드리지 않기 위해서입니다.
        if (view != null)
        {
            view.gameObject.SetActive(false);
            view.texture = null;
            view.color = Color.white;
        }
        if (sceneCamera != null)
        {
            sceneCamera.enabled = false;
            sceneCamera.targetTexture = null;
        }
        if (consoleView != null && consoleView.IsForceLowered) consoleView.SetForceLowered(false, false);
    }

    private void PrepareCamera()
    {
        int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
        if (renderTexture == null || renderTexture.width != width || renderTexture.height != height)
        {
            if (renderTexture != null) { renderTexture.Release(); Destroy(renderTexture); }
            renderTexture = new RenderTexture(width, height, 24) { name = "FallAsleepView" };
        }
        // 잠드는 순간 플레이어가 보던 시선 그대로에서 시작합니다.
        basePosition = sourceCamera.transform.position;
        baseRotation = sourceCamera.transform.rotation;
        sceneCamera.transform.SetPositionAndRotation(basePosition, baseRotation);
        sceneCamera.fieldOfView = sourceCamera.fieldOfView;
        // 레트로 효과는 연출 카메라 자신의 값만 바꿉니다(다른 연출은 재생할 때 자기 값으로 다시 맞춤).
        var retro = sceneCamera.GetComponent<GE.Rendering.RetroScreenCamera>();
        if (retro != null) retro.Intensity = screenEffectIntensity;
        sceneCamera.targetTexture = renderTexture;
        sceneCamera.enabled = true;
    }
}
