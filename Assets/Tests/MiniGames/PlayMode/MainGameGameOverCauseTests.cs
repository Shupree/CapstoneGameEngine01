using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 저장된 MainGame의 게임오버 원인 화면(GameOverCauseScreen)을 검사합니다.
    // 원인별 문구 → 연출이 끝난 뒤 원인 화면 유지 → 자동으로 다음 일차, 재시작 확정 뒤 Retry 화면이 남지 않는지 확인합니다.
    // 메인 어셈블리 경계는 다른 MainGame 테스트처럼 테스트에서만 리플렉션으로 넘습니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameGameOverCauseTests
    {
        private MonoBehaviour manager, director, cause;
        private float originalTimeScale;
        private bool originalRunInBackground;
        private static Type TransitionType => Type.GetType("MainGameDayTransition, Assembly-CSharp", true);
        private static int CurrentDay => (int)TransitionType.GetProperty("CurrentDay").GetValue(null);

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
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Connect();
            if (manager != null)
            {
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager");
            if (menu != null) Object.Destroy(menu.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene("Game over cause cleanup"));
            foreach (var name in new[] { "MainGame", "MiniGame00", "MiniGame01" })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            TransitionType.GetMethod("BeginNewSession").Invoke(null, null);
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalRunInBackground;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CaughtByMother_NamesTheAppearance_HoldsThenStartsNextDayWithoutRetryFlash()
        {
            var doorVisit = Find("MotherDoorVisitEvent");
            Assert.That((bool)Call(director, "TryRunEventForDevelopment", doorVisit), Is.True);
            yield return null;
            yield return null;
            Call(manager, "TriggerGameOver", Reason("CaughtByMother"));
            Assert.That(Property<string>(cause, "CauseText"), Is.EqualTo("방문을 열고 들어온 엄마에게 들켰다"));
            Assert.That(Field<TMPro.TMP_Text>(cause, "causeLabel").text, Is.EqualTo("방문을 열고 들어온 엄마에게 들켰다"));

            // 점프스케어가 재생되는 동안은 원인 화면 시간을 세지 않습니다(건너뛰어 시간을 줄임).
            var jumpscare = Find("MotherJumpscare");
            Assert.That(Property<bool>(jumpscare, "IsPlaying"), Is.True);
            yield return null;
            Assert.That(Property<float>(cause, "ShownSeconds"), Is.Zero);
            Call(jumpscare, "Stop");
            yield return HoldThenNextDay();
        }

        [UnityTest]
        public IEnumerator LivesDepleted_NamesTheMiniGame_AndWaitsOnCauseScreenAfterCutscene()
        {
            MainGameTestScenes.Load(manager, "MiniGame01");
            yield return WaitFor(() => SceneManager.GetSceneByName("MiniGame01").isLoaded && !Property<bool>(manager, "IsTransitioning"));
            Call(manager, "TriggerGameOver", Reason("LivesDepleted"));
            Assert.That(Property<string>(cause, "CauseText"), Is.EqualTo("'스네이크'에서 마지막 목숨을 잃었다"));

            // 목숨 소진 장면이 끝나도 바로 재시작하지 않고 원인 화면(GAME OVER 오버레이)에 머뭅니다.
            var scene = Find("MotherLivesDepletedScene");
            Assert.That(Property<bool>(scene, "IsPlaying"), Is.True);
            Call(scene, "Stop");
            yield return null;
            yield return null;
            Assert.That(Property<bool>(manager, "IsTransitioning"), Is.False, "연출이 끝나자마자 다음 일차로 넘어가면 안 됩니다.");
            Assert.That(Field<GameObject>(manager, "gameOverOverlay").activeSelf, Is.True);
            yield return HoldThenNextDay();
        }

        [UnityTest]
        public IEnumerator FellAsleep_ExplainsSleep()
        {
            Call(manager, "TriggerGameOver", Reason("FellAsleep"));
            Assert.That(Property<string>(cause, "CauseText"), Is.EqualTo("게임기를 내려놓고 버티다 잠들어 버렸다"));
            var sleep = Find("FallAsleepScene");
            Assert.That(Property<bool>(sleep, "IsPlaying"), Is.True);
            Call(sleep, "Stop");
            yield return HoldThenNextDay();
        }

        // 원인 화면을 Hold Seconds 동안 보여 준 뒤 자동으로 다음 일차를 시작하고, 일차 화면이 준비되면 Retry 오버레이를 끄는지 확인합니다.
        private IEnumerator HoldThenNextDay()
        {
            // 이벤트가 정리된 뒤에도 일차별 기록에는 실제 실패 화면에 표시한 문구가 그대로 남아야 합니다.
            var run = TransitionType.GetProperty("Run").GetValue(null);
            var records = Property<IList>(run, "Days");
            Assert.That(Property<string>(records[0], "FailureReason"), Is.EqualTo(Property<string>(cause, "CauseText")));
            Set(cause, "holdSeconds", 0.6f);
            int day = CurrentDay;
            var overlay = Field<GameObject>(manager, "gameOverOverlay");
            float start = Time.realtimeSinceStartup;
            yield return WaitFor(() => Property<bool>(manager, "IsTransitioning"));
            float waited = Time.realtimeSinceStartup - start;
            Assert.That(waited, Is.GreaterThan(0.45f), "원인 화면을 보여 줄 시간 없이 넘어갔습니다.");
            Assert.That(CurrentDay, Is.EqualTo(day + 1));
            yield return null;
            Assert.That(overlay == null || !overlay.activeSelf, Is.True, "검은 일차 화면 위에 Retry 화면이 남으면 안 됩니다.");
            var oldManager = manager;
            yield return WaitFor(() => Find("MiniGameManager") != null && Find("MiniGameManager") != oldManager);
            Connect();
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        private void Connect()
        {
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            cause = Find("GameOverCauseScreen");
            if (director != null) Call(director, "StopEvents");
        }

        private static object Reason(string name) => Enum.Parse(Type.GetType("EGameOverReason, Assembly-CSharp", true), name);
        private static MonoBehaviour Find(string name) =>
            Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true), FindObjectsInactive.Include) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        private static object Call(object target, string name, params object[] arguments) => target.GetType().GetMethod(name).Invoke(target, arguments);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "게임오버 원인 검증의 상태 전환 시간이 초과되었습니다.");
        }
    }
}
