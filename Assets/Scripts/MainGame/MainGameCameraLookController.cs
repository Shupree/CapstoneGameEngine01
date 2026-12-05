using UnityEngine;
using UnityEngine.InputSystem;

// MainGame 카메라에만 배치합니다. 매니저의 Shift 숨김과 이벤트의 발각 판정이 끝난 뒤 시선을 갱신합니다.
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class MainGameCameraLookController : MonoBehaviour
{
    [SerializeField] private MiniGameManager miniGameManager;

    [Header("Horizontal Look Limits (Relative Degrees)")]
    [Tooltip("왼쪽 입력의 수평 회전 한계(도)입니다. 최초 시선에서 음수 Y축 방향으로 돌아 책상·모니터를 바라봅니다.")]
    [SerializeField, Range(-180f, 0f)] private float leftYawOffset = -50.17f;
    [Tooltip("오른쪽 입력의 수평 회전 한계(도)입니다. 최초 시선에서 양수 Y축 방향으로 돌아 창문을 바라봅니다.")]
    [SerializeField, Range(0f, 180f)] private float rightYawOffset = 30.52f;
    [Tooltip("방향키의 상하좌우 회전 속도(도/초)입니다. 마우스 감도는 Mouse Sensitivity에서 별도로 조절합니다.")]
    [SerializeField, Min(0.01f)] private float rotationSpeedDegreesPerSecond = 66.89351f;

    [Header("Vertical Look Limits (Relative Degrees)")]
    [Tooltip("최초 시선에서 위로 올려다볼 수 있는 최대 각도(도)입니다. 기본값은 20도입니다.")]
    [SerializeField, Range(0f, 89f)] private float lookUpLimitDegrees = 20f;
    [Tooltip("최초 시선에서 아래로 내려다볼 수 있는 최대 각도(도)입니다. 0이면 아래쪽 입력은 최초 시선까지만 돌아옵니다.")]
    [SerializeField, Range(0f, 89f)] private float lookDownLimitDegrees = 0f;

    [Header("Mouse Look")]
    [Tooltip("가로·세로 1픽셀 이동당 회전 각도입니다. 낮출수록 천천히 회전하며 0이면 마우스 시선 조작을 끕니다.")]
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.1f;
    [Tooltip("한 프레임에 각 축에서 무시할 픽셀 수입니다. 높일수록 작은 손떨림을 무시하며 0이면 데드존을 끕니다.")]
    [SerializeField, Min(0f)] private float mouseDeadZonePixels = 2f;

    private Vector3 initialLocalEuler;
    private float currentYawOffset;
    private float currentPitchOffset;
    private MainGameDeveloperTools developerTools;
    private bool hasFocus = true;
    private bool cursorCaptured;
    private int mouseLookResumeFrame;

    // -1=왼쪽(책상), 0=최초 시선, 1=오른쪽(창문)입니다. 마우스와 방향키를 움직인 방향으로 시선을 회전합니다.
    // 조회용 정규화 값만 좌우 범위에 맞춥니다. 실제 이동은 각도 단위로 계산해 정면 통과 시에도 속도가 변하지 않습니다.
    public float CurrentLookAmount => currentYawOffset < 0f ?
        -Mathf.InverseLerp(0f, leftYawOffset, currentYawOffset) : Mathf.InverseLerp(0f, rightYawOffset, currentYawOffset);
    public bool CanLook => miniGameManager != null && miniGameManager.IsMiniGameHidden &&
        !miniGameManager.IsGameOver && !miniGameManager.IsGameFinished && !miniGameManager.IsDayIntroActive;

    private void Awake()
    {
        // MainGame 재생성 때만 기준 시선을 새로 저장합니다. Shift 해제나 미니게임 교체 때 초기화하지 않습니다.
        initialLocalEuler = transform.localEulerAngles;
        developerTools = FindFirstObjectByType<MainGameDeveloperTools>();
    }

    private void LateUpdate()
    {
        // 숨김 여부는 매니저 한 곳에서 결정합니다. 카메라 입력은 Tab 정지·미니게임 로직·이벤트 시간을 바꾸지 않습니다.
        if (!CanLook || !hasFocus)
        {
            SetCursorCaptured(false);
            return;
        }

        // 개발자 메뉴를 펼친 동안에는 커서로 버튼을 조작하고, 메뉴를 닫으면 중앙 고정을 재개합니다.
        SetCursorCaptured(developerTools == null || !developerTools.IsPanelOpen);
        var keyboard = Keyboard.current;
        bool left = keyboard != null && keyboard.leftArrowKey.isPressed;
        bool right = keyboard != null && keyboard.rightArrowKey.isPressed;
        bool up = keyboard != null && keyboard.upArrowKey.isPressed;
        bool down = keyboard != null && keyboard.downArrowKey.isPressed;
        Vector2 mouseDelta = ReadMouseLookDelta();
        float yawDelta = mouseDelta.x;
        float pitchDelta = -mouseDelta.y;
        float keyboardStep = Mathf.Max(0.01f, rotationSpeedDegreesPerSecond) * Time.deltaTime;
        // 축마다 방향키를 우선하여 좌우 키를 누르면서 마우스로 위를 보는 조합도 허용합니다.
        if (left || right)
        {
            int direction = (right ? 1 : 0) - (left ? 1 : 0);
            yawDelta = direction * keyboardStep;
        }
        if (up || down)
            pitchDelta = ((down ? 1 : 0) - (up ? 1 : 0)) * keyboardStep;
        float nextYaw = Mathf.Clamp(currentYawOffset + yawDelta, leftYawOffset, rightYawOffset);
        float nextPitch = Mathf.Clamp(currentPitchOffset + pitchDelta, -lookUpLimitDegrees, lookDownLimitDegrees);
        // 입력이 없어도 실행 중 Inspector에서 좁힌 한도에 맞춥니다. 위치와 FOV는 변경하지 않습니다.
        if (nextYaw == currentYawOffset && nextPitch == currentPitchOffset) return;
        currentYawOffset = nextYaw;
        currentPitchOffset = nextPitch;
        ApplyLookRotation();
    }

    private Vector2 ReadMouseLookDelta()
    {
        var mouse = Mouse.current;
        // 고정 직후 다음 입력 갱신까지 기다려 포커스 복귀·중앙 이동에서 생긴 델타를 버립니다.
        if (mouse == null || !cursorCaptured || Cursor.lockState != CursorLockMode.Locked ||
            Time.frameCount <= mouseLookResumeFrame) return Vector2.zero;
        Vector2 delta = mouse.delta.ReadValue();
        // 각 축의 작은 델타를 따로 버려 좌우 조작 중 미세한 세로 손떨림도 시선을 움직이지 않게 합니다.
        return new Vector2(FilterMouseAxis(delta.x), FilterMouseAxis(delta.y));
    }

    private float FilterMouseAxis(float delta)
    {
        float distance = Mathf.Max(0f, Mathf.Abs(delta) - Mathf.Max(0f, mouseDeadZonePixels));
        // 마우스 델타에는 이미 프레임 동안의 이동량이 들어 있으므로 deltaTime을 다시 곱하지 않습니다.
        return Mathf.Sign(delta) * distance * Mathf.Max(0f, mouseSensitivity);
    }

    private void SetCursorCaptured(bool capture)
    {
        if (cursorCaptured == capture) return;
        cursorCaptured = capture;
        Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !capture;
        if (capture) mouseLookResumeFrame = Time.frameCount + 1;
    }

    private void OnApplicationFocus(bool focused)
    {
        // 창 포커스를 잃으면 즉시 해제하고, 복귀 후 다음 LateUpdate에서 Shift 상태에 맞춥니다.
        hasFocus = focused;
        if (!focused) SetCursorCaptured(false);
    }

    // 씬 종료·컴포넌트 비활성화 뒤에도 커서가 잠긴 상태로 남지 않게 합니다.
    private void OnDisable() => SetCursorCaptured(false);

    private void ApplyLookRotation()
    {
        // 명시적인 상하 입력만 X축에 반영합니다. 좌우 각도에 따른 자동 상향 보정이나 위치·FOV 변경은 없습니다.
        transform.localRotation = Quaternion.Euler(initialLocalEuler + new Vector3(currentPitchOffset, currentYawOffset, 0f));
    }

    private void OnValidate()
    {
        // 방향별 부호를 고정하고 공통 속도를 양수로 제한합니다. 한계 각도를 바꿔도 각속도는 별도로 유지합니다.
        rotationSpeedDegreesPerSecond = Mathf.Max(0.01f, rotationSpeedDegreesPerSecond);
        mouseSensitivity = Mathf.Max(0f, mouseSensitivity);
        mouseDeadZonePixels = Mathf.Max(0f, mouseDeadZonePixels);
        leftYawOffset = Mathf.Clamp(leftYawOffset, -180f, 0f);
        rightYawOffset = Mathf.Clamp(rightYawOffset, 0f, 180f);
        lookUpLimitDegrees = Mathf.Clamp(lookUpLimitDegrees, 0f, 89f);
        lookDownLimitDegrees = Mathf.Clamp(lookDownLimitDegrees, 0f, 89f);
    }
}
