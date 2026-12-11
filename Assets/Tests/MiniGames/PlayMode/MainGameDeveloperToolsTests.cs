using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    // 저장된 버튼의 클릭 연결과 실제 Additive 전환을 검증합니다. 메인 타입은 기존 어셈블리에 유지합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameDeveloperToolsTests
    {
        private MonoBehaviour manager, director, visit, tools;
        private Keyboard keyboard;
        private Mouse mouse;
        private AudioClip shortcutTestClip;
        private float originalTimeScale;
        private bool originalRunInBackground;
        private InputSettings.BackgroundBehavior originalBackgroundBehavior;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode originalEditorInputBehavior;
#endif
        private readonly List<InputDevice> disabledDevices = new List<InputDevice>();
        private bool inputRestorePending;

        [SetUp]
        public void Setup()
        {
            originalTimeScale = Time.timeScale;
            originalRunInBackground = Application.runInBackground;
            originalBackgroundBehavior = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            originalEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
#endif
            inputRestorePending = true;
#if UNITY_EDITOR
            // CancelTestRun은 NUnit TearDown을 건너뛸 수 있습니다. 편집 모드 복귀·스크립트 리로드에서도 실제 장치를 복구합니다.
            UnityEditor.EditorApplication.playModeStateChanged += RestoreInputWhenLeavingPlayMode;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += RestoreInputState;
#endif
            // Game 뷰가 비활성일 때도 등록 순간부터 테스트 장치가 입력을 받을 수 있도록 포커스 정책을 먼저 적용합니다.
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            // 실행 중인 입력 시스템과 UI 액션을 유지하면서 실제 장치만 잠시 테스트 장치로 교체합니다.
            foreach (var device in InputSystem.devices.ToArray())
            {
                if (!device.enabled || !(device is UnityEngine.InputSystem.Pointer || device is Keyboard)) continue;
                disabledDevices.Add(device);
                InputSystem.DisableDevice(device);
            }
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown() => RestoreInputState();

#if UNITY_EDITOR
        // 정상 종료와 강제 중단이 같은 복원 경로를 사용하며, 도메인이 사라지기 전에 장치를 돌려놓습니다.
        private void RestoreInputWhenLeavingPlayMode(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode || state == UnityEditor.PlayModeStateChange.EnteredEditMode)
                RestoreInputState();
        }
#endif

        private void RestoreInputState()
        {
            // TearDown과 Editor 콜백이 함께 호출돼도 가상 장치 제거·정책 복원은 한 번만 수행합니다.
            if (!inputRestorePending) return;
            inputRestorePending = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= RestoreInputWhenLeavingPlayMode;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= RestoreInputState;
#endif
            Time.timeScale = originalTimeScale;
            // 공유 액션의 바인딩/활성 상태를 수정하지 않고 장치만 교체·복원하여 UI 입력 수명까지 그대로 검증합니다.
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            foreach (var device in disabledDevices)
                if (device.added) InputSystem.EnableDevice(device);
            disabledDevices.Clear();
            InputSystem.settings.backgroundBehavior = originalBackgroundBehavior;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = originalEditorInputBehavior;
#endif
            Application.runInBackground = originalRunInBackground;
        }

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            // 로비를 거치지 않는 테스트도 매번 새 1일차로 시작합니다.
            DayTransition.GetMethod("BeginNewSession").Invoke(null, null);
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            visit = Find("MotherDoorVisitEvent");
            // 버튼 교체·문 방문 취소의 기존 검증은 문 이벤트를 고정하고, 확률 자체는 전용 테스트에서 확인합니다.
            MainGameTestEvents.UseOnly(director, visit);
            tools = Find("MainGameDeveloperTools");
            Assert.That(tools, Is.Not.Null, "저장된 MainGame에 개발자 도구가 필요합니다.");
            // 시작·Retry 모두 UI와 클릭 영역은 숨기고, P 입력을 받는 루트만 활성 상태로 둡니다.
            Assert.That(tools.gameObject.activeInHierarchy, Is.True);
            Assert.That(Field<GameObject>(tools, "toolsPanel").activeSelf, Is.False);
            Assert.That(Field<UnityEngine.UI.Button>(tools, "menuButton").gameObject.activeSelf, Is.False);
            // 텍스트 바깥의 배경도 그려지지 않고, 보이지 않는 Image가 다른 클릭을 가로채지 않아야 합니다.
            Assert.That(tools.GetComponent<Canvas>().enabled, Is.False);
            Assert.That(tools.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled, Is.False);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            // 일차 전환 완료 뒤 개발자 UI의 다음 갱신까지 기다려 실제 클릭 가능한 상태에서 시작합니다.
            yield return WaitFor(() => Field<UnityEngine.UI.Button>(tools, "menuButton").interactable);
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("Developer tools cleanup"));
            foreach (var name in new[] { "MainGame", "MiniGame01", "MiniGame02", "MiniGame03", "MiniGame04" })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            Time.timeScale = originalTimeScale;
            if (shortcutTestClip != null) Object.Destroy(shortcutTestClip);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StartScreen_EighteenResultsFinishWithoutCountingTitle()
        {
            // 개별 규칙은 각 게임 테스트에 맡기고 여기서는 실제 완료 이벤트 이후의 선택 풀/누적 집계를 검증합니다.
            Call(director, "StopEvents");
            Call(manager, "StartMiniGameSession");
            var visited = new HashSet<string>();
            for (int i = 0; i < 18; i++)
            {
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                var game = Field<MiniGameController>(manager, "currentMiniGameController");
                Assert.That(game.GameId, Is.Not.EqualTo("MiniGame00"));
                Assert.That(visited.Add(game.GameId), Is.True);
                game.StartGame();
                typeof(MiniGameController).GetMethod("Finish", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(game, new object[] { MiniGameOutcome.Success, "회차 흐름 검증" });
                int expected = i + 1;
                yield return WaitFor(() => Property<int>(manager, "CurrentClearedCount") == expected);
            }
            Assert.That(Property<bool>(manager, "IsGameFinished"), Is.True);
            Assert.That(visited.Count, Is.EqualTo(18));
        }

        [UnityTest]
        public IEnumerator StartScreen_RStartsRandomGameWithoutClear()
        {
            // 회차 진입은 00으로 고정되며 R은 클리어 통지 없이 실제 게임을 선택해야 합니다.
            Call(director, "StopEvents");
            var title = Field<MiniGameController>(manager, "currentMiniGameController");
            Assert.That(title.GameId, Is.EqualTo("MiniGame00"));
            Assert.That(Field<List<string>>(manager, "remainingMiniGames").Count, Is.EqualTo(18));
            Call(manager, "OnMiniGameCleared");
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            yield return Keys();
            yield return Keys(Key.R);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning") &&
                Field<MiniGameController>(manager, "currentMiniGameController")?.GameId != "MiniGame00");
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            Assert.That(Field<List<string>>(manager, "remainingMiniGames").Count, Is.EqualTo(17));
        }

        [UnityTest]
        public IEnumerator StartScreen_ButtonAndRetryReturnToNewSession()
        {
            // 저장된 버튼의 실제 포인터 입력과 게임오버 후 새 매니저의 시작 화면을 확인합니다.
            Call(director, "StopEvents");
            var title = Field<MiniGameController>(manager, "currentMiniGameController");
            yield return PointerClick(title.GetComponentInChildren<UnityEngine.UI.Button>());
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Field<MiniGameController>(manager, "currentMiniGameController").GameId, Is.Not.EqualTo("MiniGame00"));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            var oldManager = manager;
            var reason = Type.GetType("EGameOverReason, Assembly-CSharp", true);
            Call(manager, "TriggerGameOver", Enum.Parse(reason, "CaughtByMother"));
            Call(manager, "RestartMainGame");
            yield return WaitFor(() => oldManager == null && Find("MiniGameManager") != null);
            manager = Find("MiniGameManager"); director = Find("MainGameEventDirector");
            visit = Find("MotherDoorVisitEvent"); tools = Find("MainGameDeveloperTools");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning") && Field<MiniGameController>(manager, "currentMiniGameController") != null);
            Assert.That(Field<MiniGameController>(manager, "currentMiniGameController").GameId, Is.EqualTo("MiniGame00"));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            Assert.That(Field<List<string>>(manager, "remainingMiniGames").Count, Is.EqualTo(18));
        }

        [UnityTest]
        public IEnumerator AllMiniGameShortcuts_LoadCorrectScenes_AndStaySeparateFromEvents()
        {
            // 저장된 18개 버튼을 실제 포인터로 눌러 씬 인자와 전환 중 잠금, 진행도 보존을 함께 검증합니다.
            Call(director, "StopEvents");
            yield return ToggleToolsWithKeyboard();
            yield return null;
            var shortcuts = Field<IEnumerable>(tools, "miniGameShortcuts").Cast<object>().ToArray();
            Assert.That(shortcuts.Length, Is.EqualTo(18));
            var panel = Field<GameObject>(tools, "toolsPanel").transform;
            var games = panel.Find("MiniGames - 미니게임");
            var events = panel.Find("VisitEvents - 방문 이벤트");
            Assert.That(games, Is.Not.Null);
            Assert.That(events, Is.Not.Null);
            Assert.That(games.GetComponentsInChildren<UnityEngine.UI.Button>().Length, Is.EqualTo(18));
            // 지정 이벤트 추가 시에도 Inspector에 연결한 버튼 수와 무작위 실행 버튼 한 개를 기준으로 검사합니다.
            int eventShortcutCount = Field<IEnumerable>(tools, "eventShortcuts").Cast<object>().Count();
            Assert.That(events.GetComponentsInChildren<UnityEngine.UI.Button>().Length, Is.EqualTo(eventShortcutCount + 1));
            int lives = Property<int>(manager, "CurrentLives");
            int cleared = Property<int>(manager, "CurrentClearedCount");
            for (int i = 0; i < shortcuts.Length; i++)
            {
                string expected = $"MiniGame{i + 1:00}";
                var button = Field<UnityEngine.UI.Button>(shortcuts[i], "button");
                Assert.That(Field<string>(shortcuts[i], "sceneName"), Is.EqualTo(expected));
                Assert.That(button.transform.parent, Is.SameAs(games));
                Assert.That(button.onClick.GetPersistentEventCount(), Is.EqualTo(1));
                Assert.That(button.onClick.GetPersistentMethodName(0), Is.EqualTo("OpenMiniGame"));
                yield return PointerClick(button);
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                yield return null;
                var game = Field<MiniGameController>(manager, "currentMiniGameController");
                Assert.That(game.GameId, Is.EqualTo(expected));
                Assert.That(game.State, Is.EqualTo(MiniGameState.Ready));
                Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(lives));
                Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.EqualTo(cleared));
            }
        }

        [UnityTest]
        public IEnumerator OpenDeveloperPanel_ReleasesCursorAndBlocksMouseLookUntilClosed()
        {
            // 게임기를 내리고 커서가 잠긴 상태에서도 P로 열면 실제 마우스 버튼 조작이 가능해야 합니다.
            yield return Keys(Key.LeftShift);
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.Locked));
            yield return ToggleToolsWithKeyboard();
            Assert.That(tools.GetComponent<Canvas>().enabled, Is.True);
            Assert.That(tools.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled, Is.True);
            var look = Find("MainGameCameraLookController");
            Assert.That(Property<bool>(look, "CanLook"), Is.True);
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
            Assert.That(Cursor.visible, Is.True);
            var menu = Field<UnityEngine.UI.Button>(tools, "menuButton");
            Vector2 menuPoint = ButtonScreenPosition(menu);
            var roomPoint = new Vector2(Screen.width * 0.65f, Screen.height * 0.55f);

            // 메뉴를 펼친 동안에는 UI 밖으로 포인터를 옮겨도 시선이 돌아가지 않아야 합니다.
            InputSystem.QueueStateEvent(mouse, new MouseState { position = menuPoint });
            yield return null;
            yield return null;
            Assert.That(EventSystem.current.IsPointerOverGameObject(mouse.deviceId), Is.True);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = menuPoint, buttons = 1 });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = roomPoint, delta = roomPoint - menuPoint, buttons = 1 });
            yield return null;
            yield return null;
            Assert.That(Property<float>(look, "CurrentLookAmount"), Is.Zero);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = roomPoint });
            yield return null;
            yield return null;
            yield return PointerClick(menu);
            Assert.That(menu.gameObject.activeSelf, Is.False, "닫은 뒤 상단 버튼도 클릭 영역을 남기지 않아야 합니다.");
            Assert.That(tools.GetComponent<Canvas>().enabled, Is.False);
            Assert.That(tools.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled, Is.False);
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.Locked));
            Assert.That(Cursor.visible, Is.False);
        }

        [UnityTest]
        public IEnumerator SpecificEventButtons_UseMouse_IgnoreWeights_AndPreserveMiniGameProgress()
        {
            yield return ToggleToolsWithKeyboard();
            yield return Keys(Key.LeftShift);
            var shortcuts = Field<IEnumerable>(tools, "eventShortcuts").Cast<object>().ToArray();
            // 천장 등장을 포함한 모든 이벤트를 실제 패널에서 클릭할 수 있어야 합니다.
            Assert.That(shortcuts.Length, Is.EqualTo(10));
            var entries = MainGameTestEvents.Entries(director);
            // 가중치 0인 연출도 직접 재현하되 버튼이 제품 확률이나 현재 미니게임을 바꾸지 않아야 합니다.
            foreach (var entry in entries) MainGameTestEvents.SetWeight(entry, 0);
            Set(manager, "currentLives", 2);
            Set(manager, "currentClearedCount", 5);
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            MonoBehaviour previous = null;
            foreach (var shortcut in shortcuts)
            {
                var button = Field<UnityEngine.UI.Button>(shortcut, "button");
                var selected = Field<MonoBehaviour>(shortcut, "eventBehaviour");
                Assert.That(button.GetComponentInChildren<UnityEngine.UI.Image>(true), Is.Null);
                Assert.That(button.onClick.GetPersistentEventCount(), Is.EqualTo(1));
                Assert.That(button.onClick.GetPersistentMethodName(0), Is.EqualTo("RunEventImmediately"));
                // 같은 버튼을 연속해서 눌러도 이전 실행을 취소한 뒤 처음부터 시작해야 합니다.
                for (int repeat = 0; repeat < 2; repeat++)
                {
                    yield return PointerClick(button);
                    Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(selected));
                    Assert.That(Property<bool>(selected, "IsRunning"), Is.True);
                    Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Running"));
                    Assert.That(Property<float>(director, "SecondsUntilNextEvent"), Is.Zero);
                    Assert.That(entries.Cast<object>().Count(entry => Property<bool>(MainGameTestEvents.Event(entry), "IsRunning")), Is.EqualTo(1));
                }
                if (previous != null) Assert.That(Property<bool>(previous, "IsRunning"), Is.False);
                previous = selected;
                Assert.That(Field<MiniGameController>(manager, "currentMiniGameController"), Is.SameAs(game));
                Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(2));
                Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.EqualTo(5));
                Assert.That(Property<bool>(manager, "IsMiniGameHidden"), Is.True);
                Assert.That(entries.Cast<object>().All(entry => Property<int>(entry, "Weight") == 0), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator SpecificEventSwitches_RejectInvalidTargets_AndCleanUpMovingMotherAndOpenWindow()
        {
            yield return ToggleToolsWithKeyboard();
            yield return Keys(Key.LeftShift);
            var shortcuts = Field<IEnumerable>(tools, "eventShortcuts").Cast<object>().ToArray();
            var rushShortcut = shortcuts.First(item => Field<MonoBehaviour>(item, "eventBehaviour").GetType().Name == "MotherDoorRushEvent");
            var windowShortcut = shortcuts.First(item => Field<MonoBehaviour>(item, "eventBehaviour").GetType().Name == "MotherWindowPeekEvent");
            var footstepsShortcut = shortcuts.First(item => Field<MonoBehaviour>(item, "eventBehaviour").GetType().Name == "MotherFootstepsOnlyEvent");
            var rush = Field<MonoBehaviour>(rushShortcut, "eventBehaviour");
            var windowEvent = Field<MonoBehaviour>(windowShortcut, "eventBehaviour");
            var actor = Find("MotherActorController");
            var model = Field<Transform>(actor, "actorRoot");
            shortcutTestClip = AudioClip.Create("Developer event switch test", 4410, 1, 44100, false);
            Set(rush, "footstepsClip", shortcutTestClip);
            Set(rush, "afterFootstepsDelay", 0f);
            Set(rush, "beforeRushDelay", 0f);
            Set(rush, "rushMoveSpeed", 0.1f);
            Set(Find("DoorController"), "openDuration", 0.1f);
            yield return PointerClick(Field<UnityEngine.UI.Button>(rushShortcut, "button"));
            yield return WaitFor(() => Property<object>(rush, "Phase").ToString() == "Entering");

            // 잘못된 요청은 진행 중인 돌진을 취소하지 않습니다. 비활성/미등록 이벤트는 UI와 API 양쪽에서 거부합니다.
            Assert.That((bool)Call(director, "TryRunEventForDevelopment", (object)null), Is.False);
            windowEvent.enabled = false;
            yield return null;
            Assert.That(Field<UnityEngine.UI.Button>(windowShortcut, "button").interactable, Is.False);
            Assert.That((bool)Call(director, "TryRunEventForDevelopment", windowEvent), Is.False);
            windowEvent.enabled = true;
            var entries = MainGameTestEvents.Entries(director);
            int windowIndex = entries.Cast<object>().ToList().FindIndex(entry => MainGameTestEvents.Event(entry) == windowEvent);
            var removed = entries[windowIndex];
            entries.RemoveAt(windowIndex);
            try { Assert.That((bool)Call(director, "TryRunEventForDevelopment", windowEvent), Is.False); }
            finally { entries.Insert(windowIndex, removed); }
            Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(rush));
            Assert.That(Property<bool>(rush, "IsRunning"), Is.True);

            Set(windowEvent, "knockClip", shortcutTestClip);
            Set(windowEvent, "afterFirstKnockDelay", 0f);
            Set(windowEvent, "afterSecondKnockDelay", 0f);
            Set(windowEvent, "windowOpenSeconds", 0.05f);
            Set(windowEvent, "peekTransitionSeconds", 0.05f);
            Set(windowEvent, "watchSeconds", 10f);
            yield return null;
            yield return PointerClick(Field<UnityEngine.UI.Button>(windowShortcut, "button"));
            Assert.That(Property<bool>(rush, "IsRunning"), Is.False);
            Assert.That(Property<bool>(actor, "IsMoving"), Is.False);
            Assert.That(Property<bool>(Find("DoorController"), "IsClosed"), Is.True);
            Assert.That(model.gameObject.activeSelf, Is.False);
            Vector3 stopped = model.position;
            yield return new WaitForSeconds(0.1f);
            Assert.That(model.position, Is.EqualTo(stopped));
            yield return WaitFor(() => Property<object>(windowEvent, "Phase").ToString() == "Watching");
            Assert.That(model.gameObject.activeSelf, Is.True);
            yield return PointerClick(Field<UnityEngine.UI.Button>(footstepsShortcut, "button"));
            Assert.That(Property<bool>(windowEvent, "IsRunning"), Is.False);
            Assert.That(Property<bool>(Find("WindowController"), "IsClosed"), Is.True);
            Assert.That(Field<AudioSource>(windowEvent, "windowSource").isPlaying, Is.False);
            Assert.That(model.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator MouseClicks_WorkWithLegacyCanvasHidden_AndAfterMiniGameSwitch()
        {
            var legacy = Resources.FindObjectsOfTypeAll<GameObject>().First(go => go.scene.name == "MainGame" && go.name == "UIsRoot");
            legacy.SetActive(false);
            // EventSystem이 숨길 수 있는 Canvas의 자식이면 이 시점부터 실제 마우스 클릭이 모두 사라집니다.
            Assert.That(EventSystem.current, Is.Not.Null);
            Assert.That(EventSystem.current.isActiveAndEnabled, Is.True);
            Assert.That(EventSystem.current.transform.IsChildOf(legacy.transform), Is.False);
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Count(system => system.isActiveAndEnabled), Is.EqualTo(1));

            var panel = Field<GameObject>(tools, "toolsPanel");
            yield return ToggleToolsWithKeyboard();
            Assert.That(panel.activeSelf, Is.True, "P 입력으로 개발자 메뉴가 열려야 합니다.");
            yield return PointerClick(Field<UnityEngine.UI.Button>(tools, "snakeButton"));
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Field<MiniGameController>(manager, "currentMiniGameController").GameId, Is.EqualTo("MiniGame01"));
            Assert.That(Field<MiniGameController>(manager, "currentMiniGameController").State, Is.EqualTo(MiniGameState.Ready));
            yield return ToggleToolsWithKeyboard();
            Assert.That(panel.activeSelf, Is.False);

            // 기존 테스트 Canvas를 잠깐 켜도 같은 EventSystem으로 그 안의 버튼을 처리해야 합니다.
            var page = legacy.GetComponentInChildren(Type.GetType("PageBase, Assembly-CSharp", true), true) as MonoBehaviour;
            page.GetType().GetField("_fakeLoadDuration", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(page, 0f);
            // 보관된 테스트 Canvas는 Raycaster도 꺼져 있으므로, 입력 수명을 검사할 실행 인스턴스에서만 수신을 활성화합니다.
            legacy.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = true;
            // 입력 수명 검사는 보관 Canvas가 다른 게임 UI 뒤에 가려지는 배치에 의존하지 않게 합니다.
            // 테스트 실행 인스턴스만 최상단 Overlay로 준비하며 저장된 MainGame의 UI·카메라는 바꾸지 않습니다.
            var legacyCanvas = legacy.GetComponent<Canvas>();
            legacyCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            legacyCanvas.worldCamera = null;
            legacyCanvas.sortingOrder = short.MaxValue;
            legacy.transform.localScale = Vector3.one;
            legacy.SetActive(true);
            yield return null;
            yield return null;
            var legacyButton = legacy.GetComponentsInChildren<UnityEngine.UI.Button>().First();
            // 숨겨 둔 과거 테스트 화면의 버튼은 화면 밖에 배치되어 있습니다. 입력 수명 검증에서는 실행 인스턴스만 빈 화면 모서리로 옮깁니다.
            Canvas.ForceUpdateCanvases();
            Assert.That(RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)legacyCanvas.transform,
                new Vector2(Screen.width * 0.9f, Screen.height * 0.1f), legacyCanvas.worldCamera, out var legacyPosition), Is.True);
            legacyButton.transform.position = legacyPosition;
            int legacyClicks = 0;
            legacyButton.onClick.AddListener(() => legacyClicks++);
            yield return PointerClick(legacyButton);
            Assert.That(legacyClicks, Is.EqualTo(1), "기존 테스트 UI도 실제 마우스 입력을 받아야 합니다.");
            legacy.SetActive(false);
            yield return ToggleToolsWithKeyboard();
            Assert.That(panel.activeSelf, Is.True, "Canvas를 다시 숨겨도 개발자 도구 입력은 유지되어야 합니다.");
        }

        [UnityTest]
        public IEnumerator AutomaticNextDay_RejectsMouseRetry_AndRestoresDeveloperMenu()
        {
            // 재시작 전 실제 발생 기록을 만들고 새 MainGame에서 확률 이력이 초기화되는지 함께 확인합니다.
            Assert.That((bool)Call(director, "TryRunEventForDevelopment", visit), Is.True);
            var previousEntry = MainGameTestEvents.Entries(director).Cast<object>()
                .First(entry => MainGameTestEvents.Event(entry) == visit);
            Assert.That(Property<int>(previousEntry, "OccurrenceCount"), Is.EqualTo(1));
            var reason = Type.GetType("EGameOverReason, Assembly-CSharp", true);
            Call(manager, "TriggerGameOver", Enum.Parse(reason, "CaughtByMother"));
            Assert.That(Time.timeScale, Is.Zero);
            var oldManager = manager;
            // 기존 재시도 위치를 클릭해도 자동 전환 전에 새 일차가 시작되어서는 안 됩니다.
            var retry = Field<UnityEngine.UI.Button>(manager, "gameOverRetryButton");
            Assert.That(retry.isActiveAndEnabled || retry.interactable, Is.False);
            Vector2 position = RectTransformUtility.WorldToScreenPoint(null, retry.transform.position);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position, buttons = 1 });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            Assert.That(Property<bool>(manager, "IsTransitioning"), Is.False);
            yield return WaitFor(() => Find("MiniGameManager") != null && Find("MiniGameManager") != oldManager);
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            visit = Find("MotherDoorVisitEvent");
            tools = Find("MainGameDeveloperTools");
            Call(director, "StopEvents");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(Property<int>(manager, "StartingLives")));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            foreach (var entry in MainGameTestEvents.Entries(director))
            {
                Assert.That(Property<int>(entry, "OccurrenceCount"), Is.Zero);
                Assert.That(Property<float>(entry, "CurrentProbabilityPercent"),
                    Is.EqualTo(Property<int>(entry, "Weight")).Within(0.0001f));
            }
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Count(system => system.isActiveAndEnabled), Is.EqualTo(1));
            yield return WaitFor(() => Field<UnityEngine.UI.Button>(tools, "menuButton").interactable);
            yield return ToggleToolsWithKeyboard();
            Assert.That(Field<GameObject>(tools, "toolsPanel").activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator AuthoredButtons_SwitchGamesToReadyForR_PreserveProgressAndMotherEvent()
        {
            var panel = Field<GameObject>(tools, "toolsPanel");
            Assert.That(panel.activeSelf, Is.False);
            Assert.That((bool)tools.GetType().GetProperty("IsAvailableInThisBuild").GetValue(null), Is.True);
            yield return ToggleToolsWithKeyboard();
            // 실제 마우스의 다음 클릭처럼 펼친 TMP 그래픽이 Canvas에 등록될 프레임을 기다립니다.
            yield return null;
            Assert.That(panel.activeInHierarchy, Is.True);
            Set(manager, "currentLives", 2);
            Set(manager, "currentClearedCount", 5);
            Click("nextEventButton");
            var active = Property<Object>(director, "ActiveEvent");
            Assert.That(active, Is.Not.Null);

            Click("flappyButton");
            Assert.That(Property<bool>(manager, "IsTransitioning"), Is.True);
            Assert.That(Field<UnityEngine.UI.Button>(tools, "snakeButton").interactable, Is.False);
            Assert.That((bool)Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame01"), Is.False,
                "전환 중 직접 요청해도 중복 로드를 시작하면 안 됩니다.");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var flappy = Field<MiniGameController>(manager, "currentMiniGameController");
            Assert.That(flappy.GameId, Is.EqualTo("MiniGame02"));
            Assert.That(flappy.State, Is.EqualTo(MiniGameState.Ready));
            Assert.That(flappy.Progress, Is.Zero);
            yield return Keys(Key.R);
            Assert.That(flappy.State, Is.EqualTo(MiniGameState.Playing));
            yield return Keys();
            yield return Keys(Key.Tab);
            Assert.That(flappy.State, Is.EqualTo(MiniGameState.Paused));

            Click("snakeButton");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var snake = Field<MiniGameController>(manager, "currentMiniGameController");
            Assert.That(flappy == null, Is.True, "이전 미니게임 인스턴스가 실제로 제거되어야 합니다.");
            Assert.That(snake.GameId, Is.EqualTo("MiniGame01"));
            Assert.That(snake.State, Is.EqualTo(MiniGameState.Ready));
            Assert.That(Property<bool>(manager, "IsMiniGamePaused"), Is.False);
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(2));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.EqualTo(5));
            Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(active));
            Assert.That(Property<bool>(visit, "IsRunning"), Is.True, "미니게임 교체는 엄마 이벤트를 취소하지 않습니다.");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Keys();
            yield return Keys(Key.R);
            Assert.That(snake.State, Is.EqualTo(MiniGameState.Playing));
            yield return ToggleToolsWithKeyboard();
            Assert.That(panel.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator DinoAndSortingButtons_OpenReadyGames_AndPreserveMainGameProgress()
        {
            // 패널이 열린 뒤 텍스트가 렌더링될 프레임을 거쳐 실제 포인터로 이벤트를 실행합니다.
            yield return ToggleToolsWithKeyboard();
            Set(manager, "currentLives", 2);
            Set(manager, "currentClearedCount", 6);
            yield return PointerClick(Field<UnityEngine.UI.Button>(tools, "nextEventButton"));
            var activeEvent = Property<Object>(director, "ActiveEvent");
            Assert.That(activeEvent, Is.SameAs(visit));

            // 두 버튼의 실제 클릭 연결과 교체된 게임의 Ready 상태 및 R 시작을 함께 검증합니다.
            foreach (var entry in new[] { (button: "dinoButton", scene: "MiniGame04"), (button: "sortingButton", scene: "MiniGame03") })
            {
                // 앞 게임의 시작 키를 놓은 뒤 버튼을 누릅니다. 씬 로드 중 테스트 장치의 눌림 상태를 넘기지 않습니다.
                yield return Keys();
                Click(entry.button);
                Assert.That(Field<UnityEngine.UI.Button>(tools, "dinoButton").interactable, Is.False);
                Assert.That(Field<UnityEngine.UI.Button>(tools, "sortingButton").interactable, Is.False);
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                yield return null;
                var game = Field<MiniGameController>(manager, "currentMiniGameController");
                Assert.That(game.GameId, Is.EqualTo(entry.scene));
                Assert.That(game.State, Is.EqualTo(MiniGameState.Ready));
                Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(2));
                Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.EqualTo(6));
                Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(activeEvent));
                Assert.That(Property<bool>(visit, "IsRunning"), Is.True);
                yield return Keys();
                yield return Keys(Key.R);
                Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
            }
        }

        [UnityTest]
        public IEnumerator ImmediateEvent_CancelsCurrentMovementAndRestartsWithoutOverlap()
        {
            yield return Keys(Key.LeftShift);
            yield return ToggleToolsWithKeyboard();
            yield return null;
            Set(visit, "afterFootstepsDelay", 0f);
            Set(visit, "detectionDelay", 30f);
            var actor = Find("MotherActorController");
            Set(actor, "moveSpeed", 0.1f);
            Click("nextEventButton");
            yield return WaitFor(() => Property<object>(visit, "Phase").ToString() == "Entering");
            var model = Field<Transform>(actor, "actorRoot");
            yield return null;
            Vector3 previousPosition = model.position;
            // 새 경고 재생 동안 예전 이동 코루틴이 살아 있지 않은지도 함께 확인합니다.
            Click("nextEventButton");
            Assert.That(Property<object>(visit, "Phase").ToString(), Is.EqualTo("Footsteps"));
            Assert.That(model.gameObject.activeSelf, Is.False);
            Assert.That(Property<bool>(actor, "IsMoving"), Is.False);
            Assert.That(Property<bool>(Find("DoorController"), "IsClosed"), Is.True);
            yield return new WaitForSeconds(0.2f);
            Assert.That(model.position, Is.EqualTo(previousPosition));
            Assert.That(Property<bool>(visit, "IsRunning"), Is.True);
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Running"));
            Assert.That(Property<float>(director, "SecondsUntilNextEvent"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator GameOver_DisablesToolsAndRejectsDirectRequests()
        {
            yield return ToggleToolsWithKeyboard();
            var reason = Type.GetType("EGameOverReason, Assembly-CSharp", true);
            Call(manager, "TriggerGameOver", Enum.Parse(reason, "CaughtByMother"));
            yield return null;
            Assert.That(Field<GameObject>(tools, "toolsPanel").activeSelf, Is.False);
            foreach (var button in tools.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                Assert.That(button.interactable, Is.False);
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.False);
            Assert.That((bool)Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame02"), Is.False);
            Call(tools, "RunNextEventImmediately");
            Call(tools, "OpenSnakeMiniGame");
            foreach (var shortcut in Field<IEnumerable>(tools, "eventShortcuts"))
            {
                var selected = Field<MonoBehaviour>(shortcut, "eventBehaviour");
                Assert.That((bool)Call(director, "CanRunEventForDevelopment", selected), Is.False);
                Assert.That((bool)Call(director, "TryRunEventForDevelopment", selected), Is.False);
                Call(tools, "RunEventImmediately", selected);
            }
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Stopped"));
            Assert.That(Property<bool>(manager, "IsTransitioning"), Is.False);
        }

        [UnityTest]
        public IEnumerator InspectorDurations_AreUsedForNextWaitAndBedsideWatch()
        {
            yield return Keys(Key.LeftShift);
            Set(director, "intervalSeconds", new Vector2(0.1f, 0.1f));
            CallPrivate(director, "ScheduleNextEvent");
            Assert.That(Property<float>(director, "SecondsUntilNextEvent"), Is.EqualTo(0.1f).Within(0.0001f));
            Set(visit, "afterFootstepsDelay", 0f);
            Set(visit, "watchSeconds", new Vector2(0.25f, 0.25f));
            Set(Find("MotherActorController"), "moveSpeed", 30f);
            yield return WaitFor(() => Property<object>(visit, "Phase").ToString() == "Watching");
            float started = Time.time;
            yield return WaitFor(() => Property<object>(visit, "Phase").ToString() == "Leaving");
            Assert.That(Time.time - started, Is.InRange(0.23f, 0.4f));
        }

        // 실제 입력 액션 → InputSystemUIInputModule → EventSystem → Button 경로를 밟습니다. onClick/ExecuteEvents를 직접 호출하지 않습니다.
        [UnityTest]
        public IEnumerator AllClear_KeepsConsoleRaised_ShowsInMiniGameScreen_AndReturnsHome()
        {
            // 18번째 실제 성공 콜백부터 검증합니다. 마지막 미니게임의 PASS·클리어음 대기도 생략하지 않습니다.
            Call(director, "StopEvents");
            Assert.That((bool)Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame01"), Is.True);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Set(manager, "currentClearedCount", 17);
            var ending = Find("MainGameAllClear");
            Assert.That(ending, Is.Not.Null);
            var endingCanvas = ending.GetComponent<Canvas>();
            Assert.That(endingCanvas.enabled, Is.False);
            Assert.That(ending.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled, Is.False);
            var miniCamera = Field<Camera>(manager, "currentMiniGameCamera");
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            game.StartGame();
            typeof(MiniGameController).GetMethod("Finish", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(game, new object[] { MiniGameOutcome.Success, "18번째 성공 연출 검증" });
            yield return WaitFor(() => Property<bool>(manager, "IsGameFinished"));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.EqualTo(18));
            var handheld = Find("HandheldConsoleView");
            // 마지막 성공 직후 게임기는 든 채 같은 카메라 안에서 검은 화면부터 시작합니다.
            Assert.That(Property<object>(ending, "CurrentPhase").ToString(), Is.EqualTo("BlackScreen"));
            Assert.That(Property<float>(handheld, "LoweredAmount"), Is.Zero);
            Assert.That(endingCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            Assert.That(endingCanvas.worldCamera, Is.SameAs(miniCamera));
            Assert.That(miniCamera.enabled, Is.True);
            Assert.That(miniCamera.rect, Is.EqualTo(Property<Rect>(manager, "MiniGameContentViewportRect")));
            Assert.That(SceneManager.GetSceneByName("MiniGame01").isLoaded, Is.True);
            Assert.That(ending.transform.Find("BlackFade"), Is.Null);
            Assert.That(game.State, Is.EqualTo(MiniGameState.Stopped));
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Stopped"));
            Assert.That(game.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).All(canvas => !canvas.enabled), Is.True);
            var openEnding = Field<UnityEngine.UI.Button>(ending, "endingButton");
            long finishedAt = Property<long>(CurrentRun, "TotalSeconds");
            var background = Field<UnityEngine.UI.RawImage>(ending, "backgroundImage");
            var surround = Field<GameObject>(ending, "celebrationRoot").GetComponent<UnityEngine.UI.Image>();
            var glyphs = Field<RectTransform[]>(ending, "letters");
            var effects = Field<MonoBehaviour>(ending, "particles");
            float blackAt = Time.unscaledTime;
            // 단계 사이에 배경·문구·축하 효과가 먼저 새어 나오거나 엔딩 버튼을 클릭할 수 없어야 합니다.
            while (Property<object>(ending, "CurrentPhase").ToString() == "BlackScreen")
            {
                Assert.That(background.gameObject.activeInHierarchy, Is.False);
                Assert.That(surround.color, Is.EqualTo(Color.black));
                Assert.That(glyphs.All(glyph => !glyph.gameObject.activeInHierarchy), Is.True);
                Assert.That(effects.gameObject.activeInHierarchy, Is.False);
                Assert.That(Field<AudioSource>(ending, "celebrationAudio").isPlaying, Is.False);
                Assert.That(openEnding.gameObject.activeInHierarchy, Is.False);
                yield return null;
            }
            Assert.That(Time.unscaledTime - blackAt, Is.GreaterThanOrEqualTo(0.44f));
            Assert.That(Property<object>(ending, "CurrentPhase").ToString(), Is.EqualTo("BackgroundOnly"));
            float backgroundAt = Time.unscaledTime;
            while (Property<object>(ending, "CurrentPhase").ToString() == "BackgroundOnly")
            {
                Assert.That(background.gameObject.activeInHierarchy, Is.True);
                // 배경을 공개해도 100×75 마스크 밖의 여백은 검정이어야 합니다.
                Assert.That(surround.color, Is.EqualTo(Color.black));
                Assert.That(glyphs.All(glyph => !glyph.gameObject.activeInHierarchy), Is.True);
                Assert.That(effects.gameObject.activeInHierarchy, Is.False);
                Assert.That(Field<AudioSource>(ending, "celebrationAudio").isPlaying, Is.False);
                Assert.That(openEnding.gameObject.activeInHierarchy, Is.False);
                yield return null;
            }
            Assert.That(Time.unscaledTime - backgroundAt, Is.GreaterThanOrEqualTo(0.44f));
            Assert.That(Property<object>(ending, "CurrentPhase").ToString(), Is.EqualTo("Celebrating"));
            float visibleAt = Time.unscaledTime;
            Assert.That(surround.color, Is.EqualTo(Color.black));
            Assert.That(openEnding.gameObject.activeSelf, Is.False);
            Assert.That(Field<AudioSource>(ending, "celebrationAudio").isPlaying, Is.True);
            Assert.That(effects.gameObject.activeInHierarchy, Is.True);
            Assert.That(glyphs.Length, Is.EqualTo(8));
            Assert.That(glyphs[0].GetComponent<UnityEngine.UI.RawImage>().texture.name, Is.EqualTo("clear_A"));
            // 화면 밖 안내 문구는 둥근모(DungGeunMo SDF)를 씁니다.
            Assert.That(openEnding.GetComponentInChildren<TMPro.TMP_Text>(true).font.name, Does.Contain("DungGeunMo"));
            yield return WaitFor(() => openEnding.gameObject.activeInHierarchy && openEnding.interactable);
            Assert.That(Time.unscaledTime - visibleAt, Is.GreaterThanOrEqualTo(0.94f));
            Assert.That(openEnding.GetComponentInChildren<TMPro.TMP_Text>(true).text, Is.EqualTo("엔딩"));
            // 방 전체가 아닌 미니게임 viewport 안에 네 모서리가 들어가는지 실제 화면 좌표로 검사합니다.
            var corners = new Vector3[4];
            ((RectTransform)endingCanvas.transform).GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                Vector2 point = RectTransformUtility.WorldToScreenPoint(miniCamera, corner);
                Assert.That(point.x, Is.InRange(miniCamera.pixelRect.xMin - 1f, miniCamera.pixelRect.xMax + 1f));
                Assert.That(point.y, Is.InRange(miniCamera.pixelRect.yMin - 1f, miniCamera.pixelRect.yMax + 1f));
            }
            Assert.That(Property<float>(handheld, "LoweredAmount"), Is.Zero);
            var oldManager = manager;
            // 글자 오른쪽의 빈 박스도 실제 포인터 진입과 클릭을 받고, 호버하면 배경만 밝아져야 합니다.
            var box = openEnding.GetComponent<UnityEngine.UI.Image>();
            Assert.That(openEnding.targetGraphic, Is.SameAs(box));
            Assert.That(box.raycastTarget, Is.True);
            Assert.That(openEnding.GetComponentInChildren<TMPro.TMP_Text>().raycastTarget, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.zero });
            yield return new WaitForSecondsRealtime(.2f);
            float normal = box.canvasRenderer.GetColor().grayscale;
            var edge = RectTransformUtility.WorldToScreenPoint(miniCamera, box.rectTransform.TransformPoint(new Vector3(14, 0, 0)));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = edge });
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(box.canvasRenderer.GetColor().grayscale, Is.GreaterThan(normal));
            yield return PointerClick(openEnding, edge);
            Assert.That(Property<object>(ending, "CurrentPhase").ToString(), Is.EqualTo("FadingOut"));
            var fade = Field<UnityEngine.UI.Image>(ending, "endingFade");
            Assert.That(fade.canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            yield return WaitFor(() => fade.color.a > .25f);
            Assert.That(fade.color.a, Is.LessThan(1));
            Assert.That(endingCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            Call(ending, "ShowEnding");
            yield return WaitFor(() => Property<object>(ending, "CurrentPhase").ToString() == "FadingIn");
            Assert.That(fade.color.a, Is.GreaterThan(.9f));
            Assert.That(fade.canvas.sortingOrder, Is.GreaterThan(endingCanvas.sortingOrder));
            yield return WaitFor(() => fade.color.a < .6f);
            yield return WaitFor(() => Property<object>(ending, "CurrentPhase").ToString() == "Ending");
            yield return null;
            Assert.That(fade == null, Is.True);
            // 첫 클릭은 검은 전체 화면에 기록을 펼치고, 두 번째 버튼에서만 로비로 돌아갑니다.
            Assert.That(endingCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(Property<object>(ending, "CurrentPhase").ToString(), Is.EqualTo("Ending"));
            Assert.That(Property<long>(CurrentRun, "TotalSeconds"), Is.EqualTo(finishedAt));
            Assert.That(Field<AudioSource>(ending, "celebrationAudio").isPlaying, Is.False);
            Assert.That(surround.color, Is.EqualTo(Color.black));
            var records = Find("MainGameEnding").transform;
            Assert.That(records.parent.Find("EndingScrollControls"), Is.Null, "한 화면에 들어오면 조작부가 필요 없습니다.");
            Assert.That(records.Find("ClearDay").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("1일차 클리어"));
            Assert.That(records.Find("Day1Stage").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("18번째"));
            Assert.That(records.Find("Day1Title").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("스네이크"));
            Assert.That(records.Find("Day1Result").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("클리어"));
            Assert.That(records.Find("Day1Time").GetComponent<TMPro.TMP_Text>().font.name, Does.Contain("DungGeunMo"));
            Assert.That(records.GetComponentsInChildren<UnityEngine.UI.RawImage>().Select(g => g.texture.name),
                Is.EqualTo($"{finishedAt / 60:00}{finishedAt % 60:00}".Select(d => "ui_2d_" + d)));
            var home = records.Find("HomeButton").GetComponent<UnityEngine.UI.Button>();
            Assert.That(home.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo("홈으로"));
            yield return PointerClick(home);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "Lobby");
            Assert.That(oldManager == null, Is.True, "완료한 매니저가 Lobby까지 살아남으면 다음 MainGame 진입이 막힙니다.");
            Assert.That(SceneManager.GetSceneByName("MainGame").isLoaded, Is.False);
            Assert.That(SceneManager.GetSceneByName("MiniGame01").isLoaded, Is.False);
            // 로비의 공통 시작 API로 재진입해 새로운 목숨·클리어 수·일차가 준비되는지 확인합니다.
            Call(Find("MenuManager"), "NextScene");
            yield return WaitFor(() => Find("MiniGameManager") != null);
            manager = Find("MiniGameManager"); director = Find("MainGameEventDirector");
            visit = Find("MotherDoorVisitEvent"); tools = Find("MainGameDeveloperTools");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            // 재진입 시 현재 난이도에 설정된 시작 목숨으로 복원되어야 합니다.
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(Property<int>(manager, "StartingLives")));
            Assert.That(Field<MiniGameController>(manager, "currentMiniGameController").GameId, Is.EqualTo("MiniGame00"));
            var transition = Find("MainGameDayTransition");
            Assert.That(Property<int>(transition, "DisplayedDay"), Is.EqualTo(1));
            Assert.That(Property<IEnumerable>(CurrentRun, "Days"), Is.Empty);
            Assert.That(Find("MainGameAllClear").GetComponent<Canvas>().enabled, Is.False);
        }

        // 하루씩 실제로 기다리지 않고 과거 시각을 넣어 세 자리 분, 일차별 경과 시간과 긴 목록의 양 끝을 검증합니다.
        [UnityTest]
        public IEnumerator AllClear_LongRun_ShowsDifficultyAndScrollsAfterFiveSeconds()
        {
            Call(director, "StopEvents");
            Assert.That((bool)Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame01"), Is.True);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var session = Type.GetType("MainGameDifficultySession, Assembly-CSharp", true);
            var selected = session.GetProperty("Selected").GetValue(null);
            var select = session.GetMethod("Select");
            double start = Time.realtimeSinceStartupAsDouble - 6123.1;
            DayTransition.GetMethod("BeginNewSession").Invoke(null, null);
            var run = CurrentRun;
            try
            {
                select.Invoke(null, new[] { Enum.Parse(selected.GetType(), "Hardcore") });
                for (int i = 1; i <= 8; i++)
                {
                    double dayStart = start + (i - 1) * 860;
                    Call(run, "BeginDay", i, dayStart);
                    if (i == 8) break;
                    Call(run, "EndDay", i + 1, false, dayStart + 61 * i, "물고기 헤엄치기",
                        i % 2 == 0 ? "방문을 벌컥 열고 뛰어든 엄마에게 들켰다" : "'물고기 헤엄치기'에서 마지막 목숨을 잃었다");
                    DayTransition.GetMethod("AdvanceDay").Invoke(null, null);
                }
            }
            finally
            {
                // 로비의 선택이 바뀌어도 현재 기록에는 시작 시 확정한 난이도가 남아야 합니다.
                select.Invoke(null, new[] { selected });
            }
            Set(manager, "currentClearedCount", 17);
            Call(manager, "OnMiniGameCleared");
            var ending = Find("MainGameAllClear");
            var button = Field<UnityEngine.UI.Button>(ending, "endingButton");
            yield return WaitFor(() => button.isActiveAndEnabled && button.interactable);
            yield return PointerClick(button);
            yield return WaitFor(() => Property<object>(ending, "CurrentPhase").ToString() == "Ending");
            var records = (RectTransform)Find("MainGameEnding").transform;
            Assert.That(records.Find("Difficulty").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("난이도  어려움"));
            Assert.That(records.Find("ClearDay").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("8일차 클리어"));
            Assert.That(records.Find("Day1Time").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("01분 01초"));
            Assert.That(records.Find("Day7Time").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("07분 07초"));
            Assert.That(records.Find("Day7Stage").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("8번째"));
            Assert.That(records.Find("Day7Title").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("물고기 헤엄치기"));
            Assert.That(records.Find("Day7Result").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("'물고기 헤엄치기'에서 마지막 목숨을 잃었다"));
            foreach (var label in records.GetComponentsInChildren<TMPro.TMP_Text>())
                Assert.That(label.isTextOverflowing, Is.False, label.name);
            Assert.That(records.Find("Day8Time").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("01분 43초"));
            Assert.That(records.GetComponentsInChildren<UnityEngine.UI.RawImage>().Select(g => g.texture.name),
                Is.EqualTo("10203".Select(d => "ui_2d_" + d)));
            Time.timeScale = 0;
            // 자동 재생 대기 중에는 키·휠·드래그로 기록을 건너뛸 수 없습니다.
            var center = new Vector2(Screen.width, Screen.height) * .5f;
            yield return DragEnding(center, Screen.height * .1f);
            yield return Keys(Key.S);
            yield return Keys();
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.down });
            yield return null;
            Assert.That(records.parent.Find("EndingScrollControls"), Is.Null);
            yield return new WaitForSecondsRealtime(4f);
            Assert.That(records.anchoredPosition.y, Is.Zero);
            yield return WaitFor(() => records.anchoredPosition.y > 0);
            float end = records.rect.height - ((RectTransform)records.parent).rect.height;
            Assert.That(records.anchoredPosition.y, Is.LessThan(end));
            yield return WaitFor(() => records.anchoredPosition.y >= end);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end).Within(.1f));
            var home = records.Find("HomeButton").GetComponent<UnityEngine.UI.Button>();
            Assert.That(ButtonScreenPosition(home).y, Is.InRange(1f, Screen.height * .2f));
            // 자동 재생이 끝나도 오른쪽 조작부를 만들지 않고 본문 자체를 움직입니다.
            Assert.That(records.parent.Find("EndingScrollControls"), Is.Null);
            Assert.That(records.parent.GetComponentInChildren<UnityEngine.UI.Scrollbar>(true), Is.Null);
            yield return Keys(Key.W);
            yield return Keys();
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end - 46f).Within(.1f));
            yield return Keys(Key.S);
            yield return Keys();
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end).Within(.1f));
            // 홈 버튼에서 시작한 드래그도 화면 배율에 맞춰 본문만 이동하고 로비로 넘어가지 않습니다.
            float scale = records.GetComponentInParent<Canvas>().scaleFactor;
            yield return DragEnding(ButtonScreenPosition(home), -40f * scale);
            Assert.That(Property<object>(ending, "CurrentPhase").ToString(), Is.EqualTo("Ending"));
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end - 40f).Within(.1f));
            yield return DragEnding(center, 20f * scale);
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end - 20f).Within(.1f));
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.up });
            yield return null;
            yield return null;
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end - 66f).Within(.1f));
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.down });
            yield return null;
            yield return null;
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end - 20f).Within(.1f));
            // 양 끝에서 더 끌어도 빈 화면이 나오지 않고 키를 길게 누른 뒤에도 같은 경계를 지킵니다.
            yield return DragEnding(center, -Screen.height * .4f);
            Assert.That(records.anchoredPosition.y, Is.Zero);
            yield return DragEnding(center, Screen.height * .4f);
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end).Within(.1f));
            yield return Keys(Key.W);
            yield return WaitFor(() => records.anchoredPosition.y == 0);
            yield return Keys();
            Assert.That(records.anchoredPosition.y, Is.Zero);
            yield return Keys(Key.S);
            yield return WaitFor(() => records.anchoredPosition.y >= end);
            yield return Keys();
            Assert.That(records.anchoredPosition.y, Is.EqualTo(end).Within(.1f));
            Time.timeScale = 1;
            DayTransition.GetMethod("BeginNewSession").Invoke(null, null);
        }

        // Shift를 누른 채 마지막 게임을 끝낸 경우에도 카메라를 복원하고, 진행 중이던 엄마를 중단해야 합니다.
        [UnityTest]
        public IEnumerator AllClear_WhileHidden_RaisesConsole_AndStopsMotherEvent()
        {
            Call(director, "StopEvents");
            Assert.That((bool)Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame01"), Is.True);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Set(manager, "currentClearedCount", 17);
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            game.StartGame();
            yield return Keys(Key.LeftShift);
            var handheld = Find("HandheldConsoleView");
            yield return WaitFor(() => Property<float>(handheld, "LoweredAmount") >= 1f);
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Running"));
            typeof(MiniGameController).GetMethod("Finish", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(game, new object[] { MiniGameOutcome.Success, "Shift 숨김 중 올클리어" });
            yield return WaitFor(() => Property<bool>(manager, "IsGameFinished"));
            Assert.That(Property<bool>(manager, "IsMiniGameHidden"), Is.False);
            Assert.That(Field<Camera>(manager, "currentMiniGameCamera").enabled, Is.True);
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Stopped"));
            Assert.That(Property<bool>(visit, "IsRunning"), Is.False);
            yield return WaitFor(() => Property<float>(handheld, "LoweredAmount") <= 0f);
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Stopped"));
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.False);
            Assert.That(Find("MainGameAllClear").GetComponent<Canvas>().enabled, Is.True);
            Assert.That(Property<float>(handheld, "LoweredAmount"), Is.Zero, "Shift를 계속 눌러도 올클리어는 게임기를 든 상태로 유지합니다.");
            yield return Keys();
        }

        private IEnumerator PointerClick(UnityEngine.UI.Button button, Vector2? screenPoint = null)
        {
            Assert.That(button.isActiveAndEnabled && button.interactable, Is.True,
                $"{button.name} 버튼을 클릭할 수 없습니다. 활성={button.isActiveAndEnabled}, 상호작용={button.interactable}");
            Assert.That(EventSystem.current != null && EventSystem.current.isActiveAndEnabled, Is.True);
            var module = EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            Assert.That(module.isActiveAndEnabled, Is.True);
            Assert.That(module.leftClick.action.enabled, Is.True);
            Assert.That(module.leftClick.action.controls.Any(control => control.device == mouse), Is.True);
            Vector2 position = screenPoint ?? ButtonScreenPosition(button);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position, buttons = 1 });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            yield return null;
        }

        // 실제 마우스 입력 경로로 눌림·이동·해제를 보내 UI 드래그와 버튼 클릭의 구분까지 검증합니다.
        private IEnumerator DragEnding(Vector2 start, float deltaY)
        {
            var delta = Vector2.up * deltaY;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = start, buttons = 1 });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = start + delta, delta = delta, buttons = 1 });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = start + delta });
            yield return null;
            yield return null;
        }

        private static Vector2 ButtonScreenPosition(UnityEngine.UI.Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            // 클릭과 드래그 모두 버튼이 속한 Canvas의 렌더링 카메라로 화면 좌표를 구합니다.
            var canvas = button.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        }

        // 버튼 연결과 기능 조합의 빠른 검증용 직접 호출입니다. 실제 포인터 경로의 회귀는 위 PointerClick 테스트들이 별도로 담당합니다.
        private void Click(string field)
        {
            var button = Field<UnityEngine.UI.Button>(tools, field);
            Assert.That(button.onClick.GetPersistentEventCount(), Is.EqualTo(1));
            Assert.That(button.GetComponent<UnityEngine.UI.Image>(), Is.Null);
            Assert.That(button.interactable, Is.True);
            Canvas.ForceUpdateCanvases();
            var position = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center));
            var data = new PointerEventData(EventSystem.current) { position = position, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.That(hits.Any(hit => hit.gameObject == button.gameObject), Is.True, "텍스트 버튼이 실제 UI Raycaster에 잡혀야 합니다.");
            ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
        }

        // 실제 P 입력으로 UI 진입을 검증하며, Shift 등 이미 누른 키는 유지해 커서·발각 상태를 바꾸지 않습니다.
        private IEnumerator ToggleToolsWithKeyboard()
        {
            var held = keyboard.allKeys.Where(key => key.isPressed && key.keyCode != Key.P).Select(key => key.keyCode).ToArray();
            yield return Keys(held);
            yield return Keys(held.Concat(new[] { Key.P }).ToArray());
            yield return Keys(held);
        }

        private IEnumerator Keys(params Key[] held)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
            yield return null;
            yield return null;
        }

        private static Type DayTransition => Type.GetType("MainGameDayTransition, Assembly-CSharp", true);
        private static object CurrentRun => DayTransition.GetProperty("Run").GetValue(null);
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        private static object Call(object target, string name, params object[] arguments) => target.GetType().GetMethod(name).Invoke(target, arguments);
        private static void CallPrivate(object target, string name) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "개발자 도구의 상태 전환 시간이 초과되었습니다.");
        }
    }
}
