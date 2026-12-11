#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 단독 미니게임 카메라 대신 실제 MainGame의 게임기·CRT·HUD가 합성된 프레임을 검수합니다.
    public sealed class ScreenUITests
    {
        static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(owner);
        static T Property<T>(object owner,string name)=>(T)owner.GetType().GetProperty(name).GetValue(owner);
        static MonoBehaviour Find(string type)=>(MonoBehaviour)Object.FindFirstObjectByType(Type.GetType(type+", Assembly-CSharp",true));
        static IEnumerator Wait(Func<bool> ready)
        { float limit=Time.realtimeSinceStartup+15; while(!ready() && Time.realtimeSinceStartup<limit) yield return null; Assert.That(ready(),Is.True); }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale=1;
            foreach(string type in new[]{"MiniGameManager","MenuManager"}) { var obj=Find(type); if(obj!=null) Object.Destroy(obj.gameObject); }
            yield return null;
            var keep=SceneManager.CreateScene("Console screenshot cleanup"); SceneManager.SetActiveScene(keep);
            for(int i=SceneManager.sceneCount-1;i>=0;i--) { var scene=SceneManager.GetSceneAt(i); if(scene!=keep) yield return SceneManager.UnloadSceneAsync(scene); }
        }
        // 하트는 메인 캔버스, 진행도는 미니게임 카메라에 있으므로 최종 화면 좌표로 비교합니다.
        [UnityTest]
        public IEnumerator MainGame_HeartsAlignWithVisibleProgressAndClearBars(
            [Values("Normal", "Hard", "Hardcore")] string difficulty)
        {
            // 테스트 순서와 무관하게 세 가지 시작 목숨 수로 실제 씬을 열고, 선택값은 원래대로 돌립니다.
            var session=Type.GetType("MainGameDifficultySession, Assembly-CSharp",true);
            var selected=session.GetProperty("Selected").GetValue(null);
            var select=session.GetMethod("Select");
            try
            {
                select.Invoke(null,new[]{Enum.Parse(selected.GetType(),difficulty)});
                yield return SceneManager.LoadSceneAsync("MainGame",LoadSceneMode.Single);
            }
            finally { select.Invoke(null,new[]{selected}); }
            var manager=Find("MiniGameManager");
            var director=Find("MainGameEventDirector");
            director.GetType().GetMethod("StopEvents").Invoke(director,null);
            yield return Wait(()=>!Property<bool>(manager,"IsTransitioning") && Property<bool>(manager,"IsMiniGameActive"));
            var hearts=Field<RawImage[]>(Find("MainGameArtworkHUD"),"hearts");
            int slots=Property<int>(manager,"StartingLives");
            Assert.That(slots,Is.EqualTo(difficulty=="Normal" ? 4 : difficulty=="Hard" ? 3 : 1));
            foreach(string scene in new[]{"MiniGame03","MiniGame08","MiniGame02","MiniGame04","MiniGame16","MiniGame11","MiniGame18"})
            {
                Assert.That((bool)manager.GetType().GetMethod("TryLoadMiniGameForDevelopment").Invoke(manager,new object[]{scene}),Is.True);
                yield return Wait(()=>!Property<bool>(manager,"IsTransitioning"));
                var game=Field<MiniGameController>(manager,"currentMiniGameController");
                game.StartGame(); game.enabled=false;
                yield return null; yield return null;
                var ui=game.GetComponent<MiniGameScreenUI>();
                var camera=ui.surface.GetComponent<Canvas>().worldCamera;
                Vector2 FieldPoint(Vector2 p) => RectTransformUtility.WorldToScreenPoint(camera,ui.field.TransformPoint(p));
                float unit=FieldPoint(Vector2.right).x-FieldPoint(Vector2.zero).x;
                var heart=hearts[slots-1].rectTransform;
                Assert.That(hearts.Count(h=>h.gameObject.activeInHierarchy),Is.EqualTo(slots));
                Assert.That(heart.gameObject.activeInHierarchy,Is.True);
                // 하트 중심 높이에서 셰이더가 원본의 어느 행을 읽는지 순방향으로 검증합니다.
                // 숫자 사이의 슬래시와 낚시 소수점은 높이가 달라 양끝 숫자의 중심을 사용합니다.
                Vector2 Center(RectTransform r) => RectTransformUtility.WorldToScreenPoint(camera,r.TransformPoint(r.rect.center));
                var view=camera.pixelRect;
                float heartY=RectTransformUtility.WorldToScreenPoint(null,heart.TransformPoint(heart.rect.center)).y;
                var applier=Find("GE.Rendering.RetroScreenMiniGameApplier");
                var settings=Property<object>(applier,"MiniGameSettings");
                float k=(float)settings.GetType().GetField("curvature").GetValue(settings)*Property<float>(applier,"Intensity");
                void CheckRow(Vector2 target, float tolerance)
                {
                    Vector2 offset=target-view.center;
                    Vector2 visible=offset*((heartY-view.center.y)/offset.y);
                    var uv=new Vector2(2f*visible.x/view.width,2f*visible.y/view.height);
                    float sampledY=visible.y*(1f+k*uv.sqrMagnitude)/(1f+2f*k);
                    Assert.That((sampledY-offset.y)/unit,Is.EqualTo(0f).Within(tolerance),scene);
                }
                if (ui.pixelCounter != MiniGameScreenUI.PixelCounter.None)
                {
                    var last=ui.progressDigits.Last(d=>d.gameObject.activeSelf);
                    CheckRow((Center(ui.progressDigits[0].rectTransform)+Center(last.rectTransform))*.5f,.1f);
                }
                if(ui.pixelBarFill!=null)
                {
                    var track=(RectTransform)ui.pixelBarFill.parent;
                    // 숫자와 시간 바가 함께 있는 18번은 정수 픽셀에 배치한 트랙의 반 픽셀 이내 오차만 허용합니다.
                    CheckRow(Center(track),scene=="MiniGame18" ? .5f : .1f);
                    float start=RectTransformUtility.WorldToScreenPoint(camera,track.TransformPoint(track.rect.min)).x;
                    float end=RectTransformUtility.WorldToScreenPoint(null,heart.TransformPoint(heart.rect.max)).x;
                    Assert.That((start-end)/unit,Is.GreaterThanOrEqualTo(2),scene);
                    // 네 칸에서만 배치가 달라지며 18번은 중앙, 나머지 세 게임은 기존 길이를 유지합니다.
                    if(scene=="MiniGame18")
                    {
                        Assert.That(track.anchoredPosition.x,Is.Zero);
                        Assert.That(track.rect.width,Is.EqualTo(slots==4 ? 30f : 40f));
                    }
                    else
                    {
                        Assert.That(track.rect.width,Is.EqualTo(60));
                        Assert.That(track.anchoredPosition.x,Is.EqualTo(slots==4 ? 15f : 9f));
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator MainGame_AllScenesPreserveAspectAndSortingQueue()
        {
            // Game 뷰를 활성화한 일반 에디터 실행에서만 실제 합성 프레임을 캡처합니다.
            var gameView=UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            gameView.Focus();
            yield return SceneManager.LoadSceneAsync("MainGame",LoadSceneMode.Single); yield return null;
            var manager=Find("MiniGameManager"); var director=Find("MainGameEventDirector");
            director.GetType().GetMethod("StopEvents").Invoke(director,null);
            yield return Wait(()=>!Property<bool>(manager,"IsTransitioning") && Property<bool>(manager,"IsMiniGameActive"));
            var console=Find("HandheldConsoleView"); Assert.That(Property<float>(console,"LoweredAmount"),Is.Zero);
            foreach(int n in new[]{3,9,1,2,4,5,6,7,8,10,11,12,13,14,15,16,17,18})
            {
                string scene=$"MiniGame{n:00}";
                Assert.That((bool)manager.GetType().GetMethod("TryLoadMiniGameForDevelopment").Invoke(manager,new object[]{scene}),Is.True);
                yield return Wait(()=>!Property<bool>(manager,"IsTransitioning")); yield return new WaitForSecondsRealtime(.25f);
                var game=Field<MiniGameController>(manager,"currentMiniGameController"); var ui=game.GetComponent<MiniGameScreenUI>();
                Canvas.ForceUpdateCanvases(); yield return null;
                var safe=(RectTransform)ui.playArea.parent;
                Assert.That(safe.rect.width/safe.rect.height,Is.EqualTo(4f/3).Within(.0001));
                Assert.That(safe.localScale.x,Is.EqualTo(safe.localScale.y).Within(.0001));
                Assert.That(ui.field.localScale.x,Is.EqualTo(ui.field.localScale.y).Within(.0001),scene+" field stretch");
                Assert.That(ui.ready.textInfo.lineCount,Is.EqualTo(3));
                Assert.That(ui.ready.isTextOverflowing,Is.False);
                if(n==3 || n==9) yield return Capture($"{n:00}-ready");
                game.StartGame(); game.KeyboardInputEnabled=false;
                // 판정 시간을 전진시키지 않으면서 Playing 상태의 실제 합성 화면을 찍습니다.
                Time.timeScale=0; yield return null;
                if(n==3)
                {
                    var view=game.GetComponent<Sorting.SortingView>(); var previews=Field<GameObject[]>(view,"stackCards");
                    // 23픽셀 장난감을 9픽셀 간격으로 겹쳐 다음 다섯 개를 표시합니다.
                    Assert.That(previews.Length,Is.EqualTo(5));
                    for(int i=0;i<previews.Length;i++)
                    {
                        Assert.That(previews[i].activeInHierarchy,Is.True);
                        Assert.That(previews[i].transform.IsChildOf(ui.field),Is.True);
                        Assert.That(previews[i].GetComponentsInParent<CanvasGroup>().All(g=>g.alpha>0),Is.True);
                        Assert.That(((RectTransform)previews[i].transform).anchoredPosition.y,Is.EqualTo(-6+9*(i+1)));
                        Assert.That(((Sorting.SortingGame)game).Model.TryPeek(i+1,out var item),Is.True);
                        Assert.That(previews[i].GetComponent<Image>().sprite,Is.SameAs(Field<Sprite[]>(view,"itemSprites")[(int)item]));
                    }
                }
                if(n==3 || n==9 || n==2) yield return Capture($"{n:00}-playing");
                Time.timeScale=1;
            }
        }
        static IEnumerator Capture(string name)
        {
            Directory.CreateDirectory("Logs/ActualConsole"); string path=Path.GetFullPath("Logs/ActualConsole/"+name+".png");
            // 실제 Game 뷰의 GPU 프레임이 완성된 뒤 읽습니다. 전환 중 검은 버퍼를 성공 캡처로 인정하지 않습니다.
            for(int attempt=0;attempt<5;attempt++)
            {
                UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")).Repaint();
                // 씬 전환 직후의 이전 프레임 대신 HUD의 LateUpdate까지 반영된 화면을 기다립니다.
                yield return null; yield return null;
                yield return new WaitForEndOfFrame();
                // URP의 마지막 카메라 버퍼 크기와 Screen 크기가 달라지는 경우를 피해 Game 뷰의 최종 합성 텍스처를 읽습니다.
                var view=UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));
                var buffer=view.GetType().GetField("m_RenderTexture",BindingFlags.Instance|BindingFlags.NonPublic);
                Assert.That(buffer,Is.Not.Null,"GameView composite buffer");
                var target=(RenderTexture)buffer.GetValue(view); Assert.That(target,Is.Not.Null);
                var previous=RenderTexture.active; RenderTexture.active=target;
                var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0); pixels.Apply(); RenderTexture.active=previous;
                var samples=pixels.GetPixels32(); bool visible=false;
                // Direct3D의 Game 뷰 버퍼는 위쪽부터 저장되어 PNG의 행 순서로 맞춰 캡처합니다.
                if(SystemInfo.graphicsUVStartsAtTop)
                {
                    var upright=new Color32[samples.Length];
                    for(int row=0;row<target.height;row++)
                        Array.Copy(samples,row*target.width,upright,(target.height-1-row)*target.width,target.width);
                    pixels.SetPixels32(upright); pixels.Apply();
                }
                for(int i=0;i<samples.Length;i+=997) if(samples[i].r+samples[i].g+samples[i].b>90) {visible=true; break;}
                if(visible) { File.WriteAllBytes(path,pixels.EncodeToPNG()); Object.Destroy(pixels); yield break; }
                Object.Destroy(pixels); yield return null;
            }
            Assert.Fail("MainGame capture remained black: "+name);
        }
    }
}
#endif
