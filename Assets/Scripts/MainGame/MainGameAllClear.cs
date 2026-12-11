using System.Collections;
using UnityEngine;

// 목표 집계는 MiniGameManager가 소유합니다. 이 컴포넌트는 하이어라키에 준비한 엔딩 UI·시간·음향만 제어합니다.
public sealed class MainGameAllClear : MonoBehaviour
{
    public enum Phase { Hidden, BlackScreen, BackgroundOnly, Celebrating, ReturningHome }
    [SerializeField] private MiniGameManager miniGameManager;
    [UnityEngine.Serialization.FormerlySerializedAs("overlayCanvas")]
    [SerializeField] private Canvas screenCanvas;
    [SerializeField] private GameObject celebrationRoot;
    [SerializeField] private UnityEngine.UI.RawImage backgroundImage;
    [SerializeField] private RectTransform pixelRoot;
    [SerializeField] private RectTransform[] letters;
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
    private UnityEngine.UI.Image surround;
    private Color surroundColor;
    public Phase CurrentPhase { get; private set; }
    public float CelebrationElapsed => CurrentPhase == Phase.Celebrating ? Time.unscaledTime - celebrationStart : 0f;

    private void Awake()
    {
        // 기존 배경 Image를 검은 화면에도 재사용합니다. 복원 색은 씬의 사용자 설정을 보존합니다.
        surround = celebrationRoot.GetComponent<UnityEngine.UI.Image>();
        surroundColor = surround.color;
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

    private IEnumerator Present()
    {
        // 마지막 미니게임의 카메라를 유지한 매니저가 호출합니다. 같은 viewport·CRT·게임기 이동 경로를 그대로 사용합니다.
        var camera = miniGameManager.MiniGameCamera;
        if (camera == null)
        {
            Debug.LogError("[ALL CLEAR] 게임기 화면에 사용할 미니게임 카메라가 없습니다.", this);
            yield break;
        }
        screenCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        screenCanvas.worldCamera = camera;
        screenCanvas.enabled = true;
        GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = true;
        // 방 화면과 게임기는 유지하고, 게임기 안에서만 검정 → 배경 → 문구 순으로 공개합니다.
        foreach (var letter in letters) letter.gameObject.SetActive(false);
        particles.gameObject.SetActive(false);
        SetBackgroundVisible(false);
        celebrationRoot.SetActive(true);
        CurrentPhase = Phase.BlackScreen;
        // timeScale과 무관한 연출 시간이며, 각 단계에서는 홈 버튼·축하음도 아직 시작하지 않습니다.
        yield return new WaitForSecondsRealtime(blackScreenSeconds);
        SetBackgroundVisible(true);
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

    // 이미 배치된 배경과 바깥 여백의 색만 전환해 별도 검은 Image를 만들지 않습니다.
    private void SetBackgroundVisible(bool visible)
    {
        backgroundImage.gameObject.SetActive(visible);
        surround.color = visible ? surroundColor : Color.black;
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
        // 중간 비활성화·씬 종료에서도 검은색이 원래 배경 설정으로 남지 않게 복원합니다.
        if (surround != null) SetBackgroundVisible(true);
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
