using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 실제 로비 버튼의 레이캐스트와 씬 전환을 검증합니다. 테스트 어셈블리에서 메인 코드 연결은 기존처럼 리플렉션을 사용합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameDifficultyTests
    {
        private float originalTimeScale;
        private bool originalRunInBackground;
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnitySetUp]
        public IEnumerator LoadLobby()
        {
            originalTimeScale = Time.timeScale;
            originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.timeScale = 1f;
            Select("Normal");
            TypeOf("MainGameDayTransition").GetMethod("BeginNewSession").Invoke(null, null);
            yield return SceneManager.LoadSceneAsync("Lobby", LoadSceneMode.Single);
            yield return null;
            Assert.That(Find("TitleScreen"), Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            var director = Find("MainGameEventDirector");
            if (director != null) Call(director, "StopEvents");
            var manager = Find("MiniGameManager");
            if (manager != null)
            {
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager");
            if (menu != null) Object.Destroy(menu.gameObject);
            yield return null;
            Select("Normal");
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalRunInBackground;
        }

        [UnityTest]
        public IEnumerator Lobby_StartOnlyRevealsSelector_ArrowSteps_AndTextButtonsAreClickable()
        {
            var title = Find("TitleScreen");
            var selector = Field<GameObject>(title, "difficultySelector");
            Assert.That(selector.activeSelf, Is.False);
            Click("StartButton");
            yield return null;
            Assert.That(selector.activeSelf, Is.True);
            Assert.That(Property<bool>(title, "IsStarting"), Is.False);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Lobby"));
            Assert.That(Field<TMP_Text>(title, "difficultyLabel").text, Is.EqualTo("쉬움"));
            Assert.That(selector.GetComponentsInChildren<UnityEngine.UI.Image>(true), Is.Empty);
            Capture("normal-selector.png");
            yield return null;
            Click("DifficultyArrowButton");
            yield return null;
            Assert.That(Field<TMP_Text>(title, "difficultyLabel").text, Is.EqualTo("보통"));
            Capture("hard-selector.png");
            yield return null;
            Click("DifficultyArrowButton");
            // 표시명만 바뀌고 세 단계의 순서와 양 끝의 이동 제한은 유지됩니다.
            Assert.That(Property<object>(title, "SelectedDifficulty").ToString(), Is.EqualTo("Hardcore"));
            Assert.That(Field<TMP_Text>(title, "difficultyLabel").text, Is.EqualTo("어려움"));
            Assert.That(Field<UnityEngine.UI.Button>(title, "nextDifficultyButton").interactable, Is.False);
            Click("DifficultyLeftButton");
            Click("DifficultyLeftButton");
            Assert.That(Property<object>(title, "SelectedDifficulty").ToString(), Is.EqualTo("Normal"));
            Click("SettingsButton");
            Assert.That(selector.activeSelf, Is.False);
            Assert.That(Property<bool>(title, "IsPanelOpen"), Is.True);
            Call(title, "CloseAllPanels");
            Click("StartButton");
            Assert.That(selector.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator Normal_StartsExistingEventsAndMinigames_WithoutHardOverrides()
        {
            Click("StartButton");
            yield return null;
            Click("DifficultyButton");
            yield return WaitFor(() => Find("MiniGameManager") != null);
            var manager = Find("MiniGameManager");
            var director = Find("MainGameEventDirector");
            Assert.That(Property<object>(director, "AppliedDifficulty").ToString(), Is.EqualTo("Normal"));
            Assert.That(Field<Vector2>(director, "intervalSeconds"), Is.EqualTo(new Vector2(30f, 120f)));
            Assert.That(Field<float>(director, "minimumDelayReduction"), Is.EqualTo(1f));
            // 쉬움의 기존 씬 설정(사용자가 조정한 1초·4초)을 어려움 프로필로 덮어쓰지 않아야 합니다.
            Assert.That(Field<float>(director, "maximumDelayReduction"), Is.EqualTo(4f));
            Assert.That(Field<float>(Find("MotherDoorRushEvent"), "watchSeconds"), Is.EqualTo(2f));
            Assert.That(Weights(director).Values.Sum(), Is.EqualTo(100));
            // 천장에 10%p를 옮겨도 쉬움의 다른 설정과 총 엄마 등장 비중은 유지합니다.
            Assert.That(Weights(director)["MotherDoorVisitEvent"], Is.EqualTo(28));
            Assert.That(Weights(director)["MotherCeilingVisitEvent"], Is.EqualTo(10));
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(3));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            Assert.That(SceneManager.GetSceneByName("MiniGame00").isLoaded, Is.True);
        }

        [UnityTest]
        public IEnumerator Hard_AppliesProfileBeforeFirstCountdown_AndRetryKeepsDifficulty()
        {
            Click("StartButton");
            yield return null;
            Click("DifficultyArrowButton");
            Click("DifficultyButton");
            // 페이드 중 중복 클릭은 새 세션이나 다른 난이도를 만들지 않아야 합니다.
            Call(Find("TitleScreen"), "StartSelectedDifficulty");
            yield return WaitFor(() => Find("MiniGameManager") != null);
            var manager = Find("MiniGameManager");
            var director = Find("MainGameEventDirector");
            AssertHardSettings(director);
            float firstTimer = Property<float>(director, "SecondsUntilNextEvent");
            Assert.That(firstTimer, Is.InRange(15f, 60f));
            yield return null;
            Assert.That(Property<float>(director, "SecondsUntilNextEvent"), Is.EqualTo(firstTimer));
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(3));
            Assert.That(Field<List<string>>(manager, "miniGameSceneNames").Count, Is.EqualTo(18));
            Assert.That(SceneManager.GetSceneByName("MiniGame00").isLoaded, Is.True);
            var reason = Enum.Parse(TypeOf("EGameOverReason"), "CaughtByMother");
            Call(manager, "TriggerGameOver", reason);
            Field<UnityEngine.UI.Button>(manager, "gameOverRetryButton").onClick.Invoke();
            var oldManager = manager;
            yield return WaitFor(() => Find("MiniGameManager") != null && Find("MiniGameManager") != oldManager);
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            AssertHardSettings(director);
            Assert.That((int)TypeOf("MainGameDayTransition").GetProperty("CurrentDay").GetValue(null), Is.EqualTo(2));
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
        }

        private static void AssertHardSettings(MonoBehaviour director)
        {
            Assert.That(Property<object>(director, "AppliedDifficulty").ToString(), Is.EqualTo("Hard"));
            Assert.That(Field<Vector2>(director, "intervalSeconds"), Is.EqualTo(new Vector2(15f, 60f)));
            var weights = Weights(director);
            Assert.That(weights.Values.Sum(), Is.EqualTo(100));
            Assert.That(weights["MotherDoorVisitEvent"] + weights["MotherDoorRushEvent"] + weights["MotherWindowPeekEvent"] +
                weights["MotherClosetVisitEvent"] + weights["MotherComputerVisitEvent"] + weights["MotherCeilingVisitEvent"], Is.EqualTo(90));
            // 천장 등장을 포함한 열 이벤트의 난이도 연결과 안전 이벤트의 발각 계약을 확인합니다.
            Assert.That(Field<float>(Find("MotherCeilingVisitEvent"), "crawlSeconds"), Is.EqualTo(3f));
            Assert.That(Field<float>(Find("MotherDoorVisitEvent"), "detectionDelay"), Is.EqualTo(0.6f));
            Assert.That(Field<float>(Find("MotherDoorRushEvent"), "beforeRushDelay"), Is.EqualTo(0.5f));
            Assert.That(Field<float>(Find("MotherWindowPeekEvent"), "afterFirstKnockDelay"), Is.EqualTo(0.6f));
            Assert.That(Field<float>(Find("MotherClosetVisitEvent"), "beforeRushDelay"), Is.EqualTo(0.25f));
            Assert.That(Field<float>(Find("MotherComputerVisitEvent"), "noiseSeconds"), Is.EqualTo(1f));
            Assert.That(Field<float>(Find("MotherFootstepsOnlyEvent"), "turnaroundDelay"), Is.EqualTo(0.6f));
            Assert.That(Field<float>(Find("MotherClosetScareEvent"), "beforeOpenDelay"), Is.EqualTo(0.6f));
            Assert.That(Field<float>(Find("MotherComputerScareEvent"), "moveOutSeconds"), Is.EqualTo(0.4f));
            Assert.That(Field<float>(Find("MotherWindowScareEvent"), "windowOpenSeconds"), Is.EqualTo(0.6f));
            foreach (string type in new[] { "MotherFootstepsOnlyEvent", "MotherClosetScareEvent", "MotherComputerScareEvent", "MotherWindowScareEvent" })
                Assert.That(Property<bool>(Find(type), "IsDetectionActive"), Is.False);
        }

        private static Dictionary<string, int> Weights(MonoBehaviour director)
        {
            var result = new Dictionary<string, int>();
            foreach (var entry in Field<IEnumerable>(director, "eventEntries"))
            {
                var behaviour = Property<MonoBehaviour>(entry, "Event");
                result[behaviour.GetType().Name] = Property<int>(entry, "Weight");
            }
            return result;
        }

        // 버튼을 직접 Invoke하지 않고 실제 화면 좌표의 UI 레이캐스트를 거쳐 클릭 경로와 겹침을 함께 검증합니다.
        private static void Click(string name)
        {
            Canvas.ForceUpdateCanvases();
            var button = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Single(b => b.name == name);
            var rt = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)), button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0), name + "에 레이캐스트가 닿지 않습니다.");
            Assert.That(hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>(), Is.SameAs(button), name + " 앞을 다른 UI가 가립니다.");
            Assert.That(button.IsInteractable(), Is.True);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void Capture(string file)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/Difficulty-20261207"));
            Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, file));
        }
        private static Type TypeOf(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(TypeOf(name)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name).Invoke(target, args);
        private static void Select(string value) => TypeOf("MainGameDifficultySession").GetMethod("Select").Invoke(null, new[] { Enum.Parse(TypeOf("MainGameDifficulty"), value) });
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "난이도 선택·씬 전환 시간이 초과되었습니다.");
        }
    }
}
