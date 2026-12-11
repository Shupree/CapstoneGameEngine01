using System.Collections;
using GE.MiniGames;
using UnityEngine;
using UnityEngine.UI;

// 목표 집계는 MiniGameManager가 소유합니다. 이 컴포넌트는 하이어라키에 준비한 엔딩 UI·시간·음향만 제어합니다.
public sealed class MainGameAllClear : MonoBehaviour
{
    public enum Phase { Hidden, BlackScreen, BackgroundOnly, Celebrating, ReturningHome, Progress }
    [SerializeField] private MiniGameManager miniGameManager;
    [UnityEngine.Serialization.FormerlySerializedAs("overlayCanvas")]
    [SerializeField] private Canvas screenCanvas;
    [SerializeField] private GameObject celebrationRoot;
    [SerializeField] private UnityEngine.UI.RawImage backgroundImage;
    [SerializeField] private RectTransform pixelRoot;
    [SerializeField] private RectTransform[] letters;
    [SerializeField] private RawImage[] progressGlyphs;
    [SerializeField] private AllClearCelebrationGraphic particles;
    [SerializeField] private UnityEngine.UI.Button homeButton;
    [SerializeField] private AudioSource celebrationAudio;
    [Header("연출 시간 (초)")]
    [Tooltip("마지막 PASS·클리어음이 끝난 뒤 게임기 화면만 검게 유지하는 시간입니다.")]
    [SerializeField, Min(0f)] private float blackScreenSeconds = 0.5f;
    [Tooltip("배경을 공개한 뒤 ALL CLEAR 문구와 축하 효과를 시작하기까지의 시간입니다.")]
    [SerializeField, Min(0f)] private float backgroundOnlySeconds = 0.5f;
    [Tooltip("ALL CLEAR 문구와 축하 효과가 시작된 뒤 홈 버튼을 공개하기까지의 시간입니다.")]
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

    private void Awake()
    {
        // 100×75 외부 여백은 진행도부터 올클리어 종료까지 항상 검정입니다.
        celebrationRoot.GetComponent<Image>().color = Color.black;
        Hide();
    }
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

    // 위에는 CLEAR, 아래에는 현재 미니게임의 Common 숫자와 슬래시를 표시합니다.
    public void ShowProgress(MiniGameScreenUI screen)
    {
        if (screen == null || miniGameManager.MiniGameCamera == null) return;
        string count = $"{miniGameManager.CurrentClearedCount}/{miniGameManager.TotalMiniGamesToClear}";
        const int titleLength = 5;
        int length = titleLength + count.Length;
        if (progressGlyphs == null || progressGlyphs.Length < length)
        {
            Debug.LogError("[CLEAR] 진행도 그림 슬롯이 부족합니다.", this);
            return;
        }

        // 숫자보다 긴 슬래시까지 포함한 높이로 두 줄 전체의 위아래 여백을 맞춥니다.
        const float lineGap = 6f;
        float titleHeight = 0f, countHeight = 0f;
        for (int i = 0; i < progressGlyphs.Length; i++)
        {
            var glyph = progressGlyphs[i];
            glyph.gameObject.SetActive(i < length);
            if (i >= length) continue;
            if (i >= titleLength)
            {
                char c = count[i - titleLength];
                glyph.texture = c == '/' ? screen.slash : screen.numbers[c - '0'];
            }
            var size = new Vector2(glyph.texture.width, glyph.texture.height) * (i < titleLength ? .5f : 2f);
            glyph.rectTransform.sizeDelta = size;
            if (i < titleLength) titleHeight = Mathf.Max(titleHeight, size.y);
            else countHeight = Mathf.Max(countHeight, size.y);
        }
        CenterProgressRow(0, titleLength, (countHeight + lineGap) / 2f);
        CenterProgressRow(titleLength, length, -(titleHeight + lineGap) / 2f);
        ShowBlackScreen(miniGameManager.MiniGameCamera);
        CurrentPhase = Phase.Progress;
    }

    // 자릿수가 바뀌어도 각 줄의 실제 그림 폭과 글자 사이 간격만으로 가로 중앙을 정합니다.
    private void CenterProgressRow(int start, int end, float y)
    {
        const float gap = 1f;
        float width = (end - start - 1) * gap;
        for (int i = start; i < end; i++) width += progressGlyphs[i].rectTransform.sizeDelta.x;
        float x = -width / 2f;
        for (int i = start; i < end; i++)
        {
            var rect = progressGlyphs[i].rectTransform;
            rect.anchoredPosition = new Vector2(x + rect.sizeDelta.x / 2f, y);
            x += rect.sizeDelta.x + gap;
        }
    }

    // 매니저가 대기를 끝내거나 취소할 때만 진행 화면을 닫습니다. 엔딩 재생에는 관여하지 않습니다.
    public void HideProgress()
    {
        if (CurrentPhase == Phase.Progress) Hide();
    }

    private void ShowBlackScreen(Camera camera)
    {
        screenCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        screenCanvas.worldCamera = camera;
        screenCanvas.enabled = true;
        foreach (var letter in letters) letter.gameObject.SetActive(false);
        particles.gameObject.SetActive(false);
        backgroundImage.gameObject.SetActive(false);
        celebrationRoot.SetActive(true);
    }

    private IEnumerator Present()
    {
        // 마지막 미니게임의 카메라를 유지한 매니저가 호출합니다. 같은 viewport·CRT·게임기 이동 경로를 그대로 사용합니다.
        var camera = miniGameManager.MiniGameCamera;
        if (camera == null)
        {
            Debug.LogError("[ALL CLEAR] 게임기 화면에 사용할 미니게임 카메라가 없습니다.", this);
            yield break;
        }
        ShowBlackScreen(camera);
        GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = true;
        CurrentPhase = Phase.BlackScreen;
        // timeScale과 무관한 연출 시간이며, 각 단계에서는 홈 버튼·축하음도 아직 시작하지 않습니다.
        yield return new WaitForSecondsRealtime(blackScreenSeconds);
        backgroundImage.gameObject.SetActive(true);
        CurrentPhase = Phase.BackgroundOnly;
        yield return new WaitForSecondsRealtime(backgroundOnlySeconds);
        celebrationStart = Time.unscaledTime;
        CurrentPhase = Phase.Celebrating;
        particles.gameObject.SetActive(true);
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
        if (pixelRoot == null || screenCanvas == null || !screenCanvas.enabled) return;
        var size = ((RectTransform)screenCanvas.transform).rect.size;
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
        if (screenCanvas != null) screenCanvas.enabled = false;
        if (TryGetComponent<UnityEngine.UI.GraphicRaycaster>(out var raycaster)) raycaster.enabled = false;
        if (celebrationRoot != null) celebrationRoot.SetActive(false);
        // 다음 진행도나 마지막 축하 화면에 이전 숫자가 남지 않게 정리합니다.
        if (progressGlyphs != null)
            foreach (var glyph in progressGlyphs) glyph.gameObject.SetActive(false);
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
