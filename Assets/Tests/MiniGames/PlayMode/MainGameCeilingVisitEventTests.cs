using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 실제 씬의 공용 모델·천장·문을 사용해 성장, 거꾸로 기기, 하강, 발각과 취소 후 복원을 검증합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameCeilingVisitEventTests
    {
        private MonoBehaviour manager, director, visit, mother, door;
        private Transform model;
        private AudioClip shortClip;
        private Vector3 originalScale, originalPosition;
        private Quaternion originalRotation;
        private float originalTimeScale;
        private bool originalBackground;
        private object originalDifficulty;
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [SetUp]
        public void RememberSettings()
        {
            originalTimeScale = Time.timeScale;
            originalBackground = Application.runInBackground;
            originalDifficulty = TypeOf("MainGameDifficultySession").GetProperty("Selected").GetValue(null);
            Time.timeScale = 1f;
            Application.runInBackground = true;
        }

        private IEnumerator LoadHost(string difficulty)
        {
            TypeOf("MainGameDifficultySession").GetMethod("Select").Invoke(null, new[] { Enum.Parse(TypeOf("MainGameDifficulty"), difficulty) });
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            manager = Find("MiniGameManager"); director = Find("MainGameEventDirector"); visit = Find("MotherCeilingVisitEvent");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            manager.enabled = false;
            Field<MiniGameController>(manager, "currentMiniGameController").KeyboardInputEnabled = false;
            Set(manager, "isMiniGameHidden", true);
            Call(director, "StopEvents");
            mother = Field<MonoBehaviour>(visit, "mother"); door = Field<MonoBehaviour>(visit, "exitDoor");
            model = Field<Transform>(mother, "actorRoot");
            originalPosition = model.position; originalRotation = model.rotation; originalScale = model.localScale;
            Assert.That(Field<AudioClip>(visit, "footstepsClip").name, Is.EqualTo("Step_Walk"));
            // 경로와 정상 동작 시간은 그대로 두고 실제 재생 종료를 기다릴 수 있는 짧은 클립만 사용합니다.
            shortClip = AudioClip.Create("Ceiling test footsteps", 5292, 1, 44100, false);
            Set(visit, "footstepsClip", shortClip);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (director != null) Call(director, "StopEvents");
            if (manager != null)
            {
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager"); if (menu != null) Object.Destroy(menu.gameObject);
            yield return null;
            if (shortClip != null) Object.Destroy(shortClip);
            TypeOf("MainGameDifficultySession").GetMethod("Select").Invoke(null, new[] { originalDifficulty });
            Time.timeScale = originalTimeScale; Application.runInBackground = originalBackground;
        }

        [UnityTest] public IEnumerator Normal_GrowsCrawlsDescendsAndLeaves_WithoutEnteringThroughDoor() => FullSequence("Normal");
        [UnityTest] public IEnumerator Hard_AppliesFasterTimings_AndCompletesSameSequence() => FullSequence("Hard");

        // 화면 캡처가 없는 환경에서도 난이도별 접근 음량과 발소리 종료 후의 대기 시간을 검증합니다.
        [UnityTest] public IEnumerator Approach_Normal() => CheckApproach("Normal", 1f);
        [UnityTest] public IEnumerator Approach_Hard() => CheckApproach("Hard", .6f);
        [UnityTest] public IEnumerator Approach_Hardcore() => CheckApproach("Hardcore", .6f);

        private IEnumerator CheckApproach(string difficulty, float delay)
        {
            yield return LoadHost(difficulty);
            var audio = Field<AudioSource>(visit, "footstepsSource");
            float original = audio.volume;
            StartVisit();
            Assert.That(audio.volume, Is.EqualTo(original * .3f).Within(.001f));
            yield return WaitFor(() => Phase == "BeforeAppearance");
            Assert.That(audio.isPlaying, Is.False);
            Assert.That(audio.volume, Is.EqualTo(original));
            float ended = Time.time;
            yield return WaitFor(() => Phase == "Growing");
            Assert.That(Time.time - ended, Is.EqualTo(delay).Within(.15f));
        }

        private IEnumerator FullSequence(string difficulty)
        {
            yield return LoadHost(difficulty);
            Assert.That(Field<float>(visit, "afterFootstepsDelay"), Is.EqualTo(difficulty == "Normal" ? 1f : 0.6f));
            Assert.That(Field<float>(visit, "crawlSeconds"), Is.EqualTo(difficulty == "Normal" ? 4.5f : 3f));
            StartVisit();
            var sound = Field<AudioSource>(visit, "footstepsSource");
            Assert.That(sound.isPlaying, Is.True);
            Assert.That(model.gameObject.activeSelf, Is.False);
            yield return WaitFor(() => Phase == "BeforeAppearance");
            Assert.That(sound.isPlaying || Detecting, Is.False);
            float silentAt = Time.time;
            yield return WaitFor(() => Phase == "Growing");
            Assert.That(Time.time - silentAt, Is.EqualTo(Field<float>(visit, "afterFootstepsDelay")).Within(0.15f));
            Assert.That(Detecting && model.gameObject.activeSelf, Is.True);
            Assert.That(model.localScale.x, Is.LessThan(originalScale.x * 0.05f));
            Assert.That(Property<bool>(door, "IsClosed"), Is.True);
            yield return new WaitForSeconds(Field<float>(visit, "growSeconds") * 0.5f);
            Assert.That(model.localScale.x, Is.InRange(originalScale.x * 0.1f, originalScale.x * 0.9f));
            yield return new WaitForEndOfFrame();
            Capture("growing-" + difficulty + ".png");
            yield return WaitFor(() => Phase == "Crawling");
            Assert.That(model.localScale, Is.EqualTo(originalScale));
            Vector3 from = model.position;
            var forearm = Field<Animator>(mother, "animator").GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Quaternion armBefore = forearm.localRotation;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Distance(from, model.position), Is.GreaterThan(0.02f));
            Assert.That(Quaternion.Angle(armBefore, forearm.localRotation), Is.GreaterThan(5f));
            yield return new WaitForEndOfFrame();
            Capture("ceiling-" + difficulty + ".png");
            var baked = new Mesh();
            float highest = float.NegativeInfinity;
            float highestCrawl = float.NegativeInfinity, highestDescent = float.NegativeInfinity;
            try
            {
                while (Phase == "Crawling" || Phase == "Descending")
                {
                    // 절차적 관절 보정은 LateUpdate에서 끝납니다. Animator의 중간 자세 대신 실제 렌더 시점의 메시를 검사합니다.
                    yield return new WaitForEndOfFrame();
                    if (Phase != "Crawling" && Phase != "Descending") break;
                    if (Phase == "Crawling")
                    {
                        Assert.That(Vector3.Dot(model.forward, Vector3.up), Is.GreaterThan(0.99f));
                        Assert.That(Mathf.Abs(Vector3.Dot(model.up, Vector3.up)), Is.LessThan(0.01f));
                    }
                    float height = HighestVertex(model, baked);
                    highest = Mathf.Max(highest, height);
                    if (Phase == "Crawling") highestCrawl = Mathf.Max(highestCrawl, height);
                    else highestDescent = Mathf.Max(highestDescent, height);
                    Assert.That(Detecting, Is.True);
                    yield return null;
                }
            }
            finally { Object.Destroy(baked); }
            // 첫 위반 프레임에서 중단하지 않고 전체 동작의 최대 높이를 기록해 경로 보정 기준을 확인합니다.
            Assert.That(highest, Is.LessThanOrEqualTo(3.94f), $"천장 아래 표면은 3.9m입니다. 기기 최대 {highestCrawl:F3}m, 하강 최대 {highestDescent:F3}m");
            Assert.That(Phase, Is.EqualTo("Watching"));
            Assert.That(model.position, Is.EqualTo(Field<Transform>(visit, "landingPoint").position));
            Assert.That(Vector3.Dot(model.up, Vector3.up), Is.GreaterThan(0.99f));
            Assert.That(model.localScale, Is.EqualTo(originalScale));
            yield return new WaitForEndOfFrame();
            Capture("landed-" + difficulty + ".png");
            yield return WaitFor(() => Phase == "OpeningExit");
            var route = Field<Transform[]>(visit, "approachExitPath");
            Assert.That(route[route.Length - 1].name, Is.EqualTo("ExitDoorWait"));
            Vector3 wait = model.position;
            while (Phase == "OpeningExit")
            {
                Assert.That(model.position, Is.EqualTo(wait));
                Assert.That(Detecting, Is.True);
                yield return null;
            }
            Assert.That(Phase, Is.EqualTo("Exiting"));
            Assert.That(Property<bool>(door, "IsOpen"), Is.True);
            yield return WaitFor(() => Phase == "Closing");
            Assert.That(model.gameObject.activeSelf, Is.False);
            Assert.That(Detecting, Is.True);
            yield return WaitFor(() => !Property<bool>(visit, "IsRunning"));
            AssertRestored();
            Debug.Log($"[Ceiling visit] {difficulty}: highest animated vertex {highest:F3}m");
        }

        [UnityTest]
        public IEnumerator VisibleGame_IsSafeDuringWarning_ThenGetsRetryAsGrowthStarts()
        {
            yield return LoadHost("Normal");
            Set(manager, "isMiniGameHidden", false);
            Set(visit, "afterFootstepsDelay", 0.2f);
            StartVisit();
            yield return WaitFor(() => Phase == "BeforeAppearance");
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
            yield return WaitFor(() => Property<bool>(manager, "IsGameOver"));
            Assert.That(Property<object>(manager, "GameOverReason").ToString(), Is.EqualTo("CaughtByMother"));
            Assert.That(Field<GameObject>(manager, "gameOverOverlay").activeSelf, Is.True);
            AssertRestored();
        }

        [UnityTest]
        public IEnumerator ForcedReplacementDuringGrowthCrawlAndDescent_RestoresSharedActor()
        {
            yield return LoadHost("Normal");
            Set(visit, "afterFootstepsDelay", 0.02f); Set(visit, "growSeconds", 0.3f);
            Set(visit, "crawlSeconds", 0.4f); Set(visit, "descendSeconds", 0.4f);
            foreach (string phase in new[] { "Growing", "Crawling", "Descending" })
            {
                StartVisit(); yield return WaitFor(() => Phase == phase);
                Assert.That((bool)Call(director, "TryRunEventForDevelopment", Find("MotherDoorVisitEvent")), Is.True);
                Assert.That(Property<bool>(visit, "IsRunning"), Is.False);
                AssertRestored();
                Call(director, "StopEvents");
            }
        }

        private void AssertRestored()
        {
            Assert.That(model.localScale, Is.EqualTo(originalScale));
            Assert.That(Vector3.Distance(model.position, originalPosition), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(model.rotation, originalRotation), Is.LessThan(0.01f));
            Assert.That(model.gameObject.activeSelf || Detecting, Is.False);
            Assert.That(Property<bool>(door, "IsClosed"), Is.True);
            Assert.That(Field<AudioSource>(visit, "footstepsSource").isPlaying, Is.False);
        }

        private static float HighestVertex(Transform root, Mesh baked)
        {
            float highest = float.NegativeInfinity;
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.BakeMesh(baked);
                foreach (var vertex in baked.vertices) highest = Mathf.Max(highest, renderer.transform.TransformPoint(vertex).y);
            }
            Assert.That(float.IsInfinity(highest), Is.False);
            return highest;
        }

        // 플레이어 쪽에서 천장과 책장을 함께 보는 검사용 렌더입니다. 임시 카메라는 저장하지 않고 즉시 정리합니다.
        private void Capture(string file)
        {
            var go = new GameObject("Ceiling inspection camera"); var camera = go.AddComponent<Camera>(); camera.enabled = false;
            camera.transform.position = new Vector3(-2.4f, 1.5f, -2.4f);
            camera.transform.LookAt(new Vector3(1f, 2.6f, -0.9f)); camera.fieldOfView = 65f;
            var target = new RenderTexture(960, 720, 24); var texture = new Texture2D(960, 720, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 960, 720), 0, 0); texture.Apply();
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/Ceiling-20261207"));
                Directory.CreateDirectory(folder); File.WriteAllBytes(Path.Combine(folder, file), texture.EncodeToPNG());
            }
            finally { RenderTexture.active = old; camera.targetTexture = null; target.Release(); Object.Destroy(target); Object.Destroy(texture); Object.Destroy(go); }
        }

        private string Phase => Property<object>(visit, "Phase").ToString();
        private bool Detecting => Property<bool>(visit, "IsDetectionActive");
        private void StartVisit() => Assert.That((bool)Call(director, "TryRunEventForDevelopment", visit), Is.True);
        private static Type TypeOf(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(TypeOf(name)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name).Invoke(target, args);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, PrivateInstance).SetValue(target, value);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "천장 이벤트 대기 시간이 초과되었습니다.");
        }
    }
}
