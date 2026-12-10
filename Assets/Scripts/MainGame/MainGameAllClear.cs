using System.Collections;
using UnityEngine;

// 목표 집계는 MiniGameManager가 소유합니다. 이 컴포넌트는 하이어라키에 준비한 엔딩 UI·시간·음향만 제어합니다.
public sealed class MainGameAllClear : MonoBehaviour
{
    public enum Phase { Hidden, WaitingForConsole, WaitingBeforeFade, Fading, Celebrating, ReturningHome }
    [SerializeField] private MiniGameManager miniGameManager;
    [SerializeField] private HandheldConsoleView handheld;
    [SerializeField] private Canvas overlayCanvas;
    [SerializeField] private UnityEngine.UI.Image blackFade;
    [SerializeField] private GameObject celebrationRoot;
    [SerializeField] private RectTransform pixelRoot;
    [SerializeField] private RectTransform[] letters;
    [SerializeField] private AllClearCelebrationGraphic particles;
    [SerializeField] private UnityEngine.UI.Button homeButton;
    [SerializeField] private AudioSource celebrationAudio;
    [Header("연출 시간 (초)")]
    [SerializeField, Min(0f)] private float afterLoweredSeconds = 1f;
    [SerializeField, Min(0f)] private float darkenSeconds = 1f;
    [SerializeField, Min(0f)] private float homeDelaySeconds = 1f;
    [Header("HTML 효과음 배율")]
    [SerializeField, Range(0f, 1f)] private float fireworkVolume = 1f;

    private static readonly Vector2[] LetterPositions = {
        new Vector2(8,13), new Vector2(28,13), new Vector2(48,13),
        new Vector2(1,37), new Vector2(21,37), new Vector2(41,37), new Vector2(61,37), new Vector2(81,37)
    };
    private Coroutine routine;
    private float celebrationStart;
    private AudioClip fireworkClip;
    public Phase CurrentPhase { get; private set; }
    public float CelebrationElapsed => CurrentPhase == Phase.Celebrating ? Time.unscaledTime - celebrationStart : 0f;

    private void Awake() => Hide();
    private void OnEnable()
    {
        if (miniGameManager == null) return;
        miniGameManager.GameFinished += Begin;
        // 도중에 컴포넌트를 다시 켜도 이미 달성한 목표를 잃지 않습니다.
        if (miniGameManager.IsGameFinished) Begin();
    }

    private void Begin()
    {
        if (CurrentPhase != Phase.Hidden || routine != null) return;
        routine = StartCoroutine(Present());
    }

    private IEnumerator Present()
    {
        CurrentPhase = Phase.WaitingForConsole;
        // 고정 지연으로 추측하지 않고 게임기의 실제 내림 완료를 기다립니다. Shift로 이미 내렸다면 즉시 다음 대기로 갑니다.
        while (handheld != null && handheld.isActiveAndEnabled && handheld.LoweredAmount < 0.99999f) yield return null;
        CurrentPhase = Phase.WaitingBeforeFade;
        yield return new WaitForSecondsRealtime(afterLoweredSeconds);
        CurrentPhase = Phase.Fading;
        overlayCanvas.enabled = true;
        GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = true;
        float elapsed = 0f;
        while (elapsed < darkenSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            blackFade.color = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, elapsed / darkenSeconds));
            yield return null;
        }
        blackFade.color = Color.black;
        foreach (var letter in letters) letter.gameObject.SetActive(false);
        celebrationRoot.SetActive(true);
        celebrationStart = Time.unscaledTime;
        CurrentPhase = Phase.Celebrating;
        particles.Restart();
        fireworkClip = SoundManager.ResolveClip(SoundId.AllClearFirework);
        var clip = SoundManager.ResolveClip(SoundId.AllClearCelebration);
        if (celebrationAudio != null && clip != null) celebrationAudio.PlayOneShot(clip);
        // 엔딩에서는 커서를 풀어 홈 버튼을 조작합니다. 카메라도 IsGameFinished 상태에서는 커서를 잡지 않습니다.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return new WaitForSecondsRealtime(homeDelaySeconds);
        homeButton.gameObject.SetActive(true);
        homeButton.interactable = true;
        routine = null;
    }

    private void Update()
    {
        if (CurrentPhase != Phase.Celebrating) return;
        float t = CelebrationElapsed;
        // 좌상단 좌표·진입 지연·1.9초 물결 주기를 HTML과 동일하게 계산합니다. 이미지 자체는 제공된 PNG를 사용합니다.
        for (int i = 0; i < letters.Length; i++)
        {
            var letter = letters[i];
            float age = t - i * 0.055f;
            letter.gameObject.SetActive(age >= 0);
            if (age < 0) continue;
            float phase = Mathf.Max(0, t - 0.42f - i * 0.13f) % 1.9f;
            float lift = phase < 0.65f ? 3 * Mathf.Pow(Mathf.Sin(Mathf.PI * phase / 0.65f), 2) : 0;
            float entry = 4 * Mathf.Sin(Mathf.PI * Mathf.Min(1, age / 0.32f));
            letter.anchoredPosition = new Vector2(LetterPositions[i].x, -Mathf.Round(LetterPositions[i].y - lift - entry));
        }
        if (particles.Advance(t) && celebrationAudio != null && fireworkClip != null)
            celebrationAudio.PlayOneShot(fireworkClip, fireworkVolume);
    }

    private void LateUpdate()
    {
        // 어떤 해상도에서도 원본 4:3 비율을 유지합니다. 100×75 좌표와 글자 크기는 변형하지 않습니다.
        if (pixelRoot == null || overlayCanvas == null || !overlayCanvas.enabled) return;
        var size = ((RectTransform)overlayCanvas.transform).rect.size;
        pixelRoot.localScale = Vector3.one * Mathf.Min(size.x / 100f, size.y / 75f);
    }

    // 하이어라키에 저장한 홈 Button OnClick의 진입점입니다. 중복 클릭과 연출 공개 전 호출을 차단합니다.
    public void ReturnHome()
    {
        if (CurrentPhase != Phase.Celebrating || !homeButton.gameObject.activeSelf || !homeButton.interactable) return;
        var menu = MenuManager.Singleton;
        if (menu == null || !menu.ReturnToLobby()) return;
        homeButton.interactable = false;
        CurrentPhase = Phase.ReturningHome;
        if (celebrationAudio != null) celebrationAudio.Stop();
    }

    private void Hide()
    {
        CurrentPhase = Phase.Hidden;
        if (overlayCanvas != null) overlayCanvas.enabled = false;
        if (TryGetComponent<UnityEngine.UI.GraphicRaycaster>(out var raycaster)) raycaster.enabled = false;
        if (blackFade != null) blackFade.color = new Color(0, 0, 0, 0);
        if (celebrationRoot != null) celebrationRoot.SetActive(false);
        if (homeButton != null) { homeButton.interactable = false; homeButton.gameObject.SetActive(false); }
    }

    private void OnDisable()
    {
        if (miniGameManager != null) miniGameManager.GameFinished -= Begin;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        if (celebrationAudio != null) celebrationAudio.Stop();
        Hide();
    }
}
