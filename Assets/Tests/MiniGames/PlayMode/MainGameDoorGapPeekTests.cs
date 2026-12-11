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
    // 실제 난이도 진입·일반/돌진 방문·문 상태·발각을 함께 검증합니다. 입력 장치를 교체하지 않습니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameDoorGapPeekTests
    {
        private MonoBehaviour manager, director, door, mother, peek, regular, rush;
        private Transform model;
        private AudioClip shortClip;
        private Type session;
        private object originalDifficulty;
        private float originalTimeScale;
        private bool originalRunInBackground;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void Setup()
        {
            session=Type.GetType("MainGameDifficultySession, Assembly-CSharp",true);
            originalDifficulty=session.GetProperty("Selected").GetValue(null);
            originalTimeScale=Time.timeScale; originalRunInBackground=Application.runInBackground;
            Application.runInBackground=true;
            shortClip=AudioClip.Create("Door gap test warning",2205,1,44100,false);
        }

        private IEnumerator Load(string difficulty)
        {
            yield return DestroyManager();
            Time.timeScale=1;
            session.GetMethod("Select").Invoke(null,new[] { Enum.Parse(originalDifficulty.GetType(),difficulty) });
            yield return SceneManager.LoadSceneAsync("MainGame",LoadSceneMode.Single);
            manager=Find("MiniGameManager"); director=Find("MainGameEventDirector");
            regular=Find("MotherDoorVisitEvent"); rush=Find("MotherDoorRushEvent");
            door=Find("DoorController"); mother=Find("MotherActorController"); peek=Find("MotherDoorGapPeek");
            yield return WaitFor(()=>!Property<bool>(manager,"IsTransitioning"));
            manager.enabled=false;
            Field<MiniGameController>(manager,"currentMiniGameController").KeyboardInputEnabled=false;
            Set(manager,"isMiniGameHidden",true);
            Call(director,"StopEvents");
            model=Field<Transform>(mother,"actorRoot");
            // 경고·걷기·침대 관찰만 단축합니다. 새 문틈의 0.5/0.8초는 실제 설정 그대로 측정합니다.
            Set(mother,"moveSpeed",100f); Set(door,"openDuration",0.1f); Set(door,"closeDuration",0.15f);
            foreach(var entry in new[] {regular,rush})
            { Set(entry,"footstepsClip",shortClip); Set(entry,"afterFootstepsDelay",0.01f); Set(entry,"detectionDelay",0.01f); }
            Set(regular,"watchSeconds",new Vector2(0.01f,0.01f));
            Set(rush,"watchSeconds",0.01f); Set(rush,"beforeRushDelay",0.01f); Set(rush,"rushMoveSpeed",100f);
        }

        [UnityTest]
        public IEnumerator Normal_NeverPeeks_EvenWithChanceSetTo100()
        {
            yield return Load("Normal");
            Set(peek,"chancePercent",100f);
            Assert.That(ShouldPeek(0f),Is.False);
            foreach(var entry in new[] {regular,rush})
            {
                Begin(entry);
                while(Property<bool>(entry,"IsRunning"))
                {
                    Assert.That(PeekPhase,Is.Not.EqualTo("Waiting"));
                    Assert.That(PeekPhase,Is.Not.EqualTo("Watching"));
                    yield return null;
                }
                Assert.That(Property<bool>(peek,"WasPeekUsed"),Is.False);
                Assert.That(Field<Light>(peek,"faceLight").enabled,Is.False);
                Assert.That(Property<bool>(door,"IsClosed"),Is.True);
            }
        }

        [UnityTest]
        public IEnumerator Hard_BothVisits_HoldGapAndWatch_WithoutEndingDetectionOrSignallingClosed()
        {
            yield return Load("Hard");
            Assert.That(Field<float>(peek,"chancePercent"),Is.EqualTo(50f));
            Assert.That(ShouldPeek(0.4999f),Is.True); Assert.That(ShouldPeek(0.5f),Is.False);
            Set(peek,"chancePercent",100f);
            foreach(var entry in new[] {regular,rush})
            {
                int closedSignals=0;
                Action<bool> finished=opened=> { if(!opened) closedSignals++; };
                var signal=door.GetType().GetEvent("MovementFinished"); signal.AddEventHandler(door,finished);
                try
                {
                    Begin(entry);
                    yield return WaitFor(()=>PeekPhase=="Waiting");
                    float stoppedAt=Time.time;
                    Assert.That(Property<float>(door,"Openness"),Is.EqualTo(0.3f).Within(0.00001f));
                    Assert.That(Property<bool>(door,"IsClosed"),Is.False);
                    Assert.That(model.gameObject.activeSelf,Is.False);
                    Assert.That(closedSignals,Is.Zero,"문틈 정지는 완전 닫힘 신호가 아닙니다.");
                    AssertDangerous(entry);
                    yield return WaitFor(()=>PeekPhase=="Watching");
                    Assert.That(Time.time-stoppedAt,Is.GreaterThanOrEqualTo(0.46f));
                    float watchingAt=Time.time;
                    Assert.That(model.gameObject.activeSelf,Is.True);
                    Assert.That(Field<Light>(peek,"faceLight").enabled,Is.True);
                    Assert.That(Vector3.Distance(model.position,Field<Transform>(peek,"peekPoint").position),Is.LessThan(0.001f));
                    AssertDangerous(entry);
                    yield return WaitFor(()=>PeekPhase=="Closing");
                    Assert.That(Time.time-watchingAt,Is.GreaterThanOrEqualTo(0.76f));
                    while(!Property<bool>(door,"IsClosed")) { AssertDangerous(entry); yield return null; }
                    yield return WaitFor(()=>!Property<bool>(entry,"IsRunning"));
                    Assert.That(closedSignals,Is.EqualTo(1));
                    Assert.That(Property<bool>(entry,"IsDetectionActive"),Is.False);
                    Assert.That(model.gameObject.activeSelf,Is.False);
                    Assert.That(Field<Light>(peek,"faceLight").enabled,Is.False);
                }
                finally { signal.RemoveEventHandler(door,finished); }
            }
        }

        [UnityTest]
        public IEnumerator Hard_RevealingDuringGapWait_Peek_OrFinalCloseCausesGameOver_ForBothVisits()
        {
            foreach(string eventName in new[] {"regular","rush"}) foreach(string phase in new[] {"Waiting","Watching","Closing"})
            {
                yield return Load("Hard"); Set(peek,"chancePercent",100f);
                var entry=eventName=="regular"?regular:rush;
                Begin(entry); yield return WaitFor(()=>PeekPhase==phase);
                AssertDangerous(entry);
                Set(manager,"isMiniGameHidden",false);
                yield return WaitFor(()=>Property<bool>(manager,"IsGameOver"));
                Assert.That(Property<object>(manager,"GameOverReason").ToString(),Is.EqualTo("CaughtByMother"));
                Assert.That(Field<GameObject>(manager,"gameOverOverlay").activeInHierarchy,Is.True);
                Assert.That(Property<int>(manager,"CurrentLives"),Is.EqualTo(3));
                Assert.That(Property<bool>(door,"IsClosed"),Is.True);
                Assert.That(PeekPhase,Is.EqualTo("Idle"));
                Assert.That(model.gameObject.activeSelf,Is.False);
                Assert.That(Field<Light>(peek,"faceLight").enabled,Is.False);
            }
        }

        [UnityTest]
        public IEnumerator Hard_CancellationDoesNotLeaveDoorOpenOrDelayedMother()
        {
            yield return Load("Hard"); Set(peek,"chancePercent",100f);
            foreach(var entry in new[] {regular,rush}) foreach(string phase in new[] {"ClosingToGap","Waiting","Watching","Closing"})
            {
                Begin(entry); yield return WaitFor(()=>PeekPhase==phase);
                Call(director,"StopEvents");
                Assert.That(PeekPhase,Is.EqualTo("Idle"));
                Assert.That(Property<bool>(entry,"IsRunning"),Is.False);
                Assert.That(Property<bool>(door,"IsClosed"),Is.True);
                Assert.That(model.gameObject.activeSelf,Is.False);
                Assert.That(Field<Light>(peek,"faceLight").enabled,Is.False);
                yield return new WaitForSecondsRealtime(0.85f);
                Assert.That(model.gameObject.activeSelf,Is.False,"중단된 관찰 대기 뒤 엄마가 다시 나타나면 안 됩니다.");
            }
        }

        private void AssertDangerous(MonoBehaviour entry)
        {
            Assert.That(Property<bool>(entry,"IsDetectionActive"),Is.True);
            Assert.That(Property<bool>(director,"IsDetectionActive"),Is.True);
            Assert.That(Property<float>(director,"SecondsUntilNextEvent"),Is.Zero);
        }
        private string PeekPhase=>Property<object>(peek,"Phase").ToString();
        private bool ShouldPeek(float roll)=>(bool)peek.GetType().GetMethod("ShouldPeek",Private).Invoke(peek,new object[] {roll});
        private void Begin(MonoBehaviour entry)=>Assert.That((bool)Call(director,"TryRunEventForDevelopment",entry),Is.True);

        private IEnumerator DestroyManager()
        {
            Time.timeScale=1;
            if(director!=null) Call(director,"StopEvents");
            if(manager==null) yield break;
            Call(manager,"CloseMiniGameImmediately");
            yield return WaitFor(()=>!Property<bool>(manager,"IsTransitioning"));
            Object.Destroy(manager.gameObject); yield return null; manager=null;
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            yield return DestroyManager();
            var menu=Find("MenuManager"); if(menu!=null) Object.Destroy(menu.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene("Door gap cleanup"));
            var main=SceneManager.GetSceneByName("MainGame"); if(main.IsValid() && main.isLoaded) yield return SceneManager.UnloadSceneAsync(main);
            if(shortClip!=null) Object.Destroy(shortClip);
            session.GetMethod("Select").Invoke(null,new[] {originalDifficulty});
            Time.timeScale=originalTimeScale; Application.runInBackground=originalRunInBackground;
        }
        private static MonoBehaviour Find(string name)=>Object.FindFirstObjectByType(Type.GetType(name+", Assembly-CSharp",true)) as MonoBehaviour;
        private static T Field<T>(object obj,string name)=>(T)obj.GetType().GetField(name,Private).GetValue(obj);
        private static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,Private).SetValue(obj,value);
        private static T Property<T>(object obj,string name)=>(T)obj.GetType().GetProperty(name).GetValue(obj);
        private static object Call(object obj,string name,params object[] args)=>obj.GetType().GetMethod(name).Invoke(obj,args);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float until=Time.realtimeSinceStartup+20;
            while(!condition() && Time.realtimeSinceStartup<until) yield return null;
            Assert.That(condition(),Is.True,"문틈 연출의 상태 전환 시간이 초과되었습니다.");
        }
    }
}
