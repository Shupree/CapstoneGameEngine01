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
    // 실제 노크·공용 창문·Director로 원래 간격, 완전 개방 후 유지, 무발각과 취소 복원을 검증합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameWindowScareEventTests
    {
        private MonoBehaviour manager, director, scare, window;
        private AudioSource source;
        private AudioClip originalClip, shortClip;
        private Transform model, panel;
        private Vector3 closedPosition;
        private float originalTimeScale;
        private bool originalRunInBackground, originalLoop;
        private int lives;
        private static readonly BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            originalTimeScale = Time.timeScale;
            originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            scare = Find("MotherWindowScareEvent");
            Assert.That(scare, Is.Not.Null);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            // 게임기를 보이는 상태로 고정하고 미니게임 입력을 분리하여 안전 판정 자체를 검증합니다.
            manager.enabled = false;
            Field<MiniGameController>(manager, "currentMiniGameController").KeyboardInputEnabled = false;
            Set(manager, "isMiniGameHidden", false);
            Call(director, "StopEvents");
            MainGameTestEvents.UseOnly(director, scare);
            window = Field<MonoBehaviour>(scare, "window");
            panel = Field<Transform>(window, "slidingPanel");
            closedPosition = panel.localPosition;
            source = Field<AudioSource>(scare, "windowSource");
            originalClip = source.clip;
            originalLoop = source.loop;
            model = Field<Transform>(Find("MotherActorController"), "actorRoot");
            lives = Property<int>(manager, "CurrentLives");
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
            var menu = Find("MenuManager");
            if (menu != null) Object.Destroy(menu.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene("Window scare cleanup"));
            var scene = SceneManager.GetSceneByName("MainGame");
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            if (shortClip != null) Object.Destroy(shortClip);
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalRunInBackground;
            yield return null;
        }

        [UnityTest]
        public IEnumerator OriginalKnocksAndInspectorIntervals_OpenThenCloseWithoutDetection()
        {
            var visit = Find("MotherWindowPeekEvent");
            var originalSource = Field<AudioSource>(visit, "windowSource");
            var clip = Field<AudioClip>(scare, "knockClip");
            Assert.That(clip, Is.SameAs(Field<AudioClip>(visit, "knockClip")));
            Assert.That(clip.name, Is.EqualTo("Knock_Window"));
            Assert.That(source.pitch, Is.EqualTo(originalSource.pitch));
            Assert.That(source.volume, Is.EqualTo(originalSource.volume));
            Assert.That(source.spatialBlend, Is.EqualTo(originalSource.spatialBlend));
            foreach (var field in new[] { "afterFirstKnockDelay", "afterSecondKnockDelay", "windowOpenSeconds", "windowCloseSeconds" })
                Assert.That(Field<float>(scare, field), Is.EqualTo(Field<float>(visit, field)));
            // Inspector에서 조정한 열린 창문 유지 시간을 그대로 측정해 이전 기본값 1초에 종속되지 않게 합니다.
            float openHoldSeconds = Field<float>(scare, "openHoldSeconds");
            float at = Time.time;
            StartScare();
            Assert.That(source.isPlaying, Is.True);
            yield return WaitSafe(() => Phase == "AfterFirstKnock");
            Assert.That(Time.time - at, Is.EqualTo(clip.length / source.pitch).Within(0.25f));
            at = Time.time;
            yield return WaitSafe(() => Phase == "SecondKnock");
            Assert.That(Time.time - at, Is.EqualTo(Field<float>(scare, "afterFirstKnockDelay")).Within(0.15f));
            Assert.That(source.isPlaying, Is.True);
            yield return WaitSafe(() => Phase == "AfterSecondKnock");
            at = Time.time;
            yield return WaitSafe(() => Phase == "Opening");
            Assert.That(Time.time - at, Is.EqualTo(Field<float>(scare, "afterSecondKnockDelay")).Within(0.15f));
            Assert.That(source.isPlaying, Is.False, "창문 개폐에는 추가 효과음을 재생하지 않습니다.");
            yield return WaitSafe(() => Phase == "Open");
            Assert.That(Property<bool>(window, "IsOpen"), Is.True);
            Assert.That(Vector3.Distance(panel.localPosition, closedPosition), Is.GreaterThan(0.01f));
            at = Time.time;
            yield return WaitSafe(() => Phase == "Closing");
            Assert.That(Time.time - at, Is.EqualTo(openHoldSeconds).Within(0.15f));
            Assert.That(source.isPlaying, Is.False);
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Running"));
            yield return WaitSafe(() => !Property<bool>(scare, "IsRunning"));
            yield return null;
            AssertClean();
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Waiting"));
        }

        [UnityTest]
        public IEnumerator CancelInEveryPhase_RestoresWindowAndAudio_AndPreventsDelayedKnocks()
        {
            shortClip = AudioClip.Create("Window scare cancellation", 4410, 1, 44100, false);
            Set(scare, "knockClip", shortClip);
            foreach (var field in new[] { "afterFirstKnockDelay", "afterSecondKnockDelay", "openHoldSeconds", "windowOpenSeconds", "windowCloseSeconds" })
                Set(scare, field, 0.15f);
            foreach (var phase in new[] { "FirstKnock", "AfterFirstKnock", "SecondKnock", "AfterSecondKnock", "Opening", "Open", "Closing" })
            {
                StartScare();
                yield return WaitSafe(() => Phase == phase);
                // 창짝이 이동한 뒤에도 취소 시 원래 위치까지 즉시 복원되는지 확인합니다.
                if (phase == "Opening" || phase == "Closing") yield return new WaitForSeconds(0.05f);
                Call(director, "StopEvents");
                AssertClean();
                yield return new WaitForSeconds(0.2f);
                AssertClean();
            }
        }

        private IEnumerator WaitSafe(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                AssertSafe();
                yield return null;
            }
            Assert.That(condition(), Is.True, "빈 창문 이벤트의 상태 전환이 완료되지 않았습니다.");
            AssertSafe();
        }

        private void AssertSafe()
        {
            Assert.That(Property<bool>(scare, "IsDetectionActive"), Is.False);
            Assert.That(Property<bool>(director, "IsDetectionActive"), Is.False);
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(lives));
            Assert.That(model.gameObject.activeSelf, Is.False);
        }

        private void AssertClean()
        {
            AssertSafe();
            Assert.That(Phase, Is.EqualTo("Idle"));
            Assert.That(Property<bool>(window, "IsClosed"), Is.True);
            Assert.That(panel.localPosition, Is.EqualTo(closedPosition));
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.clip, Is.SameAs(originalClip));
            Assert.That(source.loop, Is.EqualTo(originalLoop));
        }

        private void StartScare() => Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
        private string Phase => Property<object>(scare, "Phase").ToString();
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, PrivateInstance).SetValue(target, value);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static object Call(object target, string name) => target.GetType().GetMethod(name).Invoke(target, null);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "미니게임 씬 전환이 완료되지 않았습니다.");
        }
    }
}
