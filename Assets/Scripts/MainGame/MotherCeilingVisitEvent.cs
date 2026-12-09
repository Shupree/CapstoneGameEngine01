using System.Collections;
using UnityEngine;

// 공용 엄마와 컴퓨터의 기는 자세를 빌려 천장 등장부터 방문 퇴장까지 제어합니다. 발각·Retry는 Director에 맡깁니다.
public sealed class MotherCeilingVisitEvent : MainGameEventBase
{
    public enum VisitPhase { Idle, Footsteps, BeforeAppearance, Growing, Crawling, Descending, Watching, Leaving, OpeningExit, Exiting, Closing }

    [Header("공용 배우와 경고")]
    [SerializeField] private MotherActorController mother;
    [SerializeField] private DoorController exitDoor;
    [SerializeField] private AudioSource footstepsSource;
    [SerializeField] private AudioClip footstepsClip;
    [Header("하이어라키 이동 지점")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("각 지점의 위치·회전은 천장을 기는 모델의 루트 자세입니다. 마지막 지점은 Bedside 위쪽입니다.")]
    [SerializeField] private Transform[] ceilingPath;
    [SerializeField] private Transform landingPoint;
    [SerializeField] private Transform playerLookTarget;
    [Tooltip("마지막 지점은 문 회전 범위 밖의 ExitDoorWait입니다.")]
    [SerializeField] private Transform[] approachExitPath;
    [Tooltip("문이 완전히 열린 뒤 InsideDoor를 거쳐 밖으로 나갑니다.")]
    [SerializeField] private Transform[] exitPath;

    [Header("동작 시간 (초)")]
    [SerializeField, Min(0f), InspectorName("발소리 종료 후 등장 대기")] private float afterFootstepsDelay = 1f;
    [SerializeField, Min(0.01f), InspectorName("작은 크기에서 성장하는 시간")] private float growSeconds = 1f;
    [SerializeField, Min(0.01f), InspectorName("천장 전체 이동 시간")] private float crawlSeconds = 4.5f;
    [SerializeField, Min(0.01f), InspectorName("바닥으로 내려오는 시간")] private float descendSeconds = 1.2f;
    [SerializeField, Min(0f), InspectorName("침대 앞 관찰 시간")] private float watchSeconds = 2f;
    [Header("자세와 퇴장 속도")]
    [SerializeField, Range(0.001f, 1f), InspectorName("등장 시작 크기 비율")] private float startScale = 0.001f;
    [SerializeField, Min(0.1f), InspectorName("기는 동작 재생 배율")] private float crawlAnimationSpeed = 1f;
    [SerializeField, Min(0.01f), InspectorName("퇴장 이동 속도")] private float exitMoveSpeed = 1.8f;
    [SerializeField, Min(0.1f), InspectorName("퇴장 걷기 재생 배율")] private float exitPlaybackSpeed = 0.65f;

    private ComputerCrawlPose crawlPose;
    // 빠른 하강에서도 GetUp의 몸통 전진이 천장에 닿지 않도록 먼저 하강 시간의 60%를 사용합니다.
    private const float GetUpStartProgress = 0.6f;
    private float crawlTime, crawlWeight;
    private Vector3 originalPosition, originalScale;
    private Quaternion originalRotation;
    private AudioClip originalClip;
    private bool originalLoop, hasSavedResources, detectionActive;
    public VisitPhase Phase { get; private set; }
    public override bool IsDetectionActive => IsRunning && detectionActive;
    public override bool CanRun => mother != null && mother.IsConfigured && mother.ActorAnimator.isHuman &&
        exitDoor != null && exitDoor.isActiveAndEnabled && footstepsSource != null && footstepsSource.isActiveAndEnabled &&
        footstepsClip != null && spawnPoint != null && landingPoint != null && playerLookTarget != null &&
        ValidPath(ceilingPath) && ValidPath(approachExitPath) && ValidPath(exitPath);

    // 난이도는 최초 예약 전에 시간·동작 속도만 복사합니다. 공용 배우와 이동 지점은 보통과 어려움에서 같습니다.
    public override void ApplyDifficulty(MainGameDifficultyProfile profile)
    {
        var timing = profile.ceilingVisit;
        afterFootstepsDelay = Mathf.Max(0f, timing.afterFootstepsDelay);
        growSeconds = Mathf.Max(0.01f, timing.growSeconds);
        crawlSeconds = Mathf.Max(0.01f, timing.crawlSeconds);
        descendSeconds = Mathf.Max(0.01f, timing.descendSeconds);
        watchSeconds = Mathf.Max(0f, timing.watchSeconds);
        crawlAnimationSpeed = Mathf.Max(0.1f, timing.crawlAnimationSpeed);
        exitMoveSpeed = Mathf.Max(0.01f, timing.exitMoveSpeed);
        exitPlaybackSpeed = Mathf.Max(0.1f, timing.exitPlaybackSpeed);
    }

