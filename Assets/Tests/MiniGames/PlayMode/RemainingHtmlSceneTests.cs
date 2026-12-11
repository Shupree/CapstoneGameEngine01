#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using GE.MiniGames.Baseball;
using GE.MiniGames.Fishing;
using GE.MiniGames.Gust;
using GE.MiniGames.Tomato;
using GE.MiniGames.DeadPixel;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 실제 씬과 가상 키보드로 공통 수명·입력 연결을 확인합니다. 경계 상태 주입은 테스트에서만 수행합니다.
    public sealed class RemainingHtmlSceneTests : InputTestFixture
    {
        private Keyboard keyboard;
        private bool previousBackground;
        public override void Setup()
        { base.Setup(); keyboard = InputSystem.AddDevice<Keyboard>(); previousBackground = Application.runInBackground; Application.runInBackground = true; }
        public override void TearDown() { Application.runInBackground = previousBackground; base.TearDown(); }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            var scene = SceneManager.GetActiveScene(); var empty = SceneManager.CreateScene("HTML test cleanup");
            SceneManager.SetActiveScene(empty); if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }
        private IEnumerator Load(int number)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/MiniGame{number:00}.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return Keys();
        }
        private IEnumerator Keys(params Key[] keys)
        { InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); yield return null; yield return null; }
        private static void Set(object model, string name, object value) => model.GetType().GetProperty(name).SetValue(model, value);
        private static void Field(object model, string name, object value) => model.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(model, value);
        private static object Snapshot(MiniGameController game)
        {
            if(game is BaseballGame baseball) return baseball.Model.BallX;
            if(game is FishingGame fishing) return fishing.Model.TimeLeft;
            if(game is GustGame gust) return gust.Model.TimeLeft;
            if(game is TomatoGame tomato) return tomato.Model.BasketX;
            return ((DeadPixelGame)game).Model.TimeLeft;
        }
        // 실제 게임 씬에서 숫자 원본과 픽셀 간격, 밝은 배경의 가독성, 중복 타이머 여부를 함께 확인합니다.
        [UnityTest]
        public IEnumerator PixelHud_GoalsAndFishingClockUseCommonNumbers()
        {
            foreach(int n in new[]{1,3,5,8,10,11,12,13,14,15,17,18})
            {
                yield return Load(n);
                var ui=Object.FindFirstObjectByType<MiniGameScreenUI>();
                ui.game.StartGame(); ui.game.enabled=false;
                if(ui.game is BaseballGame baseball) Set(baseball.Model,"Hits",3);
                if(ui.game is FishingGame fishing) Field(fishing.Model,"outsideTicks",150);
                ui.Refresh();
                string value=n==11 ? "8.8" : $"{ui.game.Progress:D2}/{ui.game.Target:D2}";
                var digits=ui.progressDigits.Where(d=>d.gameObject.activeInHierarchy).ToArray();
                Assert.That(digits.Length,Is.EqualTo(value.Length),ui.game.GameId);
                float unit=ui.playArea.rect.width/100f;
                Assert.That(digits.Last().rectTransform.anchoredPosition.x/unit,Is.EqualTo(-3).Within(.01));
                for(int i=0;i<value.Length;i++)
                {
                    char c=value[i];
                    var expected=c=='/' ? ui.slash : c=='.' ? Texture2D.whiteTexture : ui.numbers[c-'0'];
                    Assert.That(digits[i].texture,Is.SameAs(expected));
                    Assert.That(digits[i].rectTransform.rect.width/unit,Is.EqualTo(c=='.' ? 1 : expected.width).Within(.01));
                    Assert.That(digits[i].transform.GetSiblingIndex(),Is.GreaterThan(ui.field.GetSiblingIndex()));
                }
                Assert.That(ui.progressBackground.gameObject.activeSelf,Is.EqualTo(new[]{1,3,5,10,12,13,15,17}.Contains(n)));
                // 색 찾기에서는 남은 시간이 절반이 되면 가운데 막대도 절반이 됩니다.
                if(ui.game is DeadPixelGame puzzle)
                {
                    Assert.That(ui.pixelBarFill.rect.width,Is.EqualTo(40));
                    puzzle.Model.Step(9); ui.Refresh();
                    Assert.That(ui.pixelBarFill.rect.width,Is.EqualTo(20));
                }
                if(n==11) Assert.That(ui.field.Find("Fishing time").gameObject.activeSelf,Is.False);
                if(ui.game is TomatoGame tomato)
                {
                    // 09와 10 사이에서 슬래시·오른쪽 끝·검은 배경이 움직이지 않아야 합니다.
                    Set(tomato.Model,"Catches",9); ui.Refresh();
                    var positions=digits.Select(d=>d.rectTransform.anchoredPosition).ToArray();
                    var size=ui.progressBackground.sizeDelta;
                    Assert.That(digits[0].texture,Is.SameAs(ui.numbers[0]));
                    Set(tomato.Model,"Catches",10); ui.Refresh();
                    Assert.That(digits[0].texture,Is.SameAs(ui.numbers[1]));
                    Assert.That(digits.Select(d=>d.rectTransform.anchoredPosition),Is.EqualTo(positions));
                    Assert.That(ui.progressBackground.sizeDelta,Is.EqualTo(size));
                }
                Capture(ui.game,"GoalHud");
            }
        }

        [UnityTest]
        public IEnumerator PixelHud_BarsReadPassesDistanceAndSurvivalTime()
        {
            foreach(int n in new[]{2,4,16})
            {
                yield return Load(n);
                var ui=Object.FindFirstObjectByType<MiniGameScreenUI>();
                ui.game.StartGame(); ui.game.enabled=false; ui.Refresh();
                var fill=ui.pixelBarFill;
                Assert.That(fill.rect.width,Is.Zero);
                Assert.That(fill.GetComponent<Image>().sprite.name,Is.EqualTo("timer_fill"));
                Assert.That(fill.parent.GetComponent<Image>().sprite.name,Is.EqualTo("timer_track"));
                // 왼쪽 하트 영역만 덜어내고 트랙 오른쪽 끝은 필드의 89번째 픽셀에 둡니다.
                var track=(RectTransform)fill.parent;
                Assert.That(track.rect.width,Is.EqualTo(60));
                Assert.That(track.anchoredPosition.x+track.rect.xMax,Is.EqualTo(39));
                // 해초 절반, 거리 절반, 생존 시간 절반이 모두 같은 트랙의 절반에 대응합니다.
                if(ui.game is FlappyBird.FlappyGame flappy) Set(flappy.Model,"Passed",flappy.Target/2);
                else if(ui.game is Dino.DinoGame dino) Set(dino.Model,"Distance",dino.Settings.GoalDistance/2);
                else Field(((GustGame)ui.game).Model,"ticks",1080);
                ui.Refresh();
                Assert.That(fill.rect.width,Is.EqualTo(30));
                Capture(ui.game,"BarHud");
                ui.game.ResetGame(); ui.Refresh();
                Assert.That(fill.rect.width,Is.Zero);
            }
        }

        [UnityTest] public IEnumerator Baseball_CommonLifecycleAndViewport() { yield return Common(13); }
        [UnityTest] public IEnumerator Fishing_CommonLifecycleAndViewport() { yield return Common(11); }
        [UnityTest]
        public IEnumerator Fishing_TapsLift_HoldingDoesNotRepeat_AndPauseFreezesGravity()
        {
            // 실제 입력으로 첫 충격, 유지 중 추가 충격 없음, 재입력과 정지 중 관성 보존을 확인합니다.
            yield return Load(11); var game=Object.FindFirstObjectByType<FishingGame>();
            yield return Keys(Key.R); yield return Keys();
            double initial=game.Model.CaptureY;
            yield return Keys(Key.W); yield return new WaitForSeconds(.2f);
            Assert.That(game.Model.CaptureY,Is.GreaterThan(initial));
            double fallen=game.Model.CaptureY;
            yield return Keys(Key.Space); yield return new WaitForSeconds(.1f);
            Assert.That(game.Model.CaptureY,Is.LessThan(fallen));
            yield return new WaitForSeconds(1.6f);
            Assert.That(game.Model.CaptureY,Is.EqualTo(265));
            yield return Keys(); yield return Keys(Key.Space); yield return new WaitForSeconds(.1f);
            Assert.That(game.Model.CaptureY,Is.LessThan(265));
            yield return Keys(Key.Tab);
            Assert.That(game.State,Is.EqualTo(MiniGameState.Paused));
            double paused=game.Model.CaptureY;
            yield return Keys(); yield return new WaitForSeconds(.2f);
            Assert.That(game.Model.CaptureY,Is.EqualTo(paused));
            // 재개 직후 남은 상승 관성이 중력으로 반전될 시간을 충분히 기다립니다.
            yield return Keys(Key.Tab); yield return Keys(); yield return new WaitForSeconds(1.2f);
            Assert.That(game.Model.CaptureY,Is.GreaterThan(paused));
        }
        [UnityTest] public IEnumerator Gust_CommonLifecycleAndViewport() { yield return Common(16); }
        // 실제 키보드 유지 입력을 사용해 A/D·동시 입력·Space 무시·정지 후 해제 차단을 확인합니다.
        [UnityTest]
        public IEnumerator Gust_TappedADMoves_SpaceIgnored_AndPauseBlocksHeldKey()
        {
            yield return Load(16);var game=Object.FindFirstObjectByType<GustGame>();
            yield return Keys(Key.R);yield return Keys();
            Set(game.Model,"PlayerX",200d);yield return Keys(Key.D);yield return new WaitForSeconds(.1f);
            Assert.That(game.Model.PlayerX,Is.GreaterThan(200));
            // 첫 이동이 끝나면 계속 눌러도 바람에 밀려야 합니다.
            yield return new WaitForSeconds(.08f);
            double drift=game.Model.PlayerX;
            yield return Keys(Key.D); yield return new WaitForSeconds(.06f);
            Assert.That(game.Model.PlayerX,Is.LessThan(drift));
            Set(game.Model,"PlayerX",200d);yield return Keys(Key.A);yield return new WaitForSeconds(.1f);
            Assert.That(game.Model.PlayerX,Is.LessThan(200));
            Set(game.Model,"PlayerX",200d);yield return Keys(Key.Space);yield return new WaitForSeconds(.05f);
            Assert.That(game.Model.PlayerX,Is.LessThan(200));
            Set(game.Model,"PlayerX",200d);yield return Keys(Key.A,Key.D);yield return new WaitForSeconds(.05f);
            Assert.That(game.Model.PlayerX,Is.LessThan(200));
            yield return Keys();Set(game.Model,"PlayerX",200d);yield return Keys(Key.D);
            yield return Keys(Key.Tab,Key.D);double paused=game.Model.PlayerX;
            yield return new WaitForSeconds(.1f);Assert.That(game.Model.PlayerX,Is.EqualTo(paused));
            yield return Keys(Key.D);yield return Keys(Key.Tab,Key.D);
            Set(game.Model,"PlayerX",200d);yield return Keys(Key.D);yield return new WaitForSeconds(.05f);
            Assert.That(game.Model.PlayerX,Is.LessThan(200),"재개 때 유지한 D는 다시 누르기 전까지 차단");
            yield return Keys();Set(game.Model,"PlayerX",200d);yield return Keys(Key.D);yield return new WaitForSeconds(.05f);
            Assert.That(game.Model.PlayerX,Is.GreaterThan(200));
        }
        // 약풍이 끝나는 순간에만 같은 자리에서 화살표가 STOP으로 바뀌는지 확인합니다.
        [UnityTest] public IEnumerator Gust_WarningShowsArrowUntilWindStops()
        {
            yield return Load(16);
            var game = Object.FindFirstObjectByType<GustGame>();
            game.StartGame();
            game.enabled = false;
            var view = game.GetComponent<GustView>();
            var field = game.GetComponent<MiniGameScreenUI>().field;
            var arrow = field.Find("Wind direction").GetComponent<Image>();
            var label = field.Find("Gust warning").GetComponent<TMP_Text>();
            for (int i = 0; i < 360; i++)
            {
                Set(game.Model, "PlayerX", 200d);
                game.Model.Step(1d / 120);
            }
            view.Refresh();
            Assert.That(game.Model.Warning, Is.True);
            Assert.That(arrow.enabled, Is.True);
            Assert.That(label.text, Is.Empty);
            Vector2 arrowPosition = arrow.rectTransform.anchoredPosition;
            yield return null;
            Capture(game, "Warning");

            game.Model.Step(.45);
            view.Refresh();
            Assert.That(game.Model.StopActive, Is.True);
            Assert.That(arrow.enabled, Is.False);
            Assert.That(label.text, Is.EqualTo("STOP"));
            Assert.That(label.rectTransform.anchoredPosition, Is.EqualTo(arrowPosition));
            double x = game.Model.PlayerX;
            game.Model.Step(.05, -1);
            Assert.That(game.Model.PlayerX, Is.LessThan(x));
            yield return null;
            Capture(game, "Stop");
        }
        // 무풍 구간에서 좌우 이동 없이 위아래로 떠 있는지, 일시정지와 재시작이 표시에도 반영되는지 확인합니다.
        [UnityTest]
        public IEnumerator Gust_PlaneFloatsDuringStopAndFreezesOnPause()
        {
            yield return Load(16);
            var game = Object.FindFirstObjectByType<GustGame>();
            game.StartGame();
            game.enabled = false;
            var view = game.GetComponent<GustView>();
            var plane = (RectTransform)game.GetComponent<MiniGameScreenUI>().field.Find("Paper plane");
            view.Refresh();
            Vector2 start = plane.anchoredPosition;
            Set(game.Model, "StopActive", true);
            Field(game.Model, "phaseTimer", 3d);
            game.Model.Step(.55);
            view.Refresh();
            Assert.That(plane.anchoredPosition.y, Is.GreaterThan(start.y));
            Assert.That(plane.anchoredPosition.x, Is.EqualTo(start.x));
            game.Model.Step(1.1);
            view.Refresh();
            Assert.That(plane.anchoredPosition.y, Is.LessThan(start.y));
            Assert.That(plane.anchoredPosition.x, Is.EqualTo(start.x));

            game.PauseGame();
            Vector2 paused = plane.anchoredPosition;
            yield return new WaitForSeconds(.1f);
            Assert.That(plane.anchoredPosition, Is.EqualTo(paused));
            game.ResetGame();
            game.StartGame();
            view.Refresh();
            Assert.That(plane.anchoredPosition, Is.EqualTo(start));
        }

        [UnityTest]
        public IEnumerator Gust_WindStreaksFollowActualDirectionAndPause()
        {
            yield return Load(16);
            var game=Object.FindFirstObjectByType<GustGame>();
            game.StartGame(); game.enabled=false;
            var field=game.GetComponent<MiniGameScreenUI>().field;
            var view=game.GetComponent<GustView>();
            var streak=field.Find("Wind streak 0").GetComponent<Image>();
            var other=field.Find("Wind streak 1").GetComponent<Image>();
            var arrow=field.Find("Wind direction").GetComponent<Image>();
            Assert.That(field.rect.size,Is.EqualTo(new Vector2(100,75)));
            Assert.That(((RectTransform)field.Find("Paper plane")).rect.size,Is.EqualTo(new Vector2(11,9)));
            view.Refresh();
            Assert.That(streak.enabled,Is.True);
            Assert.That(streak.rectTransform.anchoredPosition.y,Is.Not.EqualTo(other.rectTransform.anchoredPosition.y));
            float x=streak.rectTransform.anchoredPosition.x;
            game.Model.Step(.05); view.Refresh();
            Assert.That(streak.rectTransform.anchoredPosition.x,Is.LessThan(x));
            Assert.That(streak.rectTransform.localScale.x,Is.EqualTo(-1));
            Assert.That(arrow.sprite.name,Is.EqualTo("16_wind_left_alert"));

            // 두 STOP 분기 모두 풍향을 숨기고, 무풍이 끝나는 프레임에 화살표와 바람 줄기를 복원합니다.
            var label = field.Find("Gust warning").GetComponent<TMP_Text>();
            Assert.That(label.text, Is.Empty);
            foreach (int direction in new[] { -1, 1 })
            {
                Set(game.Model, "StopActive", true);
                Set(game.Model, "WindDirection", direction);
                Field(game.Model, "phaseTimer", 1d);
                game.Model.Step(.05);
                view.Refresh();
                Assert.That(arrow.enabled, Is.False);
                Assert.That(label.text, Is.EqualTo("STOP"));
                Assert.That(field.GetComponentsInChildren<Image>().Where(i=>i.name.StartsWith("Wind streak")).All(i=>!i.enabled),Is.True);
                Assert.That(field.Find("Paper plane").localScale.x, Is.EqualTo(1));
                Field(game.Model, "phaseTimer", 0d);
                game.Model.Step(1d / 120);
                view.Refresh();
                Assert.That(arrow.enabled, Is.True);
                Assert.That(label.text, Is.Empty);
            }
            Assert.That(streak.enabled,Is.True);
            Assert.That(streak.rectTransform.localScale.x,Is.EqualTo(-1));
            x=streak.rectTransform.anchoredPosition.x;
            game.Model.Step(.1); view.Refresh();
            Assert.That(streak.rectTransform.anchoredPosition.x,Is.LessThan(x));
            Capture(game,"WindPixel");
            game.PauseGame();
            var paused=streak.rectTransform.anchoredPosition;
            yield return new WaitForSeconds(.1f);
            Assert.That(streak.rectTransform.anchoredPosition,Is.EqualTo(paused));
        }

        [UnityTest] public IEnumerator Tomato_CommonLifecycleAndViewport() { yield return Common(15); }
        [UnityTest] public IEnumerator DeadPixel_CommonLifecycleAndViewport() { yield return Common(18); }
        [UnityTest]
        public IEnumerator Baseball_SevenNewSpacePressesWin_HoldDoesNotSwingAgain()
        {
            yield return Load(13); var game=Object.FindFirstObjectByType<BaseballGame>(); yield return Keys(Key.R); yield return Keys();
            int results=0; game.Completed += _=>results++;
            for(int i=1;i<=7;i++)
            {
                yield return Keys(); Set(game.Model,"BallX",BaseballModel.StrikeCenterX); Set(game.Model,"Active",true);
                yield return Keys(Key.Space); Assert.That(game.Model.Hits,Is.EqualTo(i));
                yield return Keys(Key.Space); Assert.That(game.Model.Hits,Is.EqualTo(i));
            }
            Assert.That(game.State,Is.EqualTo(MiniGameState.Succeeded)); Assert.That(results,Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator Baseball_PixelZoneAndSwingFollowThrough()
        {
            yield return Load(13);
            var game=Object.FindFirstObjectByType<BaseballGame>();
            game.StartGame(); game.enabled=false;
            var view=game.GetComponent<BaseballView>();
            var field=game.GetComponent<MiniGameScreenUI>().field;
            var batter=field.Find("Batter").GetComponent<Image>();
            var strike=(RectTransform)field.Find("Strike zone");
            var pitch=field.Find("Pitched ball").GetComponent<Image>();
            var hitBall=field.Find("Hit ball").GetComponent<Image>();
            view.Refresh();
            Assert.That(field.rect.size,Is.EqualTo(new Vector2(100,75)));
            Assert.That(strike.rect.width,Is.EqualTo(14f));
            Assert.That(batter.sprite.name,Is.EqualTo("13_player_ready"));
            // 타자와 겹치는 순간에도 타격존과 공이 앞에 오도록 저장된 Canvas 순서를 검사합니다.
            Assert.That(strike.GetSiblingIndex(),Is.GreaterThan(batter.transform.GetSiblingIndex()));
            Assert.That(pitch.transform.GetSiblingIndex(),Is.GreaterThan(strike.GetSiblingIndex()));
            Assert.That(hitBall.transform.GetSiblingIndex(),Is.GreaterThan(strike.GetSiblingIndex()));

            // 보이는 타격존 가장자리에서 공 중심을 맞혀 세 자세와 타구의 방향을 검증합니다.
            Set(game.Model,"BallX",BaseballModel.StrikeCenterX + BaseballModel.StrikeHalfWidth);
            Set(game.Model,"Active",true);
            view.Refresh();
            Assert.That(pitch.rectTransform.anchoredPosition.y,Is.EqualTo(strike.anchoredPosition.y));
            Assert.That(pitch.rectTransform.anchoredPosition.x,Is.EqualTo(strike.anchoredPosition.x+strike.rect.xMax));
            Capture(game,"FrontLayer");
            game.Model.Swing(); view.Refresh();
            Assert.That(game.Model.Hits,Is.EqualTo(1));
            Assert.That(batter.sprite.name,Is.EqualTo("13_player_swing"));
            Assert.That(pitch.enabled,Is.False);
            Assert.That(hitBall.enabled,Is.True);
            var contact=hitBall.rectTransform.anchoredPosition;
            game.Model.Step(.18); view.Refresh();
            Assert.That(batter.sprite.name,Is.EqualTo("13_player_swingafter"));
            Assert.That(hitBall.rectTransform.anchoredPosition.x,Is.GreaterThan(contact.x));
            Assert.That(hitBall.rectTransform.anchoredPosition.y,Is.GreaterThan(contact.y));
            Capture(game,"FollowThrough");
            game.Model.Step(.16); view.Refresh();
            Assert.That(batter.sprite.name,Is.EqualTo("13_player_ready"));
            Assert.That(hitBall.enabled,Is.False);
        }

        [UnityTest]
        public IEnumerator FishingAndGust_SurvivalCompletionUsesCommonResult()
        {
            foreach(int number in new[]{11,16})
            {
                yield return Load(number); var game=Object.FindFirstObjectByType<MiniGameController>();
                yield return Keys(Key.R); yield return Keys(); int results=0; game.Completed += _=>results++;
                if(game is FishingGame fishing)
                {
                    Set(fishing.Model,"Progress",99.9d); Set(fishing.Model,"FishY",150d); Set(fishing.Model,"CaptureY",150d);
                    Field(fishing.Model,"target",150d); Field(fishing.Model,"moveTimer",100d);
                }
                else { Field(((GustGame)game).Model,"ticks",2159); Set(((GustGame)game).Model,"PlayerX",200d); }
                if(game is FishingGame reel)
                {
                    yield return new WaitForSeconds(.3f);
                    Assert.That(reel.ReelProgress,Is.InRange(.05f,.95f));
                    var field=game.GetComponent<MiniGameScreenUI>().field;
                    Assert.That(((RectTransform)field.Find("Underwater fish")).anchoredPosition.y,Is.GreaterThan(-8.5f));
                    Capture(game,"Reeling");
                    yield return new WaitForSeconds(.55f);
                }
                else yield return new WaitForSeconds(.1f);
                Assert.That(game.State,Is.EqualTo(MiniGameState.Succeeded)); Assert.That(results,Is.EqualTo(1));
                if(game is FishingGame) Capture(game,"FishingResult");
            }
        }
        [UnityTest]
        public IEnumerator Fishing_PixelTrackMatchesCaptureAndActualSuccess()
        {
            yield return Load(11);
            var game=Object.FindFirstObjectByType<FishingGame>();
            game.StartGame(); game.enabled=false;
            var model=game.Model;
            var field=game.GetComponent<MiniGameScreenUI>().field;
            var view=game.GetComponent<FishingView>();
            var capture=field.Find("Capture zone").GetComponent<Image>();
            var marker=field.Find("Fish marker").GetComponent<Image>();
            var line=field.Find("Fishing line").GetComponent<Image>();
            // 수면 그림자는 찌 중심을 감싸며 줄보다 나중에 그려집니다.
            var shadow=(RectTransform)field.Find("Float shadow");
            Assert.That(shadow.GetSiblingIndex(),Is.GreaterThan(line.transform.GetSiblingIndex()));
            Assert.That(shadow.anchoredPosition,Is.EqualTo(new Vector2(-13,3)));
            Assert.That(field.rect.size,Is.EqualTo(new Vector2(100,75)));
            Assert.That(capture.rectTransform.rect.size,Is.EqualTo(new Vector2(7,13)));
            // 물고기 중심이 초록 테두리 위에 도달하는 순간과 모델 판정의 경계를 맞춥니다.
            Set(model,"FishY",115d); Set(model,"Progress",50d); view.Refresh();
            Assert.That(model.Captured,Is.True);
            Assert.That(marker.rectTransform.anchoredPosition.y-capture.rectTransform.anchoredPosition.y,Is.EqualTo(6f));
            Assert.That(line.sprite.name,Is.EqualTo("11_float_stress"));
            var fill=(RectTransform)field.Find("Capture progress");
            Assert.That(fill.rect.height,Is.InRange(26f,27f));
            Assert.That(fill.anchoredPosition.x,Is.EqualTo(28f));
            Capture(game,"Pixel");
            Set(model,"FishY",114d); view.Refresh();
            Assert.That(model.Captured,Is.False);
            Assert.That(line.sprite.name,Is.EqualTo("11_float_release"));
            Set(model,"Progress",99.99d); Set(model,"FishY",150d); model.Step(1d/120);
            view.Refresh();
            Assert.That(model.Result,Is.EqualTo(FishingStep.Success));
            Assert.That(shadow.gameObject.activeSelf,Is.False);
            // 성공 시 물고기 윗부분이 찌 하단에 닿고, 씬의 UI 그리기 순서에서도 찌보다 앞에 옵니다.
            var fish=field.Find("Underwater fish").GetComponent<Image>();
            Assert.That(fish.sprite.name,Is.EqualTo("11_fish_caught"));
            Assert.That(fish.rectTransform.anchoredPosition.y+fish.rectTransform.rect.height/2,Is.EqualTo(2.5f));
            Assert.That(line.rectTransform.anchoredPosition+new Vector2(4,-20.5f),
                Is.EqualTo(fish.rectTransform.anchoredPosition+new Vector2(3.5f,10.5f)));
            Assert.That(fish.transform.GetSiblingIndex(),Is.GreaterThan(line.transform.GetSiblingIndex()));
            Capture(game,"Caught");
            game.ResetGame(); view.Refresh();
            Assert.That(fish.transform.GetSiblingIndex(),Is.LessThan(line.transform.GetSiblingIndex()));
            Assert.That(shadow.gameObject.activeSelf,Is.True);
        }

        // 생성은 모델에서 담당하므로 테스트에서는 마지막 충돌 직전의 아이템만 주입합니다.
        private static void AddItem(TomatoModel model,bool rock)
        {
            var list=(System.Collections.Generic.List<FallingItem>)typeof(TomatoModel).GetField("items",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(model);
            var item=new FallingItem(); Set(item,"X",200d); Set(item,"Y",TomatoModel.BasketTop-TomatoModel.ItemHalfSize); Set(item,"Speed",400d); Set(item,"Rock",rock); list.Add(item);
        }
        [UnityTest]
        public IEnumerator Tomato_PixelArtAndGroundShadowFollowItems()
        {
            yield return Load(15);
            var game=Object.FindFirstObjectByType<TomatoGame>();
            game.StartGame(); game.enabled=false;
            var model=game.Model;
            var field=game.GetComponent<MiniGameScreenUI>().field;
            var view=game.GetComponent<TomatoView>();
            Assert.That(field.rect.size,Is.EqualTo(new Vector2(100,75)));
            Set(model,"BasketX",140d);
            AddItem(model,false);
            var item=model.Items[0];
            Set(item,"X",126d); Set(item,"Y",74d);
            view.Refresh();
            var basket=(RectTransform)field.Find("Basket");
            var fruit=field.Find("Falling item 0").GetComponent<Image>();
            var shadow=field.Find("Ground shadow 0").GetComponent<Image>();
            Assert.That(basket.rect.size,Is.EqualTo(new Vector2(24,16)));
            Assert.That(basket.anchoredPosition.y+basket.rect.height/2,Is.EqualTo(37.5f-56f));
            Assert.That(fruit.sprite.name,Is.EqualTo("15_tomato"));
            Assert.That(fruit.rectTransform.rect.size,Is.EqualTo(new Vector2(7,7)));
            Assert.That(shadow.rectTransform.anchoredPosition.x,Is.EqualTo(fruit.rectTransform.anchoredPosition.x));
            Assert.That(shadow.rectTransform.anchoredPosition.y+shadow.rectTransform.rect.yMin,Is.EqualTo(basket.anchoredPosition.y+basket.rect.yMin));
            Assert.That(shadow.transform.GetSiblingIndex(),Is.LessThan(basket.GetSiblingIndex()));
            Capture(game,"TomatoPixel");
            Set(item,"Rock",true); view.Refresh();
            Assert.That(fruit.sprite.name,Is.EqualTo("15_rock"));
            // 시각 효과도 돌의 착지와 같은 갱신에서 사라집니다.
            Set(item,"Y",TomatoModel.GroundY-TomatoModel.ItemHalfSize);
            model.Step(1d/120,0); view.Refresh();
            Assert.That(fruit.enabled,Is.False);
            Assert.That(shadow.enabled,Is.False);
            Assert.That(model.Result,Is.EqualTo(TomatoStep.Running));
        }

        [UnityTest]
        public IEnumerator Tomato_GroundContactTriggersGameOver()
        {
            yield return Load(15);
            var game=Object.FindFirstObjectByType<TomatoGame>();
            game.StartGame();
            AddItem(game.Model,false);
            var item=game.Model.Items[0];
            Set(item,"X",20d); Set(item,"Y",TomatoModel.GroundY-TomatoModel.ItemHalfSize-1);
            // 바구니 옆의 토마토가 착지선에 닿으면 공통 실패 화면으로 전환합니다.
            yield return new WaitForSeconds(.05f);
            Assert.That(game.State,Is.EqualTo(MiniGameState.Failed));
            Assert.That(game.ResultReason,Is.EqualTo("토마토를 놓쳤습니다!"));
        }

        [UnityTest]
        public IEnumerator Tomato_EighteenCatchesCompleteOnce()
        {
            yield return Load(15); var game=Object.FindFirstObjectByType<TomatoGame>(); yield return Keys(Key.R); yield return Keys();
            Field(game.Model,"spawnTimer",100d); int results=0; game.Completed += _=>results++;
            for(int i=1;i<=18;i++) { AddItem(game.Model,false); yield return new WaitForSeconds(.04f); Assert.That(game.Model.Catches,Is.EqualTo(i)); }
            Assert.That(game.State,Is.EqualTo(MiniGameState.Succeeded)); Assert.That(results,Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator DeadPixel_NewPressMovesOnce_SelectionPersistsAndEighteenWin()
        {
            yield return Load(18); var game=Object.FindFirstObjectByType<DeadPixelGame>(); yield return Keys(Key.R); yield return Keys();
            yield return Keys(Key.A); Assert.That(game.Model.CursorX,Is.Zero); yield return Keys(Key.A); Assert.That(game.Model.CursorX,Is.Zero);
            yield return Keys(); yield return Keys(Key.D); Assert.That(game.Model.CursorX,Is.EqualTo(1));
            int results=0; game.Completed += _=>results++;
            for(int i=1;i<=18;i++)
            {
                yield return Keys(); yield return Keys(Key.A); yield return Keys();
                int previousX=game.Model.CursorX, previousY=game.Model.CursorY;
                Set(game.Model,"TargetIndex",previousY*game.Model.BoardSize+previousX);
                yield return Keys(Key.Space); Assert.That(game.Model.Score,Is.EqualTo(i));
                yield return Keys(Key.Space); Assert.That(game.Model.Score,Is.EqualTo(i));
                Assert.That(game.Model.CursorX,Is.EqualTo(previousX)); Assert.That(game.Model.CursorY,Is.EqualTo(previousY));
                // 실제 씬의 셀 풀과 선택 테두리가 단계별 판 크기와 함께 줄어드는지 확인합니다.
                var view=game.GetComponent<DeadPixelView>(); view.Refresh();
                var cells=(UnityEngine.UI.Image[])typeof(DeadPixelView).GetField("cells",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
                int active=0; foreach(var cell in cells) if(cell.gameObject.activeSelf) active++;
                Assert.That(active,Is.EqualTo(game.Model.BoardSize*game.Model.BoardSize));
                var cursor=(RectTransform)typeof(DeadPixelView).GetField("cursor",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
                Assert.That(cursor.rect.width,Is.EqualTo(60f/game.Model.BoardSize));
            }
            Assert.That(game.State,Is.EqualTo(MiniGameState.Succeeded)); Assert.That(results,Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator AllFive_RealFailureAndRRetryUseCommonContract()
        {
            foreach(int number in new[]{13,11,16,15,18})
            {
                yield return Load(number); var game=Object.FindFirstObjectByType<MiniGameController>(); yield return Keys(Key.R); yield return Keys();
                int results=0; game.Completed += _=>results++;
                if(game is BaseballGame baseball) { Set(baseball.Model,"Active",false); yield return Keys(Key.Space); }
                else if(game is FishingGame fishing) { Field(fishing.Model,"outsideTicks",1199); Set(fishing.Model,"FishY",20d); Set(fishing.Model,"CaptureY",265d); }
                else if(game is GustGame gust) { Set(gust.Model,"PlayerX",14d); }
                else if(game is TomatoGame tomato) { AddItem(tomato.Model,true); }
                else { Set(((DeadPixelGame)game).Model,"TargetIndex",0); yield return Keys(Key.Space); }
                yield return new WaitForSeconds(.1f); Assert.That(game.State,Is.EqualTo(MiniGameState.Failed)); Assert.That(results,Is.EqualTo(1)); Capture(game,"Failed");
                yield return Keys(); yield return Keys(Key.R); Assert.That(game.State,Is.EqualTo(MiniGameState.Playing)); Assert.That(game.RunId,Is.EqualTo(2));
            }
        }
        private IEnumerator Common(int number)
        {
            yield return Load(number); var game = Object.FindFirstObjectByType<MiniGameController>();
            Assert.That(game.GameId, Is.EqualTo("MiniGame" + number)); Assert.That(game.State, Is.EqualTo(MiniGameState.Ready));
            Capture(game, "Ready");
            yield return Keys(Key.R); Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
            yield return Keys(); Capture(game, "Playing");
            yield return Keys(Key.Tab); Assert.That(game.State, Is.EqualTo(MiniGameState.Paused));
            object snapshot = Snapshot(game); yield return Keys(Key.A, Key.Space); yield return new WaitForSeconds(.1f);
            Assert.That(Snapshot(game), Is.EqualTo(snapshot));
            yield return Keys(Key.Tab, Key.A, Key.Space); Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
            yield return Keys(); int results = 0; game.Completed += _ => results++;
            yield return Keys(Key.Z, Key.X, Key.C); Assert.That(game.State, Is.EqualTo(MiniGameState.Succeeded));
            yield return Keys(Key.Z, Key.X, Key.C); Assert.That(results, Is.EqualTo(1)); Capture(game, "Success");
            yield return Keys(); yield return Keys(Key.R); Assert.That(game.RunId, Is.EqualTo(2)); Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
            game.PauseGame();
            var canvas = game.GetComponentInChildren<Canvas>(); Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            var camera = canvas.worldCamera; var field = game.GetComponent<MiniGameScreenUI>().field;
            Assert.That(field.rect.size,Is.EqualTo(new Vector2(100,75)));
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(720, 1280), new Vector2Int(800, 800) })
            {
                var target = new RenderTexture(size.x, size.y, 24); camera.targetTexture = target; camera.rect = new Rect(.15f, .15f, .7f, .7f);
                yield return null; yield return null; Canvas.ForceUpdateCanvases(); game.GetComponent<MiniGameScreenUI>().Refresh(); Canvas.ForceUpdateCanvases(); var corners = new Vector3[4]; field.GetWorldCorners(corners);
                var bottom = camera.WorldToScreenPoint(corners[0]); var top = camera.WorldToScreenPoint(corners[2]);
                Assert.That(bottom.x, Is.GreaterThanOrEqualTo(camera.pixelRect.xMin - .1f)); Assert.That(bottom.y, Is.GreaterThanOrEqualTo(camera.pixelRect.yMin - .1f));
                Assert.That(top.x, Is.LessThanOrEqualTo(camera.pixelRect.xMax + .1f)); Assert.That(top.y, Is.LessThanOrEqualTo(camera.pixelRect.yMax + .1f));
                Assert.That((top.x - bottom.x) / (top.y - bottom.y), Is.EqualTo(4f / 3).Within(.001));
                camera.targetTexture = null; Object.Destroy(target);
            }
            foreach (var label in game.GetComponentsInChildren<TMP_Text>())
            { label.ForceMeshUpdate(true); Assert.That(label.isTextOverflowing, Is.False, label.name); }
        }
        // 실제 URP 카메라의 정적 화면을 저장해 한글·배치·공통 오버레이를 확인합니다.
        private static void Capture(MiniGameController game, string label)
        {
            // 초기 씬에서는 카메라가 컨트롤러의 형제이므로 실제 게임 캔버스에 연결된 카메라를 사용합니다.
            var camera = game.GetComponent<MiniGameScreenUI>().surface.GetComponent<Canvas>().worldCamera;
            var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
            const int width=1000, height=750;
            var target = new RenderTexture(width, height, 24); var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; Canvas.ForceUpdateCanvases(); game.GetComponent<MiniGameScreenUI>().Refresh(); Canvas.ForceUpdateCanvases();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                Directory.CreateDirectory("Logs"); File.WriteAllBytes("Logs/" + game.GameId + "-" + label + ".png", pixels.EncodeToPNG());
            }
            finally { camera.targetTexture = oldTarget; RenderTexture.active = oldActive; Object.Destroy(target); Object.Destroy(pixels); }
        }
    }
}
#endif
