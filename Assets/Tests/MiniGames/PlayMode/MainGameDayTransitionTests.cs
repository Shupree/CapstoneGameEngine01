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
    // 실제 Canvas·Galmuri·씬 재시작을 검증하고 유지/페이드/완료 화면을 캡처해 시각 확인에 사용합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameDayTransitionTests
    {
        private MonoBehaviour manager, transition, director;
        private float originalTimeScale;
        private bool originalRunInBackground;
        private static Type TransitionType => Type.GetType("MainGameDayTransition, Assembly-CSharp", true);
        private static int CurrentDay => (int)TransitionType.GetProperty("CurrentDay").GetValue(null);
        private static readonly BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            originalTimeScale = Time.timeScale;
            originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.timeScale = 1f;
            TransitionType.GetMethod("BeginNewSession").Invoke(null, null);
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            Connect();
            yield return WaitFor(() => Phase == "Holding");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (director != null) Call(director, "StopEvents");
            if (manager != null)
            {
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager");
            if (menu != null) Object.Destroy(menu.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene("Day transition cleanup"));
            var scene = SceneManager.GetSceneByName("MainGame");
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalRunInBackground;
            yield return null;
        }

        [UnityTest]
        public IEnumerator FirstDay_CenteredWhiteGalmuri_FadesAndBlocksGameplayUntilComplete()
        {
            var text = Field<TMPro.TMP_Text>(transition, "dayText");
            var group = Field<CanvasGroup>(transition, "fadeGroup");
            var canvas = Field<Canvas>(transition, "overlayCanvas");
            Assert.That(CurrentDay, Is.EqualTo(1));
            Assert.That(text.text, Is.EqualTo("1일차"));
            // 일차 문구는 안내 문구용 둥근모(DungGeunMo SDF)를 씁니다.
            Assert.That(text.font.name, Does.StartWith("DungGeunMo"));
            Assert.That(text.color, Is.EqualTo(Color.white));
            Canvas.ForceUpdateCanvases();
            var center = RectTransformUtility.WorldToScreenPoint(null, text.rectTransform.TransformPoint(text.rectTransform.rect.center));
            Assert.That(center.x, Is.EqualTo(Screen.width * 0.5f).Within(1f));
            Assert.That(center.y, Is.EqualTo(Screen.height * 0.5f).Within(1f));
            Assert.That(group.alpha, Is.EqualTo(1f));
            Assert.That(group.blocksRaycasts && canvas.enabled, Is.True);
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            Assert.That(game.KeyboardInputEnabled, Is.False);
            Assert.That(game.State, Is.EqualTo(MiniGameState.Ready));
            float timer = Property<float>(director, "SecondsUntilNextEvent");
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.False);
            Assert.That((bool)Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame01"), Is.False);
            Call(manager, "StartMiniGameSession");
            Assert.That(Field<string>(manager, "currentLoadedMiniGame"), Is.EqualTo("MiniGame00"));
            Capture("holding.png");
            yield return WaitFor(() => Phase == "Fading" && group.alpha < 0.6f);
            Assert.That(group.alpha, Is.GreaterThan(0f));
            Assert.That(group.blocksRaycasts, Is.True);
            Assert.That(Property<float>(director, "SecondsUntilNextEvent"), Is.EqualTo(timer).Within(0.0001f));
            Assert.That(game.KeyboardInputEnabled, Is.False);
            Capture("fading.png");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(group.alpha, Is.Zero);
            Assert.That(group.blocksRaycasts || canvas.enabled, Is.False);
            Assert.That(game.KeyboardInputEnabled, Is.True);
            Assert.That(game.State, Is.EqualTo(MiniGameState.Ready));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Capture("revealed.png");
            // 캡처 요청이 실제 렌더링을 마친 뒤 저장되도록 프레임을 넘깁니다.
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AutomaticRestart_ShowsDayTwoAndThree_AndIgnoresClicks()
        {
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            // 실제 씬 재시작과 timeScale 0 구간을 지나도 첫날 시작점과 일차별 기록이 남아야 합니다.
            var run = TransitionType.GetProperty("Run").GetValue(null);
            var days = Property<IList>(run, "Days");
            double beforePause = Time.realtimeSinceStartupAsDouble;
            Time.timeScale = 0;
            yield return new WaitForSecondsRealtime(1.1f);
            Time.timeScale = 1;
            for (int expected = 2; expected <= 3; expected++)
            {
                var reason = Enum.Parse(Type.GetType("EGameOverReason, Assembly-CSharp", true), "CaughtByMother");
                Call(manager, "TriggerGameOver", reason);
                Assert.That(days.Count, Is.EqualTo(expected - 1));
                Assert.That(Property<int>(days[expected - 2], "Day"), Is.EqualTo(expected - 1));
                Assert.That(Property<bool>(days[expected - 2], "Cleared"), Is.False);
                var oldManager = manager;
                var button = Field<UnityEngine.UI.Button>(manager, "gameOverRetryButton");
                button.onClick.Invoke();
                button.onClick.Invoke();
                // 2회 클릭으로는 연출을 건너뛰지 못하고, 자동 전환에서만 일차가 올라갑니다.
                Assert.That(CurrentDay, Is.EqualTo(expected - 1));
                yield return WaitFor(() => CurrentDay == expected);
                Assert.That(CurrentDay, Is.EqualTo(expected));
                Assert.That(Field<TMPro.TMP_Text>(transition, "dayText").text, Is.EqualTo($"{expected}일차"));
                Assert.That(Field<CanvasGroup>(transition, "fadeGroup").alpha, Is.EqualTo(1f));
                yield return WaitFor(() => Find("MiniGameManager") != null && Find("MiniGameManager") != oldManager);
                Connect();
                yield return WaitFor(() => Phase == "Holding");
                Assert.That(Property<int>(transition, "DisplayedDay"), Is.EqualTo(expected));
                Assert.That(Field<TMPro.TMP_Text>(transition, "dayText").text, Is.EqualTo($"{expected}일차"));
                Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(Property<int>(manager, "StartingLives")));
                Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
                Assert.That(Field<MiniGameController>(manager, "currentMiniGameController").KeyboardInputEnabled, Is.False);
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            }
            Assert.That(TransitionType.GetProperty("Run").GetValue(null), Is.SameAs(run));
            double end = Time.realtimeSinceStartupAsDouble;
            Call(run, "EndDay", 18, true, end, "스네이크", string.Empty);
            Assert.That(Property<long>(run, "TotalSeconds"), Is.GreaterThanOrEqualTo((long)(end - beforePause) + 2));
            Assert.That(Property<long>(days[2], "Seconds"), Is.LessThan(Property<long>(run, "TotalSeconds")));
            // 새 세션 시작은 누적 Retry와 분리되어 다시 1일차가 됩니다.
            TransitionType.GetMethod("BeginNewSession").Invoke(null, null);
            Assert.That(CurrentDay, Is.EqualTo(1));
        }

        private void Connect()
        {
            manager = Find("MiniGameManager");
            transition = Find("MainGameDayTransition");
            director = Find("MainGameEventDirector");
            Assert.That(transition, Is.Not.Null);
        }

        private static void Capture(string file)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/DayTransition-20261205"));
            Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, file));
        }

        private string Phase => Property<object>(transition, "Phase").ToString();
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name).Invoke(target, args);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "일차 전환 또는 MainGame 재시작 시간이 초과되었습니다.");
        }
    }
}
