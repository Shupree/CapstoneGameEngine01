using System.Collections;
using UnityEngine;

// 배우의 이동과 애니메이션만 담당합니다. 이벤트 종류·간격·발각 조건과 무관하므로 다른 진입 경로에서도 재사용합니다.
// Mother.controller(Tools > Art > Build Mother Generated Animations로 생성)의 Base Layer 구성과 맞춰 씁니다.
// - Locomotion: Speed(실제 이동 속도, m/s) 블렌드 트리. 0 = Idle, 1.2 = Walk, 4 이상 = Run.
// - Peek·GetUp: 이벤트가 PlayPose로 들어가는 자세 상태. 다음 이동(FollowPath)이나 ShowAt에서 Locomotion으로 돌아옵니다.
public sealed class MotherActorController : MonoBehaviour
{
    public const string LocomotionState = "Locomotion";
    public const string PeekState = "Peek";
    public const string GetUpState = "GetUp";

    [SerializeField] private Transform actorRoot;
    [SerializeField] private Animator animator;
    [SerializeField, Min(0.01f)] private float moveSpeed = 1.2f;
    [SerializeField, Min(1f)] private float turnSpeed = 240f;
    [Tooltip("침대 옆 등에서 LookAt으로 대상 쪽으로 제자리에서 도는 속도(도/초)입니다. 이동 중 회전(Turn Speed)과 별개입니다.")]
    [SerializeField, Min(1f)] private float lookTurnSpeed = 360f;
    // 일반 이동의 Animator.speed입니다. 걷기 클립의 블렌드 트리 배율이 이 값 기준으로 발 속도를 이동 속도에 맞춥니다.
    [SerializeField, Range(0.1f, 1f)] private float runPlaybackSpeed = 0.45f;
    private static readonly int SpeedParameter = Animator.StringToHash("Speed");
    private static readonly int LocomotionHash = Animator.StringToHash(LocomotionState);
    private Coroutine turnRoutine;
    private string activePose;
    public bool IsMoving { get; private set; }
    public bool IsConfigured => actorRoot != null && animator != null;
    // 컴퓨터·천장 등장의 임시 크기와 기는 자세에 사용합니다. 일반 이동과 표시 여부는 이 컨트롤러가 관리합니다.
    internal Transform ActorRoot => actorRoot;
    internal Animator ActorAnimator => animator;

    private void Awake()
    {
        // 원본 프리팹의 Root Motion은 사용하지 않습니다. 이동 거리는 이 컴포넌트가 일관되게 제어합니다.
        if (animator != null) animator.applyRootMotion = false;
        Hide();
    }

    public void ShowAt(Transform point)
    {
        StopTurn();
        actorRoot.SetPositionAndRotation(point.position, point.rotation);
        actorRoot.gameObject.SetActive(true);
        SetMoving(false);
        // 이전 이벤트의 Peek·GetUp 자세가 남지 않도록 서 있는 Locomotion(Idle)에서 바로 시작합니다.
        activePose = null;
        if (animator != null && animator.isActiveAndEnabled) animator.Play(LocomotionHash, 0, 0f);
    }

