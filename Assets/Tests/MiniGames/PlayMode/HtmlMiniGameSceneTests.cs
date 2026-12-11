#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using GE.MiniGames.Rope;
using GE.MiniGames.Fly;
using GE.MiniGames.SafeZone;
using GE.MiniGames.Stack;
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
    public sealed class HtmlMiniGameSceneTests : InputTestFixture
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
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MiniGame" + number + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return Keys();
        }
        private IEnumerator Keys(params Key[] keys)
        { InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); yield return null; yield return null; }
        private static void Set(object model, string name, object value) => model.GetType().GetProperty(name).SetValue(model, value);
        private static void Field(object model, string name, object value) => model.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(model, value);
        private static object Snapshot(MiniGameController game)
        {
            if (game is RopeGame rope) return (rope.Model.Angle, rope.Progress, rope.Model.HoldTimeLeft);
            if (game is FlyGame fly) return (fly.Model.Elapsed, fly.Model.Flies.Count, fly.Model.Swatter);
            if (game is SafeZoneGame safe) return (safe.Model.Player, safe.Model.Dodged); // 정지 중 이동과 회피 집계가 함께 멈추는지 확인합니다.
            return ((StackGame)game).Model.Current;
        }
        [UnityTest] public IEnumerator Rope_CommonLifecycleAndViewport() { yield return Common(10); }
        // 실제 씬에서 마지막 상자의 생성, 정지/재개, 성공 통지와 재시도 표시를 함께 확인합니다.
        [UnityTest]
        public IEnumerator Rope_FinalCountdownStartsOnLastSpawn()
        {
            yield return Load(10);
            var game = Object.FindFirstObjectByType<RopeGame>();
            var view = game.GetComponent<RopeView>();
            var screen = game.GetComponent<MiniGameScreenUI>();
            game.StartGame();
            int results = 0;
            game.Completed += _ => results++;
            view.Refresh();
            Assert.That(game.Progress, Is.Zero);
            Assert.That(screen.field.Find("Balance countdown"), Is.Null);
            // 생성과 착지는 모델에서 진행하고, 판만 고정해 마지막 생성 틱까지 이동합니다.
            for (int tick = 0; tick < 1600 && game.Progress < 18; tick++)
            {
                Set(game.Model, "Angle", 0d);
                Field(game.Model, "velocity", 0d);
                game.Model.Step(1d / 60, 0);
            }
            view.Refresh();
            Assert.That(game.Progress, Is.EqualTo(18));
            Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
            var clock = screen.field.Find("Balance countdown").GetComponent<RawImage>();
            Assert.That(clock.gameObject.activeSelf, Is.True);
            Assert.That(clock.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(clock.texture, Is.SameAs(screen.numbers[5]));
            Assert.That(clock.texture.name, Is.EqualTo("ui_2d_5"));
            // 화면 중앙에는 외곽선 없이 공통 숫자 원화만 표시합니다.
            Assert.That(clock.GetComponent<Outline>(), Is.Null);
            Capture(game, "FinalHold");
            game.PauseGame();
            yield return new WaitForSeconds(.1f);
            Assert.That(game.Model.HoldTimeLeft, Is.EqualTo(5));
            game.ResumeGame();
            // 일시정지 후 재개해도 정확히 60틱마다 5부터 1까지 공통 원화를 차례로 사용합니다.
            for (int tick = 1; tick <= 299; tick++)
            {
                Set(game.Model, "Angle", 0d);
                Field(game.Model, "velocity", 0d);
                game.Model.Step(1d / 60, 0);
                view.Refresh();
                Assert.That(clock.texture, Is.SameAs(screen.numbers[5 - tick / 60]));
                Assert.That(game.Progress, Is.EqualTo(18));
            }
            Assert.That(results, Is.Zero);
            yield return new WaitForSeconds(.2f);
            Assert.That(game.State, Is.EqualTo(MiniGameState.Succeeded));
            Assert.That(clock.gameObject.activeSelf, Is.False);
            Assert.That(results, Is.EqualTo(1));
            game.StartGame();
            view.Refresh();
            Assert.That(game.Progress, Is.Zero);
            Assert.That(clock.gameObject.activeSelf, Is.False);
        }

        // 낙하와 적재가 실제 씬의 교체 View에도 표시되는 시점을 캡처합니다.
        // 기울어진 판 위에서도 경로 폭과 상자 폭이 같고 낙하 중에는 높이만 변해야 합니다.
        [UnityTest] public IEnumerator Rope_SlicedIndicatorMatchesVerticalDrop()
        {
            yield return Load(10);
            var game=Object.FindFirstObjectByType<RopeGame>();
            game.StartGame(); game.enabled=false;
            var view=game.GetComponent<RopeView>();
            var field=game.GetComponent<MiniGameScreenUI>().field;
            game.Model.Step(.8,0); view.Refresh();
            var box=(RectTransform)field.Find("Balance block");
            var path=field.Find("Box indicator").GetComponent<Image>();
            Assert.That(path.type,Is.EqualTo(Image.Type.Sliced));
            Assert.That(path.sprite.border,Is.EqualTo(new Vector4(1,0,1,0)));
            Assert.That(path.rectTransform.rect.width,Is.EqualTo(box.rect.width).Within(.001f));
            var start=box.anchoredPosition;
            Assert.That(path.rectTransform.anchoredPosition.x,Is.EqualTo(start.x));
            game.Model.Step(.1,1); view.Refresh();
            Assert.That(box.anchoredPosition.x,Is.EqualTo(start.x));
            Assert.That(box.anchoredPosition.y,Is.LessThan(start.y));
            Assert.That(box.localRotation,Is.EqualTo(Quaternion.identity));
            Capture(game,"Indicator");
            game.ResetGame(); view.Refresh();
            Assert.That(path.gameObject.activeSelf,Is.False);
        }
        [UnityTest] public IEnumerator Rope_NewBlocksRenderAfterLanding()
        {
            yield return Load(10);var game=Object.FindFirstObjectByType<RopeGame>();
            game.StartGame();game.enabled=false;
            for(int i=0;i<360;i++){Set(game.Model,"Angle",-3d);game.Model.Step(1d/60,0);}
            Assert.That(game.Model.AttachedBlocks.Count,Is.GreaterThan(0));
            game.GetComponent<RopeView>().Refresh();yield return null;Capture(game,"Blocks");
        }
        [UnityTest] public IEnumerator Fly_CommonLifecycleAndViewport() { yield return Common(17); }
        [UnityTest] public IEnumerator SafeZone_CommonLifecycleAndViewport() { yield return Common(12); }
        [UnityTest]
        public IEnumerator SafeZone_PixelBeamAndBacklightFade()
        {
            yield return Load(12);
            var game = Object.FindFirstObjectByType<SafeZoneGame>();
            game.StartGame(); game.enabled = false;
            var field = game.GetComponent<MiniGameScreenUI>().field;
            var view = game.GetComponent<SafeZoneView>();
            var beam = field.Find("Beam 0").GetComponent<Image>();
            var glow = field.Find("Fading glow 0").GetComponent<Image>();
            var player = field.Find("Player ship").GetComponent<Image>();
            Assert.That(player.rectTransform.rect.size, Is.EqualTo(new Vector2(13,6)));
            Field(game.Model, "spawnTimer", 100d);
            Set(game.Model, "Player", new Vector2(264,212));
            var attacks = (System.Collections.Generic.List<ZoneAttack>)typeof(SafeZoneModel)
                .GetField("attacks",BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game.Model);
            var vertical = new ZoneAttack();
            var horizontal = new ZoneAttack();
            Set(vertical,"Bounds",new Rect(80,0,76,300));
            Set(horizontal,"Bounds",new Rect(0,68,400,76));
            attacks.Add(vertical); attacks.Add(horizontal);
            view.Refresh();
            Assert.That(beam.sprite.name, Is.EqualTo("12_attack_indicator"));
            game.Model.Step(1,0,0); view.Refresh();
            Assert.That(beam.sprite.name, Is.EqualTo("12_attack"));
            Assert.That(beam.rectTransform.rect.size, Is.EqualTo(new Vector2(100,19)));
            Capture(game,"CrossedBeams");
            game.Model.Step(.2,0,0); view.Refresh();
            Assert.That(beam.enabled, Is.False);
            Assert.That(glow.sprite.name, Is.EqualTo("12_attack_backlight"));
            Assert.That(glow.color.a, Is.EqualTo(1));
            game.PauseGame(); yield return new WaitForSeconds(.1f);
            Assert.That(glow.color.a, Is.EqualTo(1));
            game.ResumeGame();
            yield return null; // 재개 직후 공통 정지 오버레이가 갱신된 화면을 캡처합니다.
            // 같은 후광 안을 통과하는 동안 실제 피격과 알파의 변화가 독립적으로 진행됩니다.
            Set(game.Model,"Player",new Vector2(112,108));
            game.Model.Step(.25,0,0); view.Refresh();
            Assert.That(game.Model.Result, Is.EqualTo(SafeZoneStep.Running));
            Assert.That(glow.color.a, Is.EqualTo(.5f).Within(.0001));
            Capture(game,"FadingGlow");
            game.Model.Step(.25,0,0); view.Refresh();
            Assert.That(glow.enabled, Is.False);
        }
        [UnityTest] public IEnumerator Stack_CommonLifecycleAndViewport() { yield return Common(14); }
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
            var camera = canvas.worldCamera; var field = game.GetComponentsInChildren<RectTransform>().Single(t => t.name == ((number == 10 || number == 12 || number == 14 || number == 17) ? "Playfield 100 x 75" : "Playfield 400 x 300"));
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(720, 1280), new Vector2Int(800, 800) })
            {
                var target = new RenderTexture(size.x, size.y, 24); camera.targetTexture = target; camera.rect = new Rect(.15f, .15f, .7f, .7f);
                yield return null; yield return null; Canvas.ForceUpdateCanvases(); if(number==10 || number==12 || number==14 || number==17) game.GetComponent<MiniGameScreenUI>().Refresh(); Canvas.ForceUpdateCanvases(); var corners = new Vector3[4]; field.GetWorldCorners(corners);
                var bottom = camera.WorldToScreenPoint(corners[0]); var top = camera.WorldToScreenPoint(corners[2]);
                Assert.That(bottom.x, Is.GreaterThanOrEqualTo(camera.pixelRect.xMin - .1f)); Assert.That(bottom.y, Is.GreaterThanOrEqualTo(camera.pixelRect.yMin - .1f));
                Assert.That(top.x, Is.LessThanOrEqualTo(camera.pixelRect.xMax + .1f)); Assert.That(top.y, Is.LessThanOrEqualTo(camera.pixelRect.yMax + .1f));
                Assert.That((top.x - bottom.x) / (top.y - bottom.y), Is.EqualTo(4f / 3).Within(.001));
                camera.targetTexture = null; Object.Destroy(target);
            }
            foreach (var label in game.GetComponentsInChildren<TMP_Text>(number != 10 && number != 12 && number != 14 && number != 17))
            { label.ForceMeshUpdate(true); Assert.That(label.isTextOverflowing, Is.False, label.name); }
        }
        [UnityTest]
        public IEnumerator RopeAndSafeZone_ActualFailuresReportOnceAndRetry()
        {
            foreach (int number in new[] { 10, 12 })
            {
                yield return Load(number); var game = Object.FindFirstObjectByType<MiniGameController>();
                int results = 0; game.Completed += _ => results++;
                yield return Keys(Key.R); yield return Keys();
                if (game is RopeGame rope) Set(rope.Model, "Angle", 47d);
                else
                {
                    var model = ((SafeZoneGame)game).Model;
                    var attacks = (System.Collections.Generic.List<ZoneAttack>)typeof(SafeZoneModel).GetField("attacks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(model);
                    var attack = new ZoneAttack(); Set(attack, "Bounds", new Rect(160, 0, 80, 300)); Set(attack, "Striking", true); attacks.Add(attack);
                }
                // 균형잡기는 낙하가 보인 뒤 실패하므로 낙하 종료까지 기다립니다.
                yield return new WaitForSeconds(1f);
                Assert.That(game.State, Is.EqualTo(MiniGameState.Failed)); Assert.That(results, Is.EqualTo(1)); Capture(game, "Failed");
                yield return Keys(Key.R); Assert.That(game.State, Is.EqualTo(MiniGameState.Playing)); Assert.That(game.RunId, Is.EqualTo(2));
            }
        }
        // 타격 시각을 검증할 때는 실제 파리를 잠시 앉혀 두고 선딜 뒤에 판정되도록 합니다.
        private static void PlaceSittingFly(FlyInsect fly, Vector2 position)
        {
            Set(fly, "Position", position);
            Set(fly, "Sitting", true);
            Field(fly, "SitTimer", .8f);
            Field(fly, "ScareTimer", 0f);
        }

        [UnityTest]
        public IEnumerator Fly_SpaceHitsOncePerPressAndFiveHitsSucceed()
        {
            yield return Load(17); var game = Object.FindFirstObjectByType<FlyGame>();
            yield return Keys(Key.R); yield return Keys(); int results = 0; game.Completed += _ => results++;
            for (int i = 1; i <= 5; i++)
            {
                yield return Keys(); PlaceSittingFly(game.Model.Flies[0], game.Model.StrikeCenter);
                yield return Keys(Key.Space);
                yield return new WaitForSeconds(.06f);
                Assert.That(game.Model.Hits, Is.EqualTo(i));
                // 후딜레이가 끝나도 Space를 계속 누르면 새 타격이 발생하지 않습니다.
                game.Model.Step(.5f, 0, 0);
                // 빈 화면의 확정 등장까지 진행한 뒤에도 누르고 있던 키가 다음 파리를 잡으면 안 됩니다.
                if (!game.Model.Success)
                {
                    if (game.Model.Flies.Count == 0) game.Model.Step(3, 0, 0);
                    Set(game.Model.Flies[0], "Position", game.Model.StrikeCenter);
                }
                yield return Keys(Key.Space); Assert.That(game.Model.Hits, Is.EqualTo(i));
            }
            Assert.That(game.State, Is.EqualTo(MiniGameState.Succeeded)); Assert.That(results, Is.EqualTo(1));
            // 다섯 번째 파리도 성공 화면이 열린 뒤 모델 시간에 맞춰 떠오릅니다.
            yield return new WaitForSeconds(.2f);
            Assert.That(game.GetComponent<MiniGameScreenUI>().field.Find("Ghost 4").GetComponent<Image>().enabled,Is.True);
        }
        // 씬의 실제 그림자 자리에 내려찍고 일시정지 동안 고정한 뒤 원래 높이로 복귀합니다.
        [UnityTest]
        public IEnumerator Fly_SpaceLandsOnShadowAndPauseFreezesRecovery()
        {
            yield return Load(17);
            var game = Object.FindFirstObjectByType<FlyGame>();
            var field = game.GetComponent<MiniGameScreenUI>().field;
            var tool = (RectTransform)field.Find("Swatter");
            var shadow = (RectTransform)field.Find("Swatter shadow");
            yield return Keys(Key.R);
            yield return Keys();
            Vector2 raised = tool.anchoredPosition;
            Vector2 landing = shadow.anchoredPosition;
            // 화면 좌표에서 원화의 왼쪽 2칸, 아래 4칸에 공통 70% 배율을 적용합니다.
            Assert.That(landing.x - raised.x, Is.EqualTo(-1.4f).Within(.001f));
            Assert.That(landing.y - raised.y, Is.EqualTo(-2.8f).Within(.001f));
            Set(game.Model.Flies[0], "Position", new Vector2(40, 40));
            yield return Keys(Key.Space, Key.D);
            yield return new WaitForSeconds(.06f);
            Assert.That(tool.anchoredPosition, Is.EqualTo(landing));
            Assert.That(shadow.anchoredPosition, Is.EqualTo(landing));
            Assert.That(game.Model.Hits, Is.Zero);
            game.PauseGame();
            yield return Keys();
            yield return new WaitForSeconds(.55f);
            Assert.That(tool.anchoredPosition, Is.EqualTo(landing));
            game.ResumeGame();
            game.Model.Step(.5f, 0, 0);
            game.GetComponent<FlyView>().Refresh();
            Assert.That(tool.anchoredPosition, Is.EqualTo(raised));
            Assert.That(shadow.anchoredPosition, Is.EqualTo(landing));
        }

        [UnityTest]
        public IEnumerator Fly_MultipleSpritesStayBehindSwatterAndReset()
        {
            yield return Load(17);
            var game = Object.FindFirstObjectByType<FlyGame>();
            game.StartGame(); game.enabled = false;
            var view = game.GetComponent<FlyView>();
            var field = game.GetComponent<MiniGameScreenUI>().field;
            // 5초째 추가 등장이 성공하는 시드를 골라 실제 개체별 렌더링과 재시작을 확인합니다.
            FlyModel model = null;
            for (int seed = 0; seed < 100; seed++)
            {
                model = new FlyModel(seed);
                model.Step(5.25f, 0, 0);
                if (model.Flies.Count == 2) break;
            }
            Assert.That(model.Flies.Count, Is.EqualTo(2));
            Set(game, "Model", model);
            view.Refresh();
            var images = field.GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("Flying insect")).ToArray();
            Assert.That(images.Length, Is.EqualTo(2));
            for (int i = 0; i < images.Length; i++)
            {
                Assert.That(images[i].enabled, Is.True);
                Assert.That(images[i].transform.GetSiblingIndex(), Is.LessThan(field.Find("Swatter").GetSiblingIndex()));
                Vector2 p = model.Flies[i].Position;
                Assert.That(images[i].rectTransform.anchoredPosition, Is.EqualTo(new Vector2(p.x-200,150-p.y)/4));
            }
            Capture(game,"Multiple");
            PlaceSittingFly(model.Flies[0], model.StrikeCenter);
            Assert.That(model.Swing(), Is.True);
            model.Step(FlyModel.WindupSeconds,0,0);
            view.Refresh();
            Assert.That(images.Count(i => i.enabled), Is.EqualTo(1));
            model.Step(.51f,0,0);
            PlaceSittingFly(model.Flies[0], model.StrikeCenter);
            Assert.That(model.Swing(), Is.True);
            model.Step(FlyModel.WindupSeconds,0,0);
            view.Refresh();
            Assert.That(images.Any(i => i.enabled), Is.False);
            game.ResetGame(); view.Refresh();
            Assert.That(images.Count(i => i.enabled), Is.EqualTo(1));
            Assert.That(game.Model.Hits, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Fly_GhostRisesAndFadesFromTheCatchPoint()
        {
            yield return Load(17);
            var game=Object.FindFirstObjectByType<FlyGame>();
            game.StartGame(); game.enabled=false;
            var model=game.Model;
            var field=game.GetComponent<MiniGameScreenUI>().field;
            var view=game.GetComponent<FlyView>();
            var swatter=field.Find("Swatter").GetComponent<Image>();
            var corpse=field.Find("Caught fly 0").GetComponent<Image>();
            var ghost=field.Find("Ghost 0").GetComponent<Image>();
            Assert.That(field.rect.size,Is.EqualTo(new Vector2(100,75)));
            // 같은 배율로 줄인 파리와 파리채가 겹치면 파리채를 앞에 그립니다.
            var fly=field.Find("Flying insect").GetComponent<Image>();
            Assert.That(swatter.transform.GetSiblingIndex(),Is.GreaterThan(fly.transform.GetSiblingIndex()));
            foreach(var image in new[]{swatter,fly,corpse,ghost})
                Assert.That(image.rectTransform.rect.size,Is.EqualTo(image.sprite.rect.size*.7f));

            // 타격 원점은 파리채 머리와 정렬되며 새 파리 위치가 아니라 잡힌 파리 위치에서 연출을 시작합니다.
            Set(model,"Swatter",new Vector2(266,105)); PlaceSittingFly(model.Flies[0],new Vector2(260,116));
            Assert.That(model.Swing(),Is.True);
            model.Step(FlyModel.WindupSeconds / 2,0,0); view.Refresh();
            // 선딜의 절반에는 살아 있고 착지 시점부터 잡힌 파리로 교체됩니다.
            Assert.That(corpse.enabled,Is.False);
            Assert.That(fly.enabled,Is.True);
            model.Step(FlyModel.WindupSeconds / 2,0,0); view.Refresh();
            Assert.That(corpse.enabled,Is.True);
            Assert.That(corpse.sprite.name,Is.EqualTo("17_fly_death"));
            Assert.That(corpse.rectTransform.anchoredPosition,Is.EqualTo(new Vector2(15,8.5f)));
            Assert.That(ghost.enabled,Is.False);
            model.Step(.2f,0,0); view.Refresh();
            Assert.That(ghost.enabled,Is.True);
            Assert.That(ghost.sprite.name,Is.EqualTo("17_fly_ghost"));
            float y=ghost.rectTransform.anchoredPosition.y, alpha=ghost.color.a;
            game.PauseGame(); yield return new WaitForSeconds(.1f);
            Assert.That(ghost.rectTransform.anchoredPosition.y,Is.EqualTo(y));
            Assert.That(ghost.color.a,Is.EqualTo(alpha));
            game.ResumeGame(); yield return null;
            model.Step(.45f,0,0); view.Refresh();
            Assert.That(ghost.rectTransform.anchoredPosition.y,Is.GreaterThan(y));
            Assert.That(ghost.color.a,Is.LessThan(alpha));
            Capture(game,"GhostRise");
            model.Step(1.4f,0,0); view.Refresh();
            Assert.That(ghost.enabled,Is.False);
            game.ResetGame(); view.Refresh();
            Assert.That(corpse.enabled,Is.False);
        }

        [UnityTest]
        public IEnumerator Stack_HeldAndSimultaneousKeysDoNotDropTwice_ThenSevenWin()
        {
            yield return Load(14); var game = Object.FindFirstObjectByType<StackGame>();
            yield return Keys(Key.R); yield return Keys(); int results = 0; game.Completed += _ => results++;
            for (int i = 1; i <= 7; i++)
            {
                yield return Keys(); var top = game.Model.Blocks.Last(); Set(game.Model, "Current", game.Model.Current.AtX(top.X));
                yield return Keys(Key.W, Key.A, Key.Space); Assert.That(game.Model.Count, Is.EqualTo(i));
                yield return Keys(Key.W, Key.A, Key.Space); Assert.That(game.Model.Count, Is.EqualTo(i));
            }
            Assert.That(game.State, Is.EqualTo(MiniGameState.Succeeded)); Assert.That(results, Is.EqualTo(1)); Capture(game, "FullTower");
        }
        [UnityTest]
        public IEnumerator Stack_PixelArtCropsAndCameraKeepsNextRowVisible()
        {
            yield return Load(14);
            var game=Object.FindFirstObjectByType<StackGame>();
            Field(game,"randomSeed",4); game.StartGame(); game.enabled=false;
            var field=game.GetComponent<MiniGameScreenUI>().field;
            var view=game.GetComponent<StackView>();
            var tower=(RectTransform)field.Find("Scrolling tower");
            var moving=tower.Find("Moving block").GetComponent<RawImage>();
            var baseBox=tower.Find("Block 0").GetComponent<RawImage>();
            view.Refresh();
            Assert.That(field.rect.size,Is.EqualTo(new Vector2(100,75)));
            Assert.That(baseBox.texture.name,Is.EqualTo("14_basebox"));
            Assert.That(baseBox.rectTransform.rect.size,Is.EqualTo(new Vector2(29,14)));

            // 받침 밖으로 나온 왼쪽 2픽셀은 판정에서 잘리고 화면에서도 같은 위치부터 표시됩니다.
            var model=game.Model;
            Set(model,"Current",model.Current.AtX(model.Blocks[0].X-8));
            var incoming=model.Current;
            model.Drop(); view.Refresh();
            var first=tower.Find("Block 1").GetComponent<RawImage>();
            Assert.That(first.rectTransform.rect.width,Is.EqualTo((incoming.Width-8)/4));
            Assert.That(first.uvRect.x,Is.EqualTo((incoming.ArtOffset+8)/StackModel.ArtWidth(incoming.Variant)));
            Assert.That(first.texture.name,Is.EqualTo("14_randombox_"+incoming.Variant));

            Set(model,"Current",model.Current.AtX(model.Blocks.Last().X+4));
            model.Drop();
            Set(model,"Current",model.Current.AtX(62*StackModel.UnitsPerPixel)); view.Refresh();
            Assert.That(tower.anchoredPosition.y,Is.Zero);
            Capture(game,"PixelStack");
            Set(model,"Current",model.Current.AtX(model.Blocks.Last().X));
            model.Drop(); view.Refresh();
            Assert.That(tower.anchoredPosition.y,Is.EqualTo(-14));
            Assert.That(tower.anchoredPosition.y+moving.rectTransform.anchoredPosition.y+7,Is.EqualTo(26.5f));
        }

        // 실제 URP 카메라의 정적 화면을 저장해 한글·배치·공통 오버레이를 확인합니다.
        private static void Capture(MiniGameController game, string label)
        {
            var camera = game.GetComponentInChildren<Camera>(); var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
            int width=game is RopeGame || game is SafeZoneGame || game is StackGame || game is FlyGame ? 1000 : 900, height=game is RopeGame || game is SafeZoneGame || game is StackGame || game is FlyGame ? 750 : 1000;
            var target = new RenderTexture(width, height, 24); var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; Canvas.ForceUpdateCanvases(); if(game is RopeGame || game is SafeZoneGame || game is StackGame || game is FlyGame) game.GetComponent<MiniGameScreenUI>().Refresh(); Canvas.ForceUpdateCanvases();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                Directory.CreateDirectory("Logs"); File.WriteAllBytes("Logs/" + game.GameId + "-" + label + ".png", pixels.EncodeToPNG());
            }
            finally { camera.targetTexture = oldTarget; RenderTexture.active = oldActive; Object.Destroy(target); Object.Destroy(pixels); }
        }
    }
}
#endif
