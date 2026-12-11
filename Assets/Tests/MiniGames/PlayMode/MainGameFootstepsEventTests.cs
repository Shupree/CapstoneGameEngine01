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
    // 실제 저장된 클립·Director·문·배우를 사용해 안전한 발소리 연출과 가중치 선택을 검증합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameFootstepsEventTests
    {
        private MonoBehaviour manager, director, footsteps, visit, rush, windowEvent, closetEvent, computerEvent, closetScare, computerScare, windowScare, actor, door;
        private AudioSource source;
        private Transform model;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private float originalTimeScale;
        private AudioClip shortClip;
        private static readonly BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            originalTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            footsteps = Find("MotherFootstepsOnlyEvent");
            visit = Find("MotherDoorVisitEvent");
            rush = Find("MotherDoorRushEvent");
            windowEvent = Find("MotherWindowPeekEvent");
            closetEvent = Find("MotherClosetVisitEvent");
            computerEvent = Find("MotherComputerVisitEvent");
            closetScare = Find("MotherClosetScareEvent");
            computerScare = Find("MotherComputerScareEvent");
            windowScare = Find("MotherWindowScareEvent");
            actor = Find("MotherActorController");
            door = Find("DoorController");
            Assert.That(footsteps, Is.Not.Null);
            // 씬 로드뿐 아니라 일차 표시가 끝나 입력·이벤트가 열리는 시점까지 기다립니다.
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            // 게임기가 보일 때도 안전한 연출인지 검증하며, 실제 사용자 입력과 미니게임의 로컬 실패는 분리합니다.
            manager.enabled = false;
            Field<MiniGameController>(manager, "currentMiniGameController").KeyboardInputEnabled = false;
            source = Field<AudioSource>(footsteps, "footstepsSource");
            model = Field<Transform>(actor, "actorRoot");
            originalPosition = model.position;
            originalRotation = model.rotation;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (director != null) Call(director, "StopEvents");
            if (manager != null)
            {
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Field<bool>(manager, "isLoading"));
                Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager");
            if (menu != null) Object.Destroy(menu.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene("Footsteps integration cleanup"));
            foreach (var name in new[] { "MainGame", "MiniGame01", "MiniGame02", "MiniGame03", "MiniGame04" })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            if (shortClip != null) Object.Destroy(shortClip);
            Time.timeScale = originalTimeScale;
            yield return null;
        }

        [UnityTest]
        public IEnumerator WeightedSelection_KeepsMotherVisitsAt75Percent_AndMatchesSafeEventWeights()
        {
            var entries = MainGameTestEvents.Entries(director);
            // 천장도 엄마 등장 묶음에 포함하고 일반 문 방문에서 옮긴 10%p를 합산합니다.
            var ceilingEvent = Find("MotherCeilingVisitEvent");
            var events = new[] { visit, rush, windowEvent, closetEvent, computerEvent, ceilingEvent, footsteps, closetScare, computerScare, windowScare };
            int[] weights = { 28, 7, 10, 10, 10, 10, 8, 7, 5, 5 };
            int[] counts = new int[events.Length];
            Assert.That(entries.Count, Is.EqualTo(events.Length));
            for (int i = 0; i < events.Length; i++)
            {
                Assert.That(MainGameTestEvents.Event(entries[i]), Is.SameAs(events[i]));
                Assert.That(Property<int>(entries[i], "Weight"), Is.EqualTo(weights[i]));
            }
            // 전체 추첨 구간을 고르게 조사해 임의 표본의 편향 때문에 비율 검증이 흔들리지 않게 합니다.
            for (int i = 0; i < 10000; i++)
            {
                int index = Array.IndexOf(events, Select((i + 0.5f) / 10000f));
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                counts[index]++;
            }
            Assert.That(Select(0f), Is.SameAs(visit));
            int cumulative = 0;
            for (int i = 0; i < events.Length; i++)
            {
                Assert.That(counts[i], Is.EqualTo(weights[i] * 100));
                cumulative += weights[i];
                if (i + 1 == events.Length) break;
                // 엄마 등장 75%와 네 안전 연출 25%의 모든 누적 경계 양쪽을 확인합니다.
                Assert.That(Select(cumulative / 100f - 0.000001f), Is.SameAs(events[i]));
                Assert.That(Select(cumulative / 100f + 0.000001f), Is.SameAs(events[i + 1]));
            }
            Assert.That(Select(0.75f), Is.SameAs(footsteps));
            Assert.That(Select(0.749999f), Is.SameAs(ceilingEvent));
            Assert.That(Select(1f), Is.SameAs(windowScare));
            MainGameTestEvents.SetWeight(entries[0], 2);
            for (int i = 1; i < events.Length - 1; i++) MainGameTestEvents.SetWeight(entries[i], 0);
            MainGameTestEvents.SetWeight(entries[events.Length - 1], 6);
            Assert.That(Select(0.249f), Is.SameAs(visit));
            Assert.That(Select(0.25f), Is.SameAs(windowScare), "가중치 합이 100이 아니어도 비율로 선택합니다.");
            MainGameTestEvents.SetWeight(entries[0], 0);
            Assert.That(Select(0f), Is.SameAs(windowScare));
            MainGameTestEvents.SetWeight(entries[0], weights[0]);
            windowScare.enabled = false;
            Assert.That(Select(1f), Is.SameAs(visit));
            MainGameTestEvents.SetWeight(entries[0], 0);
            Assert.That(Select(0f), Is.Null);
            yield return null;
        }

        // 일반 방문과 돌진은 소스를 공유합니다. 중간 취소 뒤에도 직전 음량이 다음 재생에 누적되지 않아야 합니다.
        [UnityTest]
        public IEnumerator Approach_UsesThirtyPercentThenRestoresAllSharedEvents()
        {
            shortClip = AudioClip.Create("Approach timing test", 44100, 1, 44100, false);
            foreach (var entry in new[] { visit, rush, Find("MotherCeilingVisitEvent"), footsteps })
            {
                var audio = Field<AudioSource>(entry, "footstepsSource");
                float original = audio.volume, pitch = audio.pitch;
                Set(entry, "footstepsClip", shortClip);
                Assert.That(Call(entry, "TryBegin"), Is.True, entry.name);
                Assert.That(audio.isPlaying, Is.True);
                Assert.That(audio.volume, Is.EqualTo(original * .3f).Within(.001f), entry.name);
                yield return WaitFor(() => audio.timeSamples >= shortClip.samples / 3 || !audio.isPlaying);
                Assert.That(audio.isPlaying, Is.True);
                Assert.That(audio.pitch, Is.EqualTo(pitch));
                Assert.That(audio.volume, Is.InRange(original * .35f, original));
                Call(entry, "Cancel");
                Assert.That(audio.isPlaying, Is.False);
                Assert.That(audio.volume, Is.EqualTo(original).Within(.0001f), entry.name);
            }
        }

        [UnityTest]
        public IEnumerator FullAudioSequence_WaitsOneSecond_NeverDetectsOrMovesMotherOrDoor()
        {
            var originalSource = Field<AudioSource>(visit, "footstepsSource");
            var clip = Field<AudioClip>(footsteps, "footstepsClip");
            Assert.That(clip, Is.SameAs(Field<AudioClip>(visit, "footstepsClip")));
            Assert.That(clip.name, Is.EqualTo("Step_Walk"));
            Assert.That(source.pitch, Is.EqualTo(originalSource.pitch));
            Assert.That(source.volume, Is.EqualTo(originalSource.volume));
            Assert.That(source.spatialBlend, Is.EqualTo(originalSource.spatialBlend));
            Assert.That(Field<float>(footsteps, "turnaroundDelay"), Is.EqualTo(1f));
            Assert.That(Property<bool>(manager, "IsMiniGameHidden"), Is.False);
            int lives = Property<int>(manager, "CurrentLives");
            MainGameTestEvents.UseOnly(director, footsteps);
            float started = Time.time;
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
            Assert.That(source.isPlaying, Is.True);
            // 원본 클립의 처음과 끝에서 음량이 커져도 재생 시간이 늘어나지 않아야 합니다.
            Assert.That(source.volume, Is.EqualTo(originalSource.volume * .3f).Within(.001f));
            yield return WaitSafe(() => source.volume >= originalSource.volume * .95f);
            Assert.That(source.isPlaying, Is.True);
            Assert.That(source.volume, Is.LessThanOrEqualTo(originalSource.volume));
            yield return WaitSafe(() => Phase == "Waiting");
            Assert.That(Time.time - started, Is.InRange(clip.length / source.pitch - 0.1f, clip.length / source.pitch + 0.3f));
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.volume, Is.EqualTo(originalSource.volume), "접근 종료 시 기준 음량을 복원합니다.");
            float waitingAt = Time.time;
            yield return WaitSafe(() => Phase == "Retreating");
            Assert.That(Time.time - waitingAt, Is.InRange(0.98f, 1.2f));
            Assert.That(source.isPlaying, Is.True);
            float retreatAt = Time.time;
            // 원본 재생 시간을 유지하면서 실제 AudioSource 음량이 줄고, 종료 뒤에는 원래 값으로 돌아오는지 확인합니다.
            yield return WaitSafe(() => source.volume <= originalSource.volume * 0.6f);
            Assert.That(source.isPlaying, Is.True);
            Assert.That(source.volume, Is.GreaterThan(0f));
            yield return WaitSafe(() => Property<object>(director, "State").ToString() == "Waiting");
            Assert.That(Time.time - retreatAt, Is.InRange(clip.length / source.pitch - 0.1f, clip.length / source.pitch + 0.3f));
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.volume, Is.EqualTo(originalSource.volume));
            Assert.That(Property<bool>(footsteps, "IsRunning"), Is.False);
            Assert.That(Property<float>(director, "SecondsUntilNextEvent"), Is.InRange(29.7f, 120f));
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(lives));
        }

        [UnityTest]
        public IEnumerator CancellationDuringFade_RestoresConfiguredVolumeForNextApproach()
        {
            source.volume = 0.65f;
            shortClip = AudioClip.Create("Footsteps fade cancellation test", 22050, 1, 44100, false);
            Set(footsteps, "footstepsClip", shortClip);
            Set(footsteps, "turnaroundDelay", 0.05f);
            MainGameTestEvents.UseOnly(director, footsteps);
            Call(director, "TryRunNextEventImmediately");
            yield return WaitSafe(() => Phase == "Retreating" && source.volume < 0.4f);
            Assert.That(source.isPlaying, Is.True);
            Call(director, "StopEvents");
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.volume, Is.EqualTo(0.65f).Within(0.0001f));
            Call(director, "TryRunNextEventImmediately");
            Assert.That(Phase, Is.EqualTo("Approaching"));
            Assert.That(source.volume, Is.EqualTo(0.65f * .3f).Within(0.001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CancellationDuringPause_PreventsReturnSound()
        {
            UseShortSound();
            MainGameTestEvents.UseOnly(director, footsteps);
            Call(director, "TryRunNextEventImmediately");
            yield return WaitSafe(() => Phase == "Waiting");
            Call(director, "StopEvents");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Phase, Is.EqualTo("Idle"));
            Assert.That(source.isPlaying, Is.False);
            Assert.That(Property<bool>(footsteps, "IsRunning"), Is.False);
            AssertSafe();
        }

        [UnityTest]
        public IEnumerator ImmediateRestart_CancelsOldAudioBeforeStartingOtherEvent()
        {
            MainGameTestEvents.UseOnly(director, footsteps);
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
            Assert.That(source.isPlaying, Is.True);
            MainGameTestEvents.UseOnly(director, visit);
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
            Assert.That(Property<bool>(footsteps, "IsRunning"), Is.False);
            Assert.That(source.isPlaying, Is.False);
            Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(visit));
            Assert.That(Field<AudioSource>(visit, "footstepsSource").isPlaying, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LegacyReferences_MigrateOnceWithoutDroppingExistingWeight()
        {
            // 이전 씬의 참조 목록을 가진 비활성 오브젝트로 실제 이전 처리와 반복 실행 시 중복 방지를 확인합니다.
            var root = new GameObject("Legacy event list migration test");
            root.SetActive(false);
            var legacy = (MonoBehaviour)root.AddComponent(director.GetType());
            try
            {
                ((IList)legacy.GetType().GetField("events", PrivateInstance).GetValue(legacy)).Add(visit);
                CallPrivate(legacy, "OnValidate");
                var entries = MainGameTestEvents.Entries(legacy);
                Assert.That(entries.Count, Is.EqualTo(1));
                Assert.That(MainGameTestEvents.Event(entries[0]), Is.SameAs(visit));
                MainGameTestEvents.SetWeight(entries[0], 75);
                ((IList)legacy.GetType().GetField("events", PrivateInstance).GetValue(legacy)).Add(visit);
                CallPrivate(legacy, "OnValidate");
                Assert.That(entries.Count, Is.EqualTo(1));
                Assert.That(Property<int>(entries[0], "Weight"), Is.EqualTo(75));
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RepeatProbability_SuccessfulStartsReduceActualPercentToFloor_WithoutChangingBaseWeights()
        {
            // 씬의 사용자 밸런스와 분리한 테스트 조건입니다. 반복 감소 규칙은 4%p·하한 1%로 재현합니다.
            Set(director, "probabilityReductionPercent", 4f);
            Set(director, "minimumEventProbabilityPercent", 1f);
            Assert.That(Field<float>(director, "probabilityReductionPercent"), Is.EqualTo(4f));
            Assert.That(Field<float>(director, "minimumEventProbabilityPercent"), Is.EqualTo(1f));
            Select(0f);
            Assert.That(Chance(footsteps), Is.EqualTo(8f).Within(0.0001f));
            // 개발자 버튼과 같은 경로로 반복 실행하여 실제 확률이 4%p씩 줄고 하한에 멈추는지 확인합니다.
            foreach (float expected in new[] { 4f, 1f, 1f })
            {
                Assert.That(RunForDevelopment(footsteps), Is.True);
                Assert.That(Chance(footsteps), Is.EqualTo(expected).Within(0.0001f));
                AssertProbabilityTotal();
            }
            Assert.That(Property<int>(EntryFor(footsteps), "OccurrenceCount"), Is.EqualTo(3));
            Assert.That(Property<int>(EntryFor(footsteps), "Weight"), Is.EqualTo(8));
            float before = Chance(computerScare);
            Assert.That(RunForDevelopment(computerScare), Is.True);
            Assert.That(Chance(computerScare), Is.EqualTo(before - 4f).Within(0.0001f));
            Assert.That(Chance(footsteps), Is.GreaterThan(1f), "줄어든 확률은 다른 후보들에게 현재 비율대로 돌아갑니다.");
            AssertProbabilityTotal();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RepeatProbability_FailedStartsDoNotCount_AndInspectorSettingsRecalculateHistory()
        {
            footsteps.enabled = false;
            Assert.That(RunForDevelopment(footsteps), Is.False);
            var tryStart = director.GetType().GetMethod("TryStartEvent", PrivateInstance);
            Assert.That((bool)tryStart.Invoke(director, new object[] { footsteps }), Is.False);
            footsteps.enabled = true;
            Select(0f);
            Assert.That(Property<int>(EntryFor(footsteps), "OccurrenceCount"), Is.Zero);
            Assert.That(Chance(footsteps), Is.EqualTo(8f).Within(0.0001f));
            Set(director, "probabilityReductionPercent", 2f);
            Set(director, "minimumEventProbabilityPercent", 3f);
            foreach (float expected in new[] { 6f, 4f, 3f })
            {
                Assert.That(RunForDevelopment(footsteps), Is.True);
                Assert.That(Chance(footsteps), Is.EqualTo(expected).Within(0.0001f));
            }
            Call(director, "StopEvents");
            Set(director, "probabilityReductionPercent", 0f);
            Select(0f);
            Assert.That(Chance(footsteps), Is.EqualTo(8f).Within(0.0001f));
            Assert.That(Property<int>(EntryFor(footsteps), "OccurrenceCount"), Is.EqualTo(3));
            AssertProbabilityTotal();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RepeatProbability_EligibilityChangesKeepHistory_AndMinimumIsFeasibleForCandidates()
        {
            // 사용자 Inspector의 감소량을 덮어 저장하지 않고 이 실행의 검증 조건만 고정합니다.
            Set(director, "probabilityReductionPercent", 4f);
            Set(director, "minimumEventProbabilityPercent", 1f);
            Assert.That(RunForDevelopment(footsteps), Is.True);
            Call(director, "StopEvents");
            footsteps.enabled = false;
            Select(0f);
            Assert.That(Chance(footsteps), Is.Zero);
            footsteps.enabled = true;
            Select(0f);
            Assert.That(Chance(footsteps), Is.EqualTo(4f).Within(0.0001f));
            // 실행 가능한 항목 수와 기본 비율이 바뀌어도 0 가중치는 되살리지 않고 가능한 하한을 보장합니다.
            foreach (var entry in MainGameTestEvents.Entries(director)) MainGameTestEvents.SetWeight(entry, 0);
            MainGameTestEvents.SetWeight(EntryFor(footsteps), 1);
            MainGameTestEvents.SetWeight(EntryFor(visit), 99);
            Set(director, "minimumEventProbabilityPercent", 10f);
            Select(0f);
            Assert.That(Chance(footsteps), Is.EqualTo(10f).Within(0.0001f));
            Assert.That(Chance(visit), Is.EqualTo(90f).Within(0.0001f));
            Set(director, "minimumEventProbabilityPercent", 90f);
            Select(0f);
            Assert.That(Chance(footsteps), Is.EqualTo(50f).Within(0.0001f));
            Assert.That(Chance(visit), Is.EqualTo(50f).Within(0.0001f));
            MainGameTestEvents.SetWeight(EntryFor(visit), 0);
            Assert.That(Select(1f), Is.SameAs(footsteps));
            Assert.That(Chance(footsteps), Is.EqualTo(100f).Within(0.0001f));
            Assert.That(Chance(visit), Is.Zero);
            Assert.That(Property<int>(EntryFor(footsteps), "OccurrenceCount"), Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator RepeatProbability_ZeroFloorNeverSelectsExhaustedEventAtRollBoundary()
        {
            foreach (var entry in MainGameTestEvents.Entries(director)) MainGameTestEvents.SetWeight(entry, 0);
            MainGameTestEvents.SetWeight(EntryFor(footsteps), 1);
            MainGameTestEvents.SetWeight(EntryFor(computerScare), 99);
            Set(director, "probabilityReductionPercent", 100f);
            Set(director, "minimumEventProbabilityPercent", 0f);
            Assert.That(RunForDevelopment(footsteps), Is.True);
            Call(director, "StopEvents");
            Assert.That(Select(0f), Is.SameAs(computerScare));
            Assert.That(Select(1f), Is.SameAs(computerScare));
            Assert.That(Chance(footsteps), Is.Zero);
            Assert.That(Chance(computerScare), Is.EqualTo(100f).Within(0.0001f));
            yield return null;
        }

        // 확률 조회와 실제 시작을 분리하여 추첨 조회만으로 감소하지 않는지 같은 Director 경로로 검증합니다.
        private object EntryFor(MonoBehaviour behaviour)
        {
            foreach (var entry in MainGameTestEvents.Entries(director))
                if (MainGameTestEvents.Event(entry) == behaviour) return entry;
            Assert.Fail("등록된 이벤트의 확률 항목이 필요합니다.");
            return null;
        }

        private float Chance(MonoBehaviour behaviour) => Property<float>(EntryFor(behaviour), "CurrentProbabilityPercent");
        private bool RunForDevelopment(MonoBehaviour behaviour) => (bool)director.GetType()
            .GetMethod("TryRunEventForDevelopment").Invoke(director, new object[] { behaviour });

        [UnityTest]
        public IEnumerator FirstDoorVisit_AutomaticFirstIgnoresWeights_ThenUsesExistingRandomSelection()
        {
            // 초회 정책은 UseOnly로 생략하지 않습니다. 문 가중치가 0이어도 첫 자동 이벤트가 문 방문이어야 합니다.
            foreach (var entry in MainGameTestEvents.Entries(director))
                MainGameTestEvents.SetWeight(entry, MainGameTestEvents.Event(entry) == footsteps ? 100 : 0);
            Assert.That(Property<bool>(director, "IsFirstDoorVisitPending"), Is.True);
            Assert.That(Select(0.8f), Is.SameAs(footsteps), "두 번째부터 사용하는 추첨 가중치는 바뀌면 안 됩니다.");
            Set(director, "intervalSeconds", new Vector2(0.03f,0.03f));
            CallPrivate(director, "ScheduleNextEvent");
            yield return WaitFor(() => Property<Object>(director, "ActiveEvent") != null);
            Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(visit));
            Assert.That(Property<bool>(director, "IsFirstDoorVisitPending"), Is.False);
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
            Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(footsteps));
        }

        [UnityTest]
        public IEnumerator FirstDoorVisit_FailedStartDoesNotConsumeFirstVisit()
        {
            // 활성화되지 않은 첫 이벤트를 다른 종류로 대체하거나 발생 횟수로 기록하면 안 됩니다.
            visit.enabled = false;
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.False);
            Assert.That(Property<bool>(director, "IsFirstDoorVisitPending"), Is.True);
            Assert.That(Property<Object>(director, "ActiveEvent"), Is.Null);
            visit.enabled = true;
            Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
            Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(visit));
            Assert.That(Property<bool>(director, "IsFirstDoorVisitPending"), Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FirstDoorVisit_RetryResetsOnNextDay_InHardDifficulty()
        {
            var session = Type.GetType("MainGameDifficultySession, Assembly-CSharp", true);
            var originalDifficulty = session.GetProperty("Selected").GetValue(null);
            try
            {
                Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
                Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(visit));
                Call(director, "StopEvents");
                Assert.That(Property<bool>(director, "IsFirstDoorVisitPending"), Is.False);
                var day = Find("MainGameDayTransition");
                int oldDay = Property<int>(day, "DisplayedDay");
                session.GetMethod("Select").Invoke(null, new[] { Enum.Parse(originalDifficulty.GetType(), "Hard") });
                var reason = Type.GetType("EGameOverReason, Assembly-CSharp", true);
                manager.GetType().GetMethod("TriggerGameOver").Invoke(manager, new[] { Enum.Parse(reason, "CaughtByMother") });
                var oldManager = manager;
                Call(manager, "RestartMainGame");
                yield return WaitFor(() => oldManager == null && Find("MiniGameManager") != null);
                manager = Find("MiniGameManager"); director = Find("MainGameEventDirector"); visit = Find("MotherDoorVisitEvent");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                manager.enabled = false;
                Assert.That(Property<int>(Find("MainGameDayTransition"), "DisplayedDay"), Is.EqualTo(oldDay+1));
                Assert.That(Property<object>(director, "AppliedDifficulty").ToString(), Is.EqualTo("Hard"));
                Assert.That(Property<bool>(director, "IsFirstDoorVisitPending"), Is.True);
                Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
                Assert.That(Property<Object>(director, "ActiveEvent"), Is.SameAs(visit));
            }
            finally { session.GetMethod("Select").Invoke(null, new[] { originalDifficulty }); }
        }

        private void AssertProbabilityTotal()
        {
            float total = 0f;
            foreach (var entry in MainGameTestEvents.Entries(director))
                total += Property<float>(entry, "CurrentProbabilityPercent");
            Assert.That(total, Is.EqualTo(100f).Within(0.0001f));
        }

        private string Phase => Property<object>(footsteps, "Phase").ToString();
        private Object Select(float roll) => director.GetType().GetMethod("SelectEvent", PrivateInstance).Invoke(director, new object[] { roll }) as Object;
        private void UseShortSound()
        {
            shortClip = AudioClip.Create("Footsteps cancellation test", 4410, 1, 44100, false);
            Set(footsteps, "footstepsClip", shortClip);
            Set(footsteps, "turnaroundDelay", 0.3f);
        }

        private void AssertSafe()
        {
            Assert.That(Property<bool>(footsteps, "IsDetectionActive"), Is.False);
            Assert.That(Property<bool>(door, "IsClosed"), Is.True);
            Assert.That(model.gameObject.activeSelf, Is.False);
            Assert.That(model.position, Is.EqualTo(originalPosition));
            Assert.That(model.rotation, Is.EqualTo(originalRotation));
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
        }

        private IEnumerator WaitSafe(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!condition() && Time.realtimeSinceStartup < deadline) { AssertSafe(); yield return null; }
            Assert.That(condition(), Is.True, "발소리 이벤트 전환 시간이 초과되었습니다.");
            AssertSafe();
        }

        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, PrivateInstance).SetValue(target, value);
        private static object Call(object target, string name) => target.GetType().GetMethod(name).Invoke(target, null);
        private static void CallPrivate(object target, string name) => target.GetType().GetMethod(name, PrivateInstance).Invoke(target, null);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "MainGame 초기화 시간이 초과되었습니다.");
        }
    }
}