    // 창문 들이밀기·일어서기처럼 걷지 않는 자세 상태로 들어갑니다. Animator.speed와 IsMoving은 바꾸지 않습니다.
    public void PlayPose(string stateName, float fadeSeconds)
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        activePose = stateName;
        if (fadeSeconds > 0f) animator.CrossFadeInFixedTime(stateName, fadeSeconds, 0);
        else animator.Play(stateName, 0, 0f);
    }

    // 상태 속도가 0인 GetUp처럼 진행도로 움직이는 자세의 재생 위치(0~1)를 지정합니다.
    public void SetPoseProgress(float normalizedTime)
    {
        if (animator == null || !animator.isActiveAndEnabled || activePose == null) return;
        animator.Play(activePose, 0, Mathf.Clamp01(normalizedTime));
    }

    // 창문 등장처럼 걷지 않는 연출용입니다. Inspector 자세의 상하 기울기까지 보간하고 Root Motion 해제 정책을 유지합니다.
    // 몸의 자세는 바꾸지 않으므로, 먼저 PlayPose로 들어간 자세(예: Peek)를 유지한 채 이동합니다.
    public IEnumerator BlendPose(Transform point, float seconds)
    {
        StopTurn();
        SetMoving(false);
        Vector3 startPosition = actorRoot.position;
        Quaternion startRotation = actorRoot.rotation;
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, seconds);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            actorRoot.SetPositionAndRotation(Vector3.Lerp(startPosition, point.position, blend),
                Quaternion.Slerp(startRotation, point.rotation, blend));
            yield return null;
        }
        actorRoot.SetPositionAndRotation(point.position, point.rotation);
    }

    // MainGame 하이어라키의 경로를 따릅니다. 가구를 피해 배치한 중간 지점은 진입/퇴장 경로 양쪽에서 사용할 수 있습니다.
    public IEnumerator FollowPath(Transform[] points) => FollowPath(points, moveSpeed, runPlaybackSpeed);

    // 돌진 등 개별 연출의 속도는 이번 이동에만 적용합니다. 공유 배우의 기본값을 덮어쓰지 않아 다음 일반 방문·취소에 영향을 주지 않습니다.
    public IEnumerator FollowPath(Transform[] points, float movementSpeed, float animationSpeed)
    {
        float speed = Mathf.Max(0.01f, movementSpeed);
        SetMoving(true, speed, animationSpeed);
        foreach (var point in points)
        {
            while (Vector3.Distance(actorRoot.position, point.position) > 0.01f)
            {
                Vector3 direction = point.position - actorRoot.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.0001f)
                    actorRoot.rotation = Quaternion.RotateTowards(actorRoot.rotation,
                        Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
                actorRoot.position = Vector3.MoveTowards(actorRoot.position, point.position, speed * Time.deltaTime);
                yield return null;
            }
            actorRoot.position = point.position;
        }
        SetMoving(false);
    }

    // 침대 옆에서는 플레이어 쪽을 향합니다. Y축 높이 차이 때문에 배우가 기울어지지 않게 합니다.
    // 순간적으로 돌리지 않고 lookTurnSpeed로 제자리에서 돕니다. 이동이 아니므로 IsMoving·Animator.speed(1)는 그대로입니다.
    public void LookAt(Transform target)
    {
        Vector3 direction = target.position - actorRoot.position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f) return;
        StopTurn();
        Quaternion goal = Quaternion.LookRotation(direction);
        if (isActiveAndEnabled) turnRoutine = StartCoroutine(TurnInPlace(goal));
        else actorRoot.rotation = goal;
    }

    private IEnumerator TurnInPlace(Quaternion goal)
    {
        while (Quaternion.Angle(actorRoot.rotation, goal) > 0.5f)
        {
            actorRoot.rotation = Quaternion.RotateTowards(actorRoot.rotation, goal, lookTurnSpeed * Time.deltaTime);
            yield return null;
        }
        actorRoot.rotation = goal;
        turnRoutine = null;
    }

    private void StopTurn()
    {
        if (turnRoutine == null) return;
        StopCoroutine(turnRoutine);
        turnRoutine = null;
    }

    private void SetMoving(bool moving, float movementSpeed = 0f, float? animationSpeed = null)
    {
        IsMoving = moving;
        if (moving) StopTurn();
        if (animator == null) return;
        // 블렌드 트리는 실제 이동 속도로 Walk(일반 1.2 m/s)·Run(돌진)을 고릅니다. 자세 상태였다면 이동과 함께 Locomotion으로 돌아옵니다.
        animator.SetFloat(SpeedParameter, moving ? movementSpeed : 0f);
        if (moving && activePose != null)
        {
            activePose = null;
            if (animator.isActiveAndEnabled) animator.CrossFadeInFixedTime(LocomotionHash, 0.15f, 0);
        }
        // 일반 방문은 runPlaybackSpeed, 돌진은 전달받은 속도로 재생합니다. 관찰·자세·취소 뒤에는 항상 1배로 복원합니다.
        animator.speed = moving ? Mathf.Max(0.1f, animationSpeed ?? runPlaybackSpeed) : 1f;
    }

    public void Hide()
    {
        StopTurn();
        SetMoving(false);
        activePose = null;
        if (actorRoot != null) actorRoot.gameObject.SetActive(false);
    }

    private void OnDisable() => Hide();
}
