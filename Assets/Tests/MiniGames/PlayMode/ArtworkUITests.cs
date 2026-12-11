#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 기존 매니저는 별도 어셈블리이므로 테스트에서만 리플렉션으로 실제 상태·이벤트 연결을 확인합니다.
    public sealed class ArtworkUITests
    {
        private bool originalBackground;
        // 비활성 Editor에서도 결과 화면 대기 코루틴을 실제 프레임으로 검증하고 사용자의 설정은 종료 시 복원합니다.
        [SetUp]
        public void PrepareBackground() { originalBackground=Application.runInBackground; Application.runInBackground=true; }
        static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(owner);
        static T Property<T>(object owner,string name)=>(T)owner.GetType().GetProperty(name).GetValue(owner);
        static void Finish(MiniGameController game,MiniGameOutcome outcome)
        { typeof(MiniGameController).GetMethod("Finish",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,new object[]{outcome,"UI TEST"}); }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale=1;
            Application.runInBackground=originalBackground;
            foreach(string typeName in new[]{"MiniGameManager","MenuManager"})
            {
                var type=Type.GetType(typeName+", Assembly-CSharp");
                if(type!=null) foreach(var component in Object.FindObjectsByType(type,FindObjectsSortMode.None)) Object.Destroy(((Component)component).gameObject);
            }
            yield return null;
            var keep=SceneManager.CreateScene("Artwork test cleanup"); SceneManager.SetActiveScene(keep);
            for(int i=SceneManager.sceneCount-1;i>=0;i--)
            { var scene=SceneManager.GetSceneAt(i); if(scene!=keep) yield return SceneManager.UnloadSceneAsync(scene); }
        }
        [UnityTest]
        public IEnumerator EveryMiniGame_ShowsArtworkAndClickRetriesWithoutDuplicateResults()
        {
            for(int number=1;number<=18;number++)
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/MiniGame{number:00}.unity",new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var game=Object.FindFirstObjectByType<MiniGameController>(); var ui=game.GetComponent<MiniGameArtworkUI>();
                Assert.That(ui,Is.Not.Null); ui.Refresh(); Assert.That(Field<GameObject>(ui,"panel").activeSelf,Is.False);
                // 시작 설명을 바꾼 뒤에도 제목·목표·조작이 세 줄 안에서 잘리는 부분 없이 표시되어야 합니다.
                var screen=game.GetComponent<MiniGameScreenUI>();
                screen.Refresh();
                if(number==6) Capture(game,"FlyingFish");
                screen.ready.ForceMeshUpdate();
                Assert.That(screen.ready.isTextOverflowing,Is.False,game.GameId);
                Assert.That(screen.ready.textInfo.lineCount,Is.EqualTo(3),game.GameId);
                int count=0; game.Completed+=_=>count++;
                game.StartGame(); game.PauseGame(); ui.Refresh();
                Assert.That(Field<RawImage>(ui,"artwork").texture.name,Is.EqualTo("ui_2d_pause"));
                // 단독 실행 화면도 실제 그림 크기를 기준으로 안내가 아래에 있는지 확인합니다.
                var icon=Field<RawImage>(ui,"artwork").rectTransform;
                var key=Field<TMP_Text>(ui,"hint").rectTransform;
                Assert.That(key.anchoredPosition.y+key.rect.yMax,Is.LessThan(icon.anchoredPosition.y+icon.rect.yMin));
                Assert.That(Field<CanvasGroup>(ui,"legacy").alpha,Is.Zero);
                game.ResumeGame(); Finish(game,MiniGameOutcome.Failure); ui.Refresh();
                Assert.That(Field<RawImage>(ui,"artwork").texture.name,Is.EqualTo("ui_2d_fail"));
                var retry=Field<Button>(ui,"retry"); Assert.That(retry.gameObject.activeSelf,Is.True);
                // 실제 화면 위치로 레이캐스트해 이미지 버튼이 클릭 대상으로 잡히는지도 확인합니다.
                yield return null;
                Canvas.ForceUpdateCanvases();
                var events=UnityEngine.EventSystems.EventSystem.current;
                Assert.That(events,Is.Not.Null,game.GameId+" input system");
                var point=RectTransformUtility.WorldToScreenPoint(Field<Canvas>(ui,"canvas").worldCamera,retry.transform.position);
                var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events){position=point},hits);
                Assert.That(hits.Any(hit=>hit.gameObject.GetComponentInParent<Button>()==retry),Is.True,
                    game.GameId+" point="+point+" canvas="+Field<Canvas>(ui,"canvas").enabled+" hits="+string.Join(",",hits.Select(h=>h.gameObject.name))+
                    " groups="+string.Join(",",retry.GetComponentsInParent<CanvasGroup>().Select(g=>g.name+":"+g.blocksRaycasts)));
                if(number==3) Capture(game,"FAIL");
                retry.onClick.Invoke(); ui.Refresh(); Assert.That(game.RunId,Is.EqualTo(2)); Assert.That(game.State,Is.EqualTo(MiniGameState.Playing));
                Assert.That(Field<CanvasGroup>(ui,"legacy").alpha,Is.EqualTo(1));
                Finish(game,MiniGameOutcome.Success); ui.Refresh();
                Assert.That(Field<RawImage>(ui,"artwork").texture.name,Is.EqualTo("ui_2d_pass"));
                // 원화 배율을 기준으로 PASS만 기존 위치에서 정확히 14픽셀 내려갑니다.
                float unit = icon.rect.width / Field<RawImage>(ui,"artwork").texture.width;
                Assert.That(icon.anchoredPosition.y, Is.EqualTo(95f - 14f * unit).Within(.01f),game.GameId);
                Assert.That(count,Is.EqualTo(2));
                if(number==10) Capture(game,"PASS");
                game.StopGame(); ui.Refresh(); Assert.That(Field<GameObject>(ui,"panel").activeSelf,Is.False);
            }
        }
        private IEnumerator LoadMain(Action<MonoBehaviour> receive)
        {
            yield return SceneManager.LoadSceneAsync("MainGame",LoadSceneMode.Single);
            var type=Type.GetType("MiniGameManager, Assembly-CSharp",true);
            var manager=(MonoBehaviour)Object.FindFirstObjectByType(type);
            float deadline=Time.realtimeSinceStartup+15;
            while((!Property<bool>(manager,"IsMiniGameActive") || Property<bool>(manager,"IsTransitioning")) && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.That(Property<bool>(manager,"IsTransitioning"),Is.False); receive(manager);
        }
        [UnityTest]
        public IEnumerator MainGame_LivesFollowFailures_GameOverHidesRestartButton()
        {
            MonoBehaviour manager=null; yield return LoadMain(m=>manager=m);
            var hudType=Type.GetType("MainGameArtworkHUD, Assembly-CSharp",true); var hud=manager.GetComponent(hudType);
            Assert.That(hud,Is.Not.Null);
            // 안내 화면을 지나 실제 게임에서 마지막 목숨까지 실패시킵니다.
            MainGameTestScenes.Load(manager,"MiniGame01");
            while(Property<bool>(manager,"IsTransitioning")) yield return null;
            var game=Field<MiniGameController>(manager,"currentMiniGameController");
            int initialLives=Property<int>(manager,"StartingLives");
            for(int lives=initialLives-1;lives>=0;lives--)
            {
                game.StartGame(); Finish(game,MiniGameOutcome.Failure); yield return null;
                Assert.That(Property<int>(manager,"CurrentLives"),Is.EqualTo(lives));
                // 목숨이 남아 있는 실패와 마지막 실패 모두 먼저 개별 FAIL을 보여야 합니다.
                var resultUI=game.GetComponent<MiniGameArtworkUI>(); resultUI.Refresh();
                Assert.That(Field<GameObject>(resultUI,"panel").activeSelf,Is.True);
                Assert.That(Field<RawImage>(resultUI,"artwork").texture.name,Is.EqualTo("ui_2d_fail"));
                Assert.That(Property<bool>(manager,"IsGameOver"),Is.False);
                Assert.That(Field<GameObject>(hud,"lifeRoot").GetComponentsInChildren<TMP_Text>().Length,Is.Zero);
                // 목숨 차감은 기존 매니저가 처리하고 하트만 채움/빈 상태로 바뀌어야 합니다.
                var hearts=Field<RawImage[]>(hud,"hearts");
                Assert.That(hearts.Count(x=>x.texture.name=="ui_2d_heart_full"),Is.EqualTo(lives));
                Assert.That(hearts.Count(x=>x.texture.name=="ui_2d_heart_empty"),Is.EqualTo(initialLives-lives));
                // 난이도별 목숨 하트의 화면 경계가 실제 게임 영역 안에 들어오는지 검증합니다.
                var screen=game.GetComponent<MiniGameScreenUI>(); var corners=new Vector3[4];
                screen.playArea.GetWorldCorners(corners); var camera=screen.surface.GetComponent<Canvas>().worldCamera;
                var min=RectTransformUtility.WorldToScreenPoint(camera,corners[0]); var max=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
                foreach(var heart in hearts)
                {
                    heart.rectTransform.GetWorldCorners(corners);
                    foreach(var corner in corners)
                    {
                        var point=RectTransformUtility.WorldToScreenPoint(null,corner);
                        Assert.That(point.x,Is.InRange(min.x+1,max.x)); Assert.That(point.y,Is.InRange(min.y,max.y));
                    }
                }
            }
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(Property<bool>(manager,"IsGameOver"),Is.True);
            Assert.That(Field<GameObject>(manager,"gameOverOverlay").activeSelf,Is.True);
            Assert.That(Field<TMP_Text>(hud,"gameOverReason").text,Is.EqualTo("실패 원인 · 목숨 소진"));
            var button=Field<Button>(manager,"gameOverRetryButton");
            Assert.That(button.interactable || button.gameObject.activeInHierarchy,Is.False);
            button.onClick.Invoke();
            Assert.That(Property<bool>(manager,"IsTransitioning"),Is.False);
        }
        [UnityTest]
        public IEnumerator MainGame_PassIsVisibleBeforeSingleSceneTransition()
        {
            MonoBehaviour manager=null; yield return LoadMain(m=>manager=m);
            // 최초 안내 씬 MiniGame00은 성공을 집계하지 않으므로 실제 게임을 지정해 결과 UI를 검사합니다.
            MainGameTestScenes.Load(manager,"MiniGame01");
            while(Property<bool>(manager,"IsTransitioning")) yield return null;
            var game=Field<MiniGameController>(manager,"currentMiniGameController"); int cleared=Property<int>(manager,"CurrentClearedCount");
            game.StartGame(); Finish(game,MiniGameOutcome.Success); game.GetComponent<MiniGameArtworkUI>().Refresh();
            Assert.That(game.KeyboardInputEnabled,Is.False);
            // 성공음 중에는 PASS만, 집계 직후에는 게임기 안에 검은 진행도 화면만 표시합니다.
            var audio=Field<AudioSource>(manager,"miniGameClearSource");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(audio.isPlaying,Is.True);
            Assert.That(Field<TMP_Text>(game.GetComponent<MiniGameArtworkUI>(),"reason").text,Is.Empty);
            Assert.That(Field<MiniGameController>(manager,"currentMiniGameController"),Is.SameAs(game));
            Assert.That(Property<int>(manager,"CurrentClearedCount"),Is.EqualTo(cleared));
            while(audio.isPlaying) yield return null;
            yield return null;
            Assert.That(Property<int>(manager,"CurrentClearedCount"),Is.EqualTo(cleared+1));
            Assert.That(Property<bool>(manager,"IsShowingClearProgress"),Is.True);
            var screen=Field<MonoBehaviour>(manager,"clearDisplay");
            float start=Time.realtimeSinceStartup;
            AssertProgress(screen,"1/18");
            yield return new WaitForSecondsRealtime(1.8f);
            Assert.That(Property<bool>(manager,"IsShowingClearProgress"),Is.True);
            Assert.That(Field<MiniGameController>(manager,"currentMiniGameController"),Is.SameAs(game));
            while(Property<bool>(manager,"IsShowingClearProgress") && Time.realtimeSinceStartup-start<3f) yield return null;
            Assert.That(Time.realtimeSinceStartup-start,Is.InRange(1.9f,2.4f));
            Assert.That(Field<Canvas>(screen,"screenCanvas").enabled,Is.False);
            while(Property<bool>(manager,"IsTransitioning")) yield return null;
            Assert.That(Field<MiniGameController>(manager,"currentMiniGameController"),Is.Not.SameAs(game));
        }

        // 측정은 실제 텍스처와 양 끝의 외곽선을 기준으로 하며 숫자 자릿수와 관계없이 정중앙이어야 합니다.
        static void AssertProgress(MonoBehaviour screen,string count)
        {
            Assert.That(Field<GameObject>(screen,"celebrationRoot").GetComponent<Image>().color,Is.EqualTo(Color.black));
            Assert.That(Field<RawImage>(screen,"backgroundImage").gameObject.activeSelf,Is.False);
            var glyphs=Field<RawImage[]>(screen,"progressGlyphs").Where(g=>g.gameObject.activeInHierarchy).ToArray();
            var expected="CLEAR".Select(c=>"clear_"+c).Concat(count.Select(c=>c=='/'?"ui_2d_slash":"ui_2d_"+c));
            CollectionAssert.AreEqual(expected,glyphs.Select(g=>g.texture.name));
            // CLEAR와 진행도를 독립적으로 가운데 정렬하고 슬래시를 포함한 두 줄 전체도 수직 중앙에 놓습니다.
            var title=glyphs.Take(5).Select(g=>g.rectTransform).ToArray();
            var progress=glyphs.Skip(5).Select(g=>g.rectTransform).ToArray();
            foreach(var row in new[]{title,progress})
            {
                Assert.That(row.All(r=>r.anchoredPosition.y==row[0].anchoredPosition.y),Is.True);
                float left=row.Min(r=>r.anchoredPosition.x+r.rect.xMin);
                float right=row.Max(r=>r.anchoredPosition.x+r.rect.xMax);
                Assert.That(left+right,Is.EqualTo(0f).Within(.01f));
                Assert.That(right,Is.LessThanOrEqualTo(50f));
            }
            float top=title.Max(r=>r.anchoredPosition.y+r.rect.yMax);
            float bottom=progress.Min(r=>r.anchoredPosition.y+r.rect.yMin);
            Assert.That(top+bottom,Is.EqualTo(0f).Within(.01f));
            Assert.That(title.Min(r=>r.anchoredPosition.y+r.rect.yMin),
                Is.GreaterThan(progress.Max(r=>r.anchoredPosition.y+r.rect.yMax)));
        }

        [UnityTest]
        public IEnumerator TwoDigitClear_GameOverCancelsNextLoad()
        {
            // 9→10에서 자리수가 변해도 중앙에 맞추고 패배 직후 남은 전환을 취소해야 합니다.
            MonoBehaviour manager=null; yield return LoadMain(m=>manager=m);
            MainGameTestScenes.Load(manager,"MiniGame06");
            while(Property<bool>(manager,"IsTransitioning")) yield return null;
            manager.GetType().GetField("currentClearedCount",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(manager,9);
            var game=Field<MiniGameController>(manager,"currentMiniGameController");
            var ui=game.GetComponent<MiniGameScreenUI>();
            ui.Refresh();
            Assert.That(ui.ready.text,Does.Contain("날치 잡기").And.Contain("갈매기").And.Contain("18마리"));
            manager.GetType().GetMethod("OnMiniGameCleared").Invoke(manager,null);
            var screen=Field<MonoBehaviour>(manager,"clearDisplay");
            AssertProgress(screen,"10/18");
            Capture(game,"CLEAR",screen);
            var method=manager.GetType().GetMethod("TriggerGameOver");
            method.Invoke(manager,new[]{Enum.Parse(method.GetParameters()[0].ParameterType,"CaughtByMother")});
            Assert.That(Property<bool>(manager,"IsShowingClearProgress"),Is.False);
            Assert.That(Field<Canvas>(screen,"screenCanvas").enabled,Is.False);
            yield return new WaitForSecondsRealtime(2.1f);
            Assert.That(Field<string>(manager,"currentLoadedMiniGame"),Is.EqualTo("MiniGame06"));
        }
        // 실제 UI 카메라에서 이미지 비율과 안내 문구를 확인할 수 있게 결과 화면을 저장합니다.
        private static void Capture(MiniGameController game,string name,MonoBehaviour progress=null)
        {
            var camera=Field<Canvas>(game.GetComponent<MiniGameArtworkUI>(),"canvas").worldCamera; var target=new RenderTexture(900,1000,24); var pixels=new Texture2D(900,1000,TextureFormat.RGB24,false);
            var old=camera.targetTexture; var active=RenderTexture.active;
            try
            {
                // 캡처 해상도에 맞춘 원화 배율을 반영한 뒤 결과 화면을 읽습니다.
                camera.targetTexture=target; Canvas.ForceUpdateCanvases();
                // 메인 게임기의 진행도 원화도 캡처 크기에 맞춘 뒤 같은 카메라로 검증합니다.
                if(progress!=null) progress.SendMessage("LateUpdate");
                game.GetComponent<MiniGameArtworkUI>().Refresh(); Canvas.ForceUpdateCanvases();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.RenderPipeline.StandardRequest {destination=target});
                RenderTexture.active=target; pixels.ReadPixels(new Rect(0,0,900,1000),0,0); pixels.Apply();
                Directory.CreateDirectory("Logs"); File.WriteAllBytes("Logs/Artwork-"+name+".png",pixels.EncodeToPNG());
            }
            finally { camera.targetTexture=old; RenderTexture.active=active; Object.Destroy(target); Object.Destroy(pixels); }
        }
    }
}
#endif
