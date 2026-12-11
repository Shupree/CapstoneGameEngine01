using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 저장된 MainGame의 졸음 게이지(PlayerDrowsiness)와 잠드는 연출(FallAsleepScene)을 실제 Shift 입력으로 검사합니다.
    // 메인 어셈블리 경계는 다른 MainGame 테스트처럼 테스트에서만 리플렉션으로 넘습니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameDrowsinessTests : InputTestFixture
    {
        private MonoBehaviour manager, director, drowsiness;
        private Keyboard keyboard;
        private float originalTimeScale;
        private bool originalRunInBackground;
        private readonly Dictionary<InputActionAsset, InputDevice[]> actionDevices = new Dictionary<InputActionAsset, InputDevice[]>();
        private static Type TransitionType => Type.GetType("MainGameDayTransition, Assembly-CSharp", true);
        private static int CurrentDay => (int)TransitionType.GetProperty("CurrentDay").GetValue(null);

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            // 씬 UI의 공유 액션도 테스트 장치로 제한하고 종료 때 원래 필터를 복원합니다.
            foreach (var asset in Resources.FindObjectsOfTypeAll<InputActionAsset>())
            {
                actionDevices[asset] = asset.devices.HasValue ? asset.devices.Value.ToArray() : null;
                asset.Disable();
                asset.devices = new InputDevice[] { keyboard };
            }
            originalTimeScale = Time.timeScale;
            originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.timeScale = 1f;
        }

        public override void TearDown()
        {
            foreach (var asset in Resources.FindObjectsOfTypeAll<InputActionAsset>()) asset.Disable();
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalRunInBackground;
            base.TearDown();
            foreach (var item in actionDevices)
            {
                if (item.Key == null) continue;
                item.Key.Disable();
                item.Key.devices = item.Value;
            }
            actionDevices.Clear();
        }

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("Drowsiness cleanup"));
            foreach (var name in new[] { "MainGame", "MiniGame00" })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            TransitionType.GetMethod("BeginNewSession").Invoke(null, null);
            Time.timeScale = originalTimeScale;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Gauge_FillsWhileHidden_SlowsDuringEvent_DrainsWhilePlaying_AndDrivesVignette()
        {
            Set(drowsiness, "secondsToFillWhileHidden", 2f);
            Set(drowsiness, "secondsToDrainWhilePlaying", 4f);
            Set(drowsiness, "eventFillMultiplier", 0.25f);
            // 테스트 어셈블리는 URP Volume 타입을 참조하지 않으므로 공개 필드를 리플렉션으로 읽습니다.
            var volume = Field<Component>(drowsiness, "volume");
            Assert.That(volume, Is.Not.Null, "졸음 Volume 참조가 저장돼 있어야 합니다.");
            Assert.That(PublicField<bool>(volume, "isGlobal"), Is.True);
            Assert.That(Value, Is.Zero);
            Assert.That(PublicField<float>(volume, "weight"), Is.Zero);

            // 게임기를 들고 있으면 0 아래로 내려가지 않습니다.
            yield return Seconds(0.2f);
            Assert.That(Value, Is.Zero);

            // 이벤트 없이 숨기면 초당 1/2씩 찹니다.
            yield return Keys(Key.LeftShift);
            Assert.That(Property<bool>(manager, "IsMiniGameHidden"), Is.True);
            float hiddenRate = 0f;
            yield return MeasureRate(r => hiddenRate = r);
            Assert.That(hiddenRate, Is.EqualTo(0.5f).Within(0.05f));
            Assert.That(Property<bool>(drowsiness, "IsEventSlowed"), Is.False);

            // 엄마 이벤트(무발각 발소리) 중에는 같은 숨김이라도 1/4 속도로만 찹니다.
            var footsteps = Find("MotherFootstepsOnlyEvent");
            Assert.That((bool)Call(director, "TryRunEventForDevelopment", footsteps), Is.True);
            yield return null;
            Assert.That(Property<bool>(drowsiness, "IsEventSlowed"), Is.True);
            float eventRate = 0f;
            yield return MeasureRate(r => eventRate = r);
            Assert.That(eventRate, Is.EqualTo(0.125f).Within(0.03f));
            Call(director, "StopEvents");
            yield return null;
            Assert.That(Property<bool>(drowsiness, "IsEventSlowed"), Is.False);

            // 비네트는 게이지가 높을수록 진해집니다.
            Call(drowsiness, "SetValueForDevelopment", 0.85f);
            yield return null;
            float highWeight = PublicField<float>(volume, "weight");
            Assert.That(highWeight, Is.GreaterThan(0.5f).And.LessThan(1f));

            // 게임기를 들면 초당 1/4씩 천천히 줄고 비네트도 옅어집니다.
            yield return Keys();
            Assert.That(Property<bool>(manager, "IsMiniGameHidden"), Is.False);
            float drainRate = 0f;
            yield return MeasureRate(r => drainRate = r);
            Assert.That(drainRate, Is.EqualTo(-0.25f).Within(0.04f));
            Assert.That(PublicField<float>(volume, "weight"), Is.LessThan(highWeight));
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
        }

        [UnityTest]
        public IEnumerator FullGauge_FallsAsleep_Blinks_ExplainsCause_AndStartsNextDay()
        {
            var sleep = Find("FallAsleepScene");
            var console = Find("HandheldConsoleView");
            var transitionAudio = Find("ScreenTransitionAudio");
            Assert.That(sleep, Is.Not.Null, "잠드는 연출이 MainGame에 저장돼 있어야 합니다.");
            Assert.That(Field<MonoBehaviour>(transitionAudio, "fallAsleepScene"), Is.SameAs(sleep));
            // 깜빡임 순서는 유지하되 시간을 줄여 테스트를 빠르게 합니다.
            Set(sleep, "blinkCount", 2);
            Set(sleep, "closeSeconds", 0.05f);
            Set(sleep, "firstClosedSeconds", 0.06f);
            Set(sleep, "lastClosedSeconds", 0.1f);
            Set(sleep, "openSeconds", 0.08f);
            Set(sleep, "awakeSeconds", 0.1f);
            Set(sleep, "finalCloseSeconds", 0.2f);
            Set(sleep, "blackHoldSeconds", 0.1f);
            // 잠든 뒤에는 원인 화면(GameOverCauseScreen)을 거쳐 넘어가므로 그 대기 시간도 줄입니다.
            var cause = Find("GameOverCauseScreen");
            Set(cause, "holdSeconds", 0.5f);
            int day = CurrentDay;

            yield return Keys(Key.LeftShift);
            Call(drowsiness, "SetValueForDevelopment", 1f);
            yield return null;
            yield return null;
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.True);
            Assert.That(Property<object>(manager, "GameOverReason").ToString(), Is.EqualTo("FellAsleep"));
            Assert.That(Property<bool>(drowsiness, "SleepRequested"), Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(Property<bool>(sleep, "IsPlaying"), Is.True);
            // 게임오버가 숨김을 풀어도 잠드는 동안 게임기는 내린 채 고정됩니다.
            Assert.That(Property<bool>(console, "IsForceLowered"), Is.True);
            Assert.That(PublicField<float>(Field<Component>(drowsiness, "volume"), "weight"), Is.EqualTo(1f));
            var hud = Find("MainGameArtworkHUD");
            Assert.That(Field<TMPro.TMP_Text>(hud, "gameOverReason").text, Is.EqualTo("실패 원인 · 잠들어 버림"));

            // 눈을 완전히 감았다가 다시 뜨는 깜빡임이 있고, 연출 동안에는 게임오버 스팅어가 나지 않습니다.
            bool closed = false, reopened = false;
            var oldManager = manager;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (sleep != null && Property<bool>(sleep, "IsPlaying") && Time.realtimeSinceStartup < deadline)
            {
                float c = Property<float>(sleep, "Closedness");
                if (c > 0.95f) closed = true;
                if (closed && c < 0.5f) reopened = true;
                Assert.That(Property<bool>(transitionAudio, "StingerPlayed"), Is.False);
                yield return null;
            }
            Assert.That(closed && reopened, Is.True, "잠들기 전에 눈을 감았다 뜨는 깜빡임이 있어야 합니다.");
            // 연출이 끝나면 원인 화면에 잠든 이유를 보여 준 뒤 자동으로 다음 일차를 시작합니다.
            Assert.That(Property<string>(cause, "CauseText"), Is.EqualTo("게임기를 내려놓고 버티다 잠들어 버렸다"));
            yield return WaitFor(() => Property<bool>(manager, "IsTransitioning"));
            Assert.That(CurrentDay, Is.EqualTo(day + 1), "잠든 뒤 다음 일차가 시작돼야 합니다.");
            // 스팅어는 연출이 끝나 원인 화면이 드러날 때 한 번 납니다.
            Assert.That(Property<bool>(transitionAudio, "StingerPlayed"), Is.True);
            yield return Keys();

            yield return WaitFor(() => Find("MiniGameManager") != null && Find("MiniGameManager") != oldManager);
            Connect();
            Assert.That(drowsiness, Is.Not.Null);
            Assert.That(Value, Is.Zero, "새 일차는 졸음 0에서 시작합니다.");
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(Property<int>(manager, "StartingLives")));
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
        }

        private float Value => Property<float>(drowsiness, "Value");

        // 0.5초(게임 시간) 동안의 게이지 변화량을 실제 흐른 Time.time으로 나눠 초당 변화율로 돌려줍니다.
        private IEnumerator MeasureRate(Action<float> result)
        {
            yield return null;
            float startValue = Value, startTime = Time.time;
            yield return Seconds(0.5f);
            result((Value - startValue) / Mathf.Max(0.001f, Time.time - startTime));
        }

        private static IEnumerator Seconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        private void Connect()
        {
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            drowsiness = Find("PlayerDrowsiness");
            if (director != null) Call(director, "StopEvents");
        }

        private IEnumerator Keys(params Key[] held)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
            yield return null;
            yield return null;
        }

        private static MonoBehaviour Find(string name) =>
            Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true), FindObjectsInactive.Include) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
        // Volume의 weight는 필드, isGlobal은 속성이라 둘 다 찾습니다.
        private static T PublicField<T>(object target, string name)
        {
            var field = target.GetType().GetField(name);
            return (T)(field != null ? field.GetValue(target) : target.GetType().GetProperty(name).GetValue(target));
        }
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        private static object Call(object target, string name, params object[] arguments) => target.GetType().GetMethod(name).Invoke(target, arguments);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "졸음 검증의 상태 전환 시간이 초과되었습니다.");
        }
    }
}
