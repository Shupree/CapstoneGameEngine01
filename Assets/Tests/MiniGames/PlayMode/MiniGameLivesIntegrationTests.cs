using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GE.MiniGames.Snake;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 실제 스네이크 실패와 키 입력으로 개별 재시도와 게임오버 입력 잠금의 경계를 검증합니다.
    public sealed class MiniGameLivesIntegrationTests : InputTestFixture
    {
        private int StartingLives => (int)managerType.GetProperty("StartingLives").GetValue(manager);
        private Keyboard keyboard;
        private Type managerType;
        private MonoBehaviour manager;
        private SnakeGame snake;
        private MethodInfo processFrame;
        private Type buttonsType;
        private MiniGameResult? latestResult;
        private float originalTimeScale;
        private readonly Dictionary<InputActionAsset, InputDevice[]> originalActionDevices = new Dictionary<InputActionAsset, InputDevice[]>();

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            // 씬이 공유하는 UI 액션 에셋도 새 테스트 장치에 바인딩합니다. 이전 테스트의 장치 인덱스를 재사용하지 않습니다.
            originalActionDevices.Clear();
            foreach (var asset in Resources.FindObjectsOfTypeAll<InputActionAsset>())
            {
                originalActionDevices[asset] = asset.devices.HasValue ? asset.devices.Value.ToArray() : null;
                asset.Disable();
                asset.devices = new InputDevice[] { keyboard };
            }
            originalTimeScale = Time.timeScale;
            Time.timeScale = 1f;
        }

        public override void TearDown()
        {
            Time.timeScale = originalTimeScale;
            base.TearDown();
            // 실제 입력 시스템을 복원한 뒤 에셋의 원래 장치 필터도 돌려놓습니다. 씬 파일은 변경하지 않습니다.
            foreach (var entry in originalActionDevices)
            {
                if (entry.Key == null) continue;
                entry.Key.Disable();
                entry.Key.devices = entry.Value;
            }
            originalActionDevices.Clear();
        }

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            // 실제 로비와 같이 시작하고 개별 목숨 소진과 일차 종료를 구분해 기록합니다.
            Type.GetType("MainGameDayTransition, Assembly-CSharp", true).GetMethod("BeginNewSession").Invoke(null, null);
            managerType = Type.GetType("MiniGameManager, Assembly-CSharp", true);
            processFrame = typeof(MiniGameController).GetMethod("ProcessFrame", BindingFlags.Instance | BindingFlags.NonPublic);
            buttonsType = processFrame.GetParameters()[1].ParameterType;
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            manager = Object.FindFirstObjectByType(managerType) as MonoBehaviour;
            Assert.That(manager, Is.Not.Null);
            yield return WaitFor(() => !Field<bool>("isLoading") && Field<string>("currentLoadedMiniGame") != string.Empty);
            MainGameTestScenes.UseSnakeAndSecondGame(manager);
            yield return EnsureSnake();
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives));
            Assert.That(Field<bool>("isGameOver"), Is.False);
        }

        [UnityTearDown]
        public IEnumerator UnloadHost()
        {
            // 재시작 후 생성된 새 매니저도 정리해 시간 정지와 싱글톤이 다음 테스트에 남지 않게 합니다.
            manager = Object.FindFirstObjectByType(managerType) as MonoBehaviour;
            if (manager != null)
            {
                yield return WaitFor(() => !Field<bool>("isLoading"));
                Call("CloseMiniGameImmediately");
                yield return WaitFor(() => !Field<bool>("isLoading"));
                Object.Destroy(manager.gameObject);
            }
            var menuType = Type.GetType("MenuManager, Assembly-CSharp");
            var menu = menuType == null ? null : Object.FindFirstObjectByType(menuType) as MonoBehaviour;
            if (menu != null) Object.Destroy(menu.gameObject);
            foreach (string sceneName in new[] { "MiniGame01", "MiniGame02", "MainGame" })
            {
                Scene scene = SceneManager.GetSceneByName(sceneName);
                if (!scene.IsValid() || !scene.isLoaded) continue;
                if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Lives integration cleanup");
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            Time.timeScale = originalTimeScale;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Failure_CostsOneLife_DuplicateAndStaleResultsAreIgnored_RKeyRetries()
        {
            snake.StartGame();
            FailRun();
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives - 1));
            Assert.That(snake.State, Is.EqualTo(MiniGameState.Failed));
            Assert.That(Field<string>("currentLoadedMiniGame"), Is.EqualTo("MiniGame01"));
            Assert.That(Field<GameObject>("gameOverOverlay").activeSelf, Is.False);
            var oldFailure = latestResult.Value;
            var handler = Field<Action<MiniGameResult>>("currentResultHandler");
            handler(oldFailure);
            Call("OnMiniGameFailed");
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives - 1), "동일 실행의 실패는 한 번만 차감합니다.");

            // R 재시도가 다음 실행 번호를 만들며, 전체 게임의 남은 목숨은 초기화하지 않습니다.
            int failedRun = snake.RunId;
            snake.KeyboardInputEnabled = true;
            yield return Keys();
            yield return Keys(Key.Space);
            Assert.That(snake.State, Is.EqualTo(MiniGameState.Failed));
            yield return Keys(Key.R);
            Assert.That(snake.State, Is.EqualTo(MiniGameState.Playing));
            Assert.That(snake.RunId, Is.EqualTo(failedRun + 1));
            handler(oldFailure);
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives - 1), "이전 재시도의 늦은 결과는 무시합니다.");
            FailRun();
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives - 2));
            Assert.That(Field<bool>("isGameOver"), Is.False);
        }

        [UnityTest]
        public IEnumerator LastFailure_BlocksRetryUntilAutomaticNextDay()
        {
            // 단순 변수 리셋이 아니라 MainGame의 모든 일반 씬 오브젝트가 재생성되는지 확인합니다.
            var marker = new GameObject("MainGame run marker");
            SceneManager.MoveGameObjectToScene(marker, SceneManager.GetSceneByName("MainGame"));
            managerType.GetField("currentClearedCount", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(manager, 5);
            var run = Type.GetType("MainGameDayTransition, Assembly-CSharp", true).GetProperty("Run").GetValue(null);
            var results = (IList)run.GetType().GetProperty("Days").GetValue(run);
            for (int i = 0; i < StartingLives; i++)
            {
                Assert.That(results, Is.Empty);
                snake.StartGame();
                FailRun();
            }
            Assert.That(Field<int>("currentLives"), Is.Zero);
            // 매니저는 마지막 실패 화면을 잠시(0.8초) 보여 준 뒤 GAME OVER로 전환합니다.
            yield return WaitFor(() => Field<bool>("isGameOver"));
            Assert.That(Field<bool>("isGameOver"), Is.True);
            Assert.That(Field<object>("gameOverReason").ToString(), Is.EqualTo("LivesDepleted"));
            // 무작위로 뽑힌 스네이크(01)에서 실패해도 기록에는 당일 진행 순번인 6번째로 한 번만 남습니다.
            Assert.That(results.Count, Is.EqualTo(1));
            Assert.That(results[0].GetType().GetProperty("Stage").GetValue(results[0]), Is.EqualTo(6));
            Assert.That(results[0].GetType().GetProperty("MiniGameTitle").GetValue(results[0]), Is.EqualTo("스네이크"));
            Assert.That(results[0].GetType().GetProperty("FailureReason").GetValue(results[0]), Is.EqualTo("'스네이크'에서 마지막 목숨을 잃었다"));
            Assert.That(snake.State, Is.EqualTo(MiniGameState.Stopped));
            var overlay = Field<GameObject>("gameOverOverlay");
            var button = Field<UnityEngine.UI.Button>("gameOverRetryButton");
            Assert.That(overlay.activeInHierarchy, Is.True);
            Assert.That(overlay.GetComponent<UnityEngine.UI.Image>().color, Is.EqualTo(Color.black));
            Assert.That(overlay.GetComponent<RectTransform>().anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(overlay.GetComponent<RectTransform>().anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(button.interactable || button.gameObject.activeInHierarchy, Is.False);
            Assert.That(overlay.transform.Find("Retry key").gameObject.activeInHierarchy, Is.False);
            var oldManager = manager;
            var oldSnake = snake;
            // 실제 키와 저장된 버튼 콜백 모두 연출 및 실패 원인 표시 시간을 단축할 수 없습니다.
            yield return Keys(Key.R, Key.LeftShift, Key.Tab);
            button.onClick.Invoke();
            Assert.That(Field<bool>("isRestarting"), Is.False);
            Assert.That(Field<bool>("isMiniGameHidden"), Is.False);
            Assert.That(snake.KeyboardInputEnabled, Is.False);
            Assert.That(snake.State, Is.EqualTo(MiniGameState.Stopped));
            var cause = FindMain("GameOverCauseScreen");
            yield return WaitFor(() => (float)cause.GetType().GetProperty("ShownSeconds").GetValue(cause) > 0f);
            yield return Keys();
            yield return Keys(Key.R);
            Assert.That(Field<bool>("isRestarting"), Is.False);
            Assert.That(Field<int>("currentClearedCount"), Is.EqualTo(5));
            yield return WaitForNewHost(oldManager);
            Assert.That(marker == null, Is.True, "기존 MainGame의 일반 오브젝트가 제거되어야 합니다.");
            Assert.That(oldSnake == null, Is.True, "기존 Additive 씬도 제거되어야 합니다.");
            AssertFreshHost();
        }

        [UnityTest]
        public IEnumerator MotherCaughtDuringLoading_IgnoresRepeatedRUntilNextDay()
        {
            // 게임오버 전에 눌러 둔 R과 기존 Space는 Retry를 시작할 수 없습니다.
            yield return Keys(Key.R);
            Call("LoadRandomMiniGame");
            Assert.That(Field<bool>("isLoading"), Is.True);
            TriggerMotherGameOver();
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives), "엄마에게 발각되는 패배는 목숨 차감과 독립적입니다.");
            Assert.That(Field<object>("gameOverReason").ToString(), Is.EqualTo("CaughtByMother"));
            TriggerMotherGameOver();
            var oldManager = manager;
            yield return Keys(Key.R);
            Assert.That(Field<bool>("isRestarting"), Is.False);
            yield return Keys(Key.Space);
            Assert.That(Field<bool>("isRestarting"), Is.False);
            yield return Keys(Key.R);
            Assert.That(Field<bool>("isRestarting"), Is.False);
            yield return WaitFor(() => !Field<bool>("isLoading"));
            Assert.That(Field<MiniGameController>("currentMiniGameController").KeyboardInputEnabled, Is.False);
            yield return WaitForNewHost(oldManager);
            AssertFreshHost();
            // 새 일차 화면 동안에는 R 입력을 받지 않으므로, 화면이 끝나 입력이 복원된 뒤에 검사합니다.
            yield return WaitFor(() => !(bool)managerType.GetProperty("IsTransitioning").GetValue(manager));
            // 발각 연출 중 누른 R을 유지해도 다음 일차의 시작 안내는 대기합니다.
            var freshGame = Field<MiniGameController>("currentMiniGameController");
            Assert.That(freshGame.State, Is.EqualTo(MiniGameState.Ready));
            Assert.That(freshGame.KeyboardInputEnabled, Is.True);
            yield return Keys();
            yield return Keys(Key.R);
            yield return WaitFor(() => Field<string>("currentLoadedMiniGame") != "MiniGame00");
        }

        private static MonoBehaviour FindMain(string name) =>
            Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true)) as MonoBehaviour;

        [UnityTest]
        public IEnumerator HiddenLastFailure_DuringVisit_UsesJumpscareEvenIfVisitEndsDuringFail()
        {
            // 실제 방문 중 게임기를 숨기고 마지막 목숨을 잃은 뒤, FAIL 표시 중에 이벤트가 끝나는 경계를 재현합니다.
            var director = FindMain("MainGameEventDirector");
            var visit = FindMain("MotherDoorVisitEvent");
            yield return Keys(Key.LeftShift);
            Assert.That(Field<bool>("isMiniGameHidden"), Is.True);
            Assert.That(director.GetType().GetMethod("TryRunEventForDevelopment").Invoke(director, new object[] { visit }), Is.True);
            yield return WaitFor(() => visit.GetType().GetProperty("Phase").GetValue(visit).ToString() == "Watching");
            for (int i = 0; i < StartingLives; i++) { snake.StartGame(); FailRun(); }
            Assert.That(Field<int>("currentLives"), Is.Zero);
            Assert.That(Field<bool>("isGameOver"), Is.False);
            director.GetType().GetMethod("StopEvents").Invoke(director, null);
            yield return WaitFor(() => Field<bool>("isGameOver"));
            Assert.That(Field<object>("gameOverReason").ToString(), Is.EqualTo("CaughtByMother"));
            var jump = FindMain("MotherJumpscare");
            var depletion = FindMain("MotherLivesDepletedScene");
            var cause = FindMain("GameOverCauseScreen");
            Assert.That(jump.GetType().GetProperty("IsPlaying").GetValue(jump), Is.True);
            Assert.That(depletion.GetType().GetProperty("IsPlaying").GetValue(depletion), Is.False);
            Assert.That(cause.GetType().GetProperty("CauseText").GetValue(cause), Is.EqualTo("미니게임에 실패한 걸 엄마에게 들켰다"));
            yield return null;
            var hud = FindMain("MainGameArtworkHUD");
            var label = (TMPro.TMP_Text)hud.GetType().GetField("gameOverReason", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hud);
            Assert.That(label.text, Is.EqualTo("실패 원인 · 엄마에게 발각"));
        }

        [UnityTest]
        public IEnumerator SwitchingMiniGames_DoesNotRestoreSpentLives()
        {
            snake.StartGame();
            FailRun();
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives - 1));
            Call("LoadRandomMiniGame");
            yield return WaitFor(() => !Field<bool>("isLoading") && Field<string>("currentLoadedMiniGame") == "MiniGame02");
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives - 1));
            Assert.That(Array.FindAll(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None),
                e => e.enabled).Length, Is.EqualTo(1), "미완성 씬에도 MainGame의 입력 시스템 하나만 활성화되어야 합니다.");
            yield return EnsureSnake();
            snake.StartGame();
            FailRun();
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives - 2));
        }

        // 실제 벽 충돌 규칙을 실행해 정상 실패 결과를 발생시킵니다. 매니저 메서드만 호출하는 모의 실패는 사용하지 않습니다.
        private void FailRun()
        {
            snake.KeyboardInputEnabled = false;
            latestResult = null;
            for (int i = 0; i < 60 && snake.State == MiniGameState.Playing; i++)
                processFrame.Invoke(snake, new[] { (object)0.1f, Enum.ToObject(buttonsType, 0) });
            Assert.That(latestResult.HasValue, Is.True);
            Assert.That(latestResult.Value.Outcome, Is.EqualTo(MiniGameOutcome.Failure));
        }

        private IEnumerator EnsureSnake()
        {
            // 일차 화면(IsDayIntroActive) 동안에는 매니저가 LoadRandomMiniGame 요청을 무시하므로,
            // 다른 MainGame 테스트처럼 전환이 끝난 뒤에 스네이크를 요청합니다.
            yield return WaitFor(() => !(bool)managerType.GetProperty("IsTransitioning").GetValue(manager));
            if (Field<string>("currentLoadedMiniGame") != "MiniGame01")
            {
                // 새 미니게임이 등록되어도 목숨 검증의 대상은 이 실행의 스네이크로 고정합니다.
                MainGameTestScenes.Load(manager, "MiniGame01");
                yield return WaitFor(() => !Field<bool>("isLoading") && Field<string>("currentLoadedMiniGame") == "MiniGame01");
            }
            snake = Object.FindFirstObjectByType<SnakeGame>();
            Assert.That(snake, Is.Not.Null);
            snake.KeyboardInputEnabled = false;
            snake.Completed += result => latestResult = result;
        }

        // 메인 어셈블리의 enum 값을 반사로 전달해 미니게임 테스트 어셈블리와 기존 메인 구조를 분리합니다.
        private void TriggerMotherGameOver()
        {
            var method = managerType.GetMethod("TriggerGameOver");
            method.Invoke(manager, new[] { Enum.Parse(method.GetParameters()[0].ParameterType, "CaughtByMother") });
        }

        private IEnumerator WaitForNewHost(MonoBehaviour oldManager)
        {
            yield return WaitFor(() =>
            {
                var candidate = Object.FindFirstObjectByType(managerType) as MonoBehaviour;
                if (candidate == null || candidate == oldManager) return false;
                manager = candidate;
                return !Field<bool>("isLoading") && Field<string>("currentLoadedMiniGame") != string.Empty;
            });
        }

        private void AssertFreshHost()
        {
            Assert.That(Field<int>("currentLives"), Is.EqualTo(StartingLives));
            Assert.That(Field<int>("currentClearedCount"), Is.Zero);
            Assert.That(Field<bool>("isGameOver"), Is.False);
            Assert.That(Field<GameObject>("gameOverOverlay").activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Object.FindObjectsByType(managerType, FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        private IEnumerator Keys(params Key[] held)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
            yield return null;
            yield return null;
        }

        private T Field<T>(string name) => (T)managerType.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
        private void Call(string name) => managerType.GetMethod(name, BindingFlags.Instance | BindingFlags.Public).Invoke(manager, null);

        // 로드 실패 시 무한 대기하지 않고 실제 시간을 기준으로 제한해 원인을 드러냅니다.
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "MainGame의 씬 전환 시간이 초과되었습니다.");
        }
    }
}