    protected override IEnumerator ExecuteEvent()
    {
        var root = mother.ActorRoot;
        originalPosition = root.position;
        originalRotation = root.rotation;
        originalScale = root.localScale;
        originalClip = footstepsSource.clip;
        originalLoop = footstepsSource.loop;
        hasSavedResources = true;
        detectionActive = false;
        mother.Hide();
        exitDoor.SetOpenImmediate(false);
        Phase = VisitPhase.Footsteps;
        // 천장 경고도 공용 발소리를 사용합니다. AudioSource 위치와 실제 재생 종료 대기는 보존합니다.
        footstepsSource.clip = SoundManager.ResolveClip(SoundId.Footsteps, footstepsClip);
        footstepsSource.loop = false;
        footstepsSource.Play();
        while (footstepsSource.isPlaying) yield return null;
        Phase = VisitPhase.BeforeAppearance;
        yield return new WaitForSeconds(afterFootstepsDelay);

        // 관절의 기준 자세는 정상 크기에서 확보합니다. 음수 스케일 대신 지점의 회전으로 상하를 뒤집습니다.
        mother.ShowAt(spawnPoint);
        mother.ActorAnimator.Update(0f);
        crawlPose = new ComputerCrawlPose(mother.ActorAnimator);
        crawlTime = 0f;
        crawlWeight = 1f;
        root.localScale = originalScale * Mathf.Clamp(startScale, 0.001f, 1f);
        detectionActive = true;
        Phase = VisitPhase.Growing;
        yield return BlendTo(spawnPoint, growSeconds, originalScale, false);

        Phase = VisitPhase.Crawling;
        float distance = 0f;
        Vector3 previous = root.position;
        foreach (var point in ceilingPath) { distance += Vector3.Distance(previous, point.position); previous = point.position; }
        foreach (var point in ceilingPath)
        {
            float fraction = distance > 0.0001f ? Vector3.Distance(root.position, point.position) / distance : 1f / ceilingPath.Length;
            yield return BlendTo(point, crawlSeconds * fraction, originalScale, false);
        }

        Phase = VisitPhase.Descending;
        yield return BlendTo(landingPoint, descendSeconds, originalScale, true);
        RestoreCrawlPose();
        mother.ShowAt(landingPoint);
        Phase = VisitPhase.Watching;
        mother.LookAt(playerLookTarget);
        yield return new WaitForSeconds(watchSeconds);

        // 컴퓨터·옷장과 같은 안전 대기 지점에서 문을 열고, 완전 개방 뒤에만 문턱을 통과합니다.
        Phase = VisitPhase.Leaving;
        yield return mother.FollowPath(approachExitPath, exitMoveSpeed, exitPlaybackSpeed);
        Phase = VisitPhase.OpeningExit;
        exitDoor.Open();
        while (!exitDoor.IsOpen) yield return null;
        Phase = VisitPhase.Exiting;
        yield return mother.FollowPath(exitPath, exitMoveSpeed, exitPlaybackSpeed);
        mother.Hide();
        Phase = VisitPhase.Closing;
        exitDoor.Close();
        while (!exitDoor.IsClosed) yield return null;
        detectionActive = false;
        RestoreResources();
        Phase = VisitPhase.Idle;
    }

    // 천장 경로는 전체 시간을 거리 비율로 나눕니다. 하강은 먼저 몸을 낮춘 뒤 회전해 천장을 뚫으며 일어서지 않게 합니다.
    private IEnumerator BlendTo(Transform destination, float seconds, Vector3 targetScale, bool descending)
    {
        var root = mother.ActorRoot;
        Vector3 from = root.position, fromScale = root.localScale;
        Quaternion rotation = root.rotation;
        float elapsed = 0f, duration = Mathf.Max(0.01f, seconds);
        bool getUpStarted = false;
        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float blend = Mathf.SmoothStep(0f, 1f, progress);
            float poseBlend = descending ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GetUpStartProgress, 1f, progress)) : blend;
            root.SetPositionAndRotation(Vector3.Lerp(from, destination.position, blend), Quaternion.Slerp(rotation, destination.rotation, poseBlend));
            root.localScale = Vector3.Lerp(fromScale, targetScale, blend);
            if (descending)
            {
                crawlWeight = 1f - poseBlend;
                // GetUp의 초기 웅크림은 몸통도 앞으로 밀므로 충분히 낮아진 뒤 시작해야 천장 쪽으로 튀어나오지 않습니다.
                if (progress >= GetUpStartProgress)
                {
                    if (!getUpStarted) { mother.PlayPose(MotherActorController.GetUpState, 0f); getUpStarted = true; }
                    mother.SetPoseProgress(poseBlend);
                }
            }
        }
        root.SetPositionAndRotation(destination.position, destination.rotation);
        root.localScale = targetScale;
    }

    private void LateUpdate()
    {
        // Animator 갱신 뒤 컴퓨터와 동일한 팔다리 동작을 적용합니다. 거꾸로 된 루트의 축을 사용하므로 천장을 짚습니다.
        if (crawlPose == null) return;
        crawlTime += Time.deltaTime * crawlAnimationSpeed;
        crawlPose.Apply(mother.ActorRoot, crawlTime, crawlWeight);
    }

    private void RestoreCrawlPose()
    {
        if (crawlPose == null) return;
        crawlPose.Restore();
        crawlPose = null;
    }

    private void RestoreResources()
    {
        RestoreCrawlPose();
        if (!hasSavedResources) return;
        if (mother != null && mother.ActorRoot != null)
        {
            mother.ActorRoot.localScale = originalScale;
            mother.ActorRoot.SetPositionAndRotation(originalPosition, originalRotation);
        }
        if (footstepsSource != null)
        {
            footstepsSource.Stop();
            footstepsSource.clip = originalClip;
            footstepsSource.loop = originalLoop;
        }
        hasSavedResources = false;
    }

    protected override void OnCancelled()
    {
        // 성장·천장 이동·하강 중 취소되어도 작은 크기나 뒤집힌 자세가 다음 공용 배우 이벤트에 남지 않아야 합니다.
        detectionActive = false;
        RestoreResources();
        if (mother != null) mother.Hide();
        if (exitDoor != null) exitDoor.SetOpenImmediate(false);
        Phase = VisitPhase.Idle;
    }

    private static bool ValidPath(Transform[] points) => points != null && points.Length > 0 && System.Array.TrueForAll(points, point => point != null);
}
