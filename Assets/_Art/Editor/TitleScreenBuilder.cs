using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GE.Art.Editor
{
    /// <summary>
    /// Lobby 씬을 타이틀 화면으로 구성하는 Editor 전용 도구(Tools > Art > Build Title Screen (Lobby)).
    ///
    /// - 배경: MainGame의 Map을 프리팹 연결을 유지한 채 복제해 Lobby의 TitleRoom으로 둔다. 방을 고치면 이 도구를 다시 실행한다.
    ///   문·옷장·창문 제어 컴포넌트는 타이틀에서 쓰지 않으므로 복제본에서 뺀다. PlayerInBed는 1인칭 카메라용(머리 없음)이라
    ///   제3자 시점에서 어색하므로 복제본에서 끈다.
    /// - 조명·화면: MainGame의 달빛(Directional Light), 주변광, Global Volume, 카메라의 레트로 화면 설정을 그대로 맞춘다.
    ///   침대 위 게임기 불빛(TitleConsoleGlow)을 더한다.
    /// - UI: TitleCanvas에 제목·메뉴(게임 시작/설정/크레딧/게임 종료)·설정 패널·크레딧 패널·시작 페이드를 만들고
    ///   버튼 OnClick을 TitleScreen의 공개 메서드에 저장한다. 글꼴은 메인 UI Static 폰트(Spoqa)만 쓴다.
    /// - 기존 개발용 임시 페이지(UIsRoot/PageLobby)는 씬에서 빼고 프리팹 에셋은 남긴다. EventSystem은 씬 최상위로 옮겨 유지하고,
    ///   MenuManager(Manager/SceneFollowManager)는 그대로 둔다. 씬 전환 흐름(Lobby → MainGame)은 바꾸지 않는다.
    /// 다시 실행하면 이 도구가 만든 오브젝트만 지우고 새로 만든다. 열린 씬에 저장하지 않은 변경이 있으면 아무것도 하지 않는다.
    /// </summary>
    public static class TitleScreenBuilder
    {
        private const string LobbyPath = "Assets/Scenes/Lobby.unity";
        private const string MainGamePath = "Assets/Scenes/MainGame.unity";
        // 게임 화면의 모든 텍스트는 갈무리(Galmuri11) 글꼴을 씁니다.
        private const string FontPath = GalmuriFontApplier.GalmuriFontPath;

        private const string RoomName = "TitleRoom";
        private const string CanvasName = "TitleCanvas";
        private const string GlowName = "TitleConsoleGlow";

        // 임시 제목입니다. 정해지면 Lobby의 TitleCanvas/TitleText만 바꾸거나 여기 값을 고치고 다시 실행합니다.
        private const string TitleLabel = "엄마 몰래";
        private const string TaglineLabel = "엄마에게 들키지 말 것";
        private const string CreditsBody = "만든 사람들\n\n천정훈    한석민    양소은    이진효    허성은";

        // 방문 쪽 높은 모서리에서 침대와 창문을 내려다보는 구도. 화면 왼쪽의 어두운 바닥·벽에 제목과 메뉴를 둔다.
        private static readonly Vector3 CameraPosition = new Vector3(2.6f, 2.2f, 2.8f);
        private static readonly Vector3 CameraLookAt = new Vector3(-0.5f, 0.8f, -1.5f);
        private const float CameraFieldOfView = 50f;
        private static readonly Vector3 GlowPosition = new Vector3(-0.7f, 1.15f, -1.5f);

        private static readonly Color TextColor = new Color(0.93f, 0.9f, 0.85f);
        private static readonly Color DimTextColor = new Color(0.72f, 0.7f, 0.68f, 0.9f);
        private static readonly Color PanelColor = new Color(0.03f, 0.03f, 0.05f, 0.92f);

        [MenuItem("Tools/Art/Build Title Screen (Lobby)")]
        private static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.isDirty) return $"저장하지 않은 변경이 있는 씬({open.name})이 열려 있어 중단했습니다. 저장하거나 정리한 뒤 다시 실행하세요.";
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) return "갈무리 폰트를 찾을 수 없습니다: " + FontPath;

            Scene main = EditorSceneManager.OpenScene(MainGamePath, OpenSceneMode.Single);
            Scene lobby = EditorSceneManager.OpenScene(LobbyPath, OpenSceneMode.Additive);
            var report = new List<string>();

            // MainGame이 활성 씬일 때 주변광 설정을 읽어 두었다가 Lobby를 활성으로 바꾼 뒤 그대로 쓴다.
            var ambient = AmbientSnapshot.Capture();
            SceneManager.SetActiveScene(lobby);
            ambient.Apply();

            RemoveGenerated(lobby);
            MoveEventSystemToRoot(lobby, report);

            GameObject room = CopyRoom(main, lobby, report);
            CopyCameraAndLighting(main, lobby, report);
            Light glow = CreateLight(lobby, GlowName, GlowPosition, LightType.Point, new Color(0.55f, 0.75f, 1f), 1.6f, 1.8f, LightShadows.None);

            BuildCanvas(lobby, font, glow, report);

            EditorSceneManager.MarkSceneDirty(lobby);
            EditorSceneManager.SaveScene(lobby);
            // 방 복제 때문에 바뀐 MainGame은 저장하지 않고 닫는다. 결과를 바로 볼 수 있게 Lobby만 열어 둔다.
            EditorSceneManager.CloseScene(main, true);
            report.Add(room != null ? "Lobby 저장 완료" : "방 복제 실패");
            return string.Join("; ", report);
        }

        // ---------------- 씬 정리 ----------------

        private static void RemoveGenerated(Scene lobby)
        {
            foreach (GameObject root in lobby.GetRootGameObjects())
                if (root.name == RoomName || root.name == CanvasName || root.name == GlowName)
                    Object.DestroyImmediate(root);
        }

        // 기존 임시 페이지 Canvas(UIsRoot) 안의 EventSystem을 씬 최상위로 옮기고 임시 페이지를 뺀다(프리팹 에셋은 유지).
        private static void MoveEventSystemToRoot(Scene lobby, List<string> report)
        {
            GameObject legacy = lobby.GetRootGameObjects().FirstOrDefault(g => g.name == "UIsRoot");
            if (legacy == null) return;
            var eventSystem = legacy.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true);
            if (eventSystem != null) eventSystem.transform.SetParent(null, false);
            Object.DestroyImmediate(legacy);
            report.Add("임시 페이지(UIsRoot/PageLobby) 제거, EventSystem 최상위 이동");
        }

        // ---------------- 배경 ----------------

        private static GameObject CopyRoom(Scene main, Scene lobby, List<string> report)
        {
            GameObject map = FindInScene(main, "Map");
            if (map == null) { report.Add("MainGame에 Map이 없습니다"); return null; }

            // 붙여넣기 복제는 가구 프리팹 연결을 유지하므로 씬에는 바뀐 값만 저장된다.
            Selection.objects = new Object[] { map };
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            GameObject room = Selection.activeGameObject;
            if (room == null || room == map)
            {
                room = Object.Instantiate(map);
                report.Add("붙여넣기 복제 실패로 일반 복제 사용(프리팹 연결 없음)");
            }
            Selection.objects = new Object[0];
            room.name = RoomName;
            if (room.transform.parent != null) room.transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(room, lobby);

            // 문·옷장·창문 제어는 MainGame 이벤트용이라 타이틀 복제본에서는 뺀다.
            int removed = 0;
            foreach (var behaviour in room.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour is DoorController || behaviour is ClosetDoors || behaviour is WindowController)
                {
                    Object.DestroyImmediate(behaviour);
                    removed++;
                }
            }

            // 1인칭 몸·팔(머리 없음)은 타이틀 구도에서 어색하게 보이므로 끈다. 침대는 비어 있고 게임기 불빛만 남는다.
            Transform playerInBed = room.transform.Find("PlayerInBed");
            if (playerInBed != null) playerInBed.gameObject.SetActive(false);
            report.Add($"방 복제(제어 컴포넌트 {removed}개 제외, PlayerInBed 끔)");
            return room;
        }

        private static void CopyCameraAndLighting(Scene main, Scene lobby, List<string> report)
        {
            Camera mainCamera = FindInScene(main, "Base/Main Camera")?.GetComponent<Camera>();
            Camera titleCamera = FindInScene(lobby, "Base/Main Camera")?.GetComponent<Camera>();
            if (mainCamera != null && titleCamera != null)
            {
                titleCamera.CopyFrom(mainCamera);
                PasteValues(mainCamera.GetComponent<UniversalAdditionalCameraData>(), titleCamera.gameObject);
                // 레트로 화면 효과도 MainGame 카메라와 같은 값으로 맞춘다. 시선 조작 컴포넌트는 복사하지 않는다.
                PasteValues(mainCamera.GetComponent<GE.Rendering.RetroScreenCamera>(), titleCamera.gameObject);
                titleCamera.transform.SetPositionAndRotation(CameraPosition, Quaternion.LookRotation(CameraLookAt - CameraPosition));
                titleCamera.fieldOfView = CameraFieldOfView;
                report.Add("카메라 설정 복사");
            }

            Light moon = FindInScene(main, "Base/Directional Light")?.GetComponent<Light>();
            Light titleMoon = FindInScene(lobby, "Base/Directional Light")?.GetComponent<Light>();
            if (moon != null && titleMoon != null)
            {
                PasteValues(moon, titleMoon.gameObject);
                PasteValues(moon.GetComponent<UniversalAdditionalLightData>(), titleMoon.gameObject);
                titleMoon.transform.rotation = moon.transform.rotation;
                report.Add("달빛 복사");
            }

            Volume volume = FindInScene(main, "Base/Global Volume")?.GetComponent<Volume>();
            Volume titleVolume = FindInScene(lobby, "Base/Global Volume")?.GetComponent<Volume>();
            if (volume != null && titleVolume != null)
            {
                titleVolume.isGlobal = volume.isGlobal;
                titleVolume.weight = volume.weight;
                titleVolume.priority = volume.priority;
                titleVolume.sharedProfile = volume.sharedProfile;
                report.Add($"Volume 프로필 연결({(volume.sharedProfile != null ? volume.sharedProfile.name : "없음")})");
            }
        }

        private static Light CreateLight(Scene lobby, string name, Vector3 position, LightType type, Color color, float intensity, float range, LightShadows shadows)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, lobby);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            return light;
        }

        // ---------------- UI ----------------

        private static void BuildCanvas(Scene lobby, TMP_FontAsset font, Light glow, List<string> report)
        {
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasGo, lobby);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var screen = canvasGo.AddComponent<TitleScreen>();

            // 제목(화면 왼쪽 중앙 위)
            var title = NewText("TitleText", canvasGo.transform, font, TitleLabel, 140f, TextColor, TextAlignmentOptions.Left);
            Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(150f, 250f), new Vector2(1100f, 180f));
            var tagline = NewText("TaglineText", canvasGo.transform, font, TaglineLabel, 34f, DimTextColor, TextAlignmentOptions.Left);
            Place(tagline.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(158f, 140f), new Vector2(900f, 50f));
            tagline.characterSpacing = 8f;

            // 메뉴(텍스트 자체 Button, 배경 Image 없음)
            var menu = NewRect("MainMenu", canvasGo.transform);
            Place(menu, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(160f, 30f), new Vector2(520f, 340f));
            var menuGroup = menu.gameObject.AddComponent<CanvasGroup>();
            var layout = menu.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            // 난이도 UI도 씬에 저장합니다. MainMenu의 세로 배치를 유지하면서 첫 줄만 가로로 묶습니다.
            var startRow = NewRect("StartRow", menu);
            startRow.sizeDelta = new Vector2(520f, 67.2f);
            var row = startRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 24f;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var startButton = TextButton("StartButton", startRow, font, "게임 시작", 48f, screen.StartGame);
            ((RectTransform)startButton.transform).sizeDelta = new Vector2(240f, 67.2f);
            // 난이도 선택: < 이름 > . 화살표는 그 방향으로 바꿀 수 있을 때만 TitleScreen이 보입니다.
            var difficultySelector = NewRect("DifficultySelector", startRow);
            difficultySelector.sizeDelta = new Vector2(320f, 67.2f);
            var selectorLayout = difficultySelector.gameObject.AddComponent<HorizontalLayoutGroup>();
            selectorLayout.spacing = 8f;
            selectorLayout.childAlignment = TextAnchor.MiddleLeft;
            selectorLayout.childControlWidth = false;
            selectorLayout.childControlHeight = false;
            selectorLayout.childForceExpandWidth = false;
            selectorLayout.childForceExpandHeight = false;
            var leftArrow = TextButton("DifficultyLeftButton", difficultySelector, font, "<", 48f, screen.PreviousDifficulty);
            ((RectTransform)leftArrow.transform).sizeDelta = new Vector2(48f, 67.2f);
            // 씬 재설치 시에도 로비와 엔딩의 첫 단계 표시명을 공유합니다.
            var difficultyButton = TextButton("DifficultyButton", difficultySelector, font, MainGameDifficultySession.DisplayName(MainGameDifficulty.Normal), 48f, screen.StartSelectedDifficulty);
            ((RectTransform)difficultyButton.transform).sizeDelta = new Vector2(208f, 67.2f);
            difficultyButton.GetComponent<TMP_Text>().alignment = TextAlignmentOptions.Center;
            var arrow = TextButton("DifficultyArrowButton", difficultySelector, font, ">", 48f, screen.NextDifficulty);
            ((RectTransform)arrow.transform).sizeDelta = new Vector2(48f, 67.2f);
            difficultySelector.gameObject.SetActive(false);
            TextButton("SettingsButton", menu, font, "설정", 48f, screen.OpenSettings);
            TextButton("CreditsButton", menu, font, "크레딧", 48f, screen.OpenCredits);
            TextButton("QuitButton", menu, font, "게임 종료", 48f, screen.QuitGame);

            // 타이틀을 다시 만들어도 저장된 로비와 같은 두 설정 행과 조명 참조를 연결합니다.
            var settings = NewPanel("SettingsPanel", canvasGo.transform, font, "설정");
            var slider = NewSettingRow(settings, font, "MasterVolume", "전체 음량", 50f, 1f, screen.SetMasterVolume, out var volumeValue);
            var brightness = NewSettingRow(settings, font, "Brightness", "밝기", -40f, RoomBrightness.DefaultValue, screen.SetBrightness, out var brightnessValue);
            var moon = FindInScene(lobby, "Base/Directional Light");
            var room = moon != null ? moon.GetComponent<RoomBrightness>() : null;
            if (moon != null && room == null) room = moon.AddComponent<RoomBrightness>();
            AddCloseButton(settings, font, screen);

            // 크레딧 패널
            var credits = NewPanel("CreditsPanel", canvasGo.transform, font, "크레딧");
            var body = NewText("CreditsText", credits, font, CreditsBody, 36f, TextColor, TextAlignmentOptions.Center);
            Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(680f, 200f));
            AddCloseButton(credits, font, screen);

            // 게임 시작 페이드: MainGame의 검은 일차 화면으로 끊김 없이 이어지도록 전체를 검게 덮는다.
            var fade = NewRect("FadeOverlay", canvasGo.transform);
            Stretch(fade);
            var fadeImage = fade.gameObject.AddComponent<Image>();
            fadeImage.color = Color.black;
            var fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;

            settings.gameObject.SetActive(false);
            credits.gameObject.SetActive(false);

            var so = new SerializedObject(screen);
            so.FindProperty("mainMenu").objectReferenceValue = menuGroup;
            so.FindProperty("difficultySelector").objectReferenceValue = difficultySelector.gameObject;
            so.FindProperty("difficultyLabel").objectReferenceValue = difficultyButton.GetComponent<TMP_Text>();
            so.FindProperty("previousDifficultyButton").objectReferenceValue = leftArrow;
            so.FindProperty("nextDifficultyButton").objectReferenceValue = arrow;
            so.FindProperty("settingsPanel").objectReferenceValue = settings.gameObject;
            so.FindProperty("creditsPanel").objectReferenceValue = credits.gameObject;
            so.FindProperty("masterVolumeSlider").objectReferenceValue = slider;
            so.FindProperty("masterVolumeValue").objectReferenceValue = volumeValue;
            so.FindProperty("brightnessSlider").objectReferenceValue = brightness;
            so.FindProperty("brightnessValue").objectReferenceValue = brightnessValue;
            so.FindProperty("roomBrightness").objectReferenceValue = room;
            so.FindProperty("fadeOverlay").objectReferenceValue = fadeGroup;
            so.FindProperty("consoleGlow").objectReferenceValue = glow;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 타이틀을 재생성해도 공용 UI 클릭음과 버튼 전용 닫기 경로를 다시 연결합니다.
            report.Add(GameAudioSetup.ConfigureLobbyClickAudio(screen));
            // TitleCanvas를 새로 만들면 그 아래의 로비 배경음도 사라지므로 함께 다시 배치합니다.
            report.Add(LobbyMusicBuilder.Place(screen));

            // Static 아틀라스에 없는 글자는 네모로 보이므로 미리 확인한다(있으면 Bake Galmuri Font를 다시 실행).
            string allText = string.Concat(canvasGo.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text)).Replace("\n", "");
            font.HasCharacters(allText, out List<char> missing);
            missing = missing?.Where(c => !char.IsWhiteSpace(c)).Distinct().ToList();
            report.Add(missing == null || missing.Count == 0 ? "UI 글자 모두 폰트에 있음" : "폰트에 없는 글자: " + new string(missing.ToArray()));
            report.Add("UI 생성(Image: 설정·크레딧 패널 배경, 음량 슬라이더 3개, 시작 페이드)");
        }

        private static RectTransform NewPanel(string name, Transform parent, TMP_FontAsset font, string header)
        {
            var panel = NewRect(name, parent);
            // 화면 왼쪽의 제목과 겹치지 않게 중앙에서 오른쪽으로 비켜 둔다.
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(240f, 0f), new Vector2(820f, 480f));
            // 패널 배경: 뒤의 메뉴 클릭을 막고 글자를 읽기 쉽게 한다.
            panel.gameObject.AddComponent<Image>().color = PanelColor;
            var title = NewText("HeaderText", panel, font, header, 56f, TextColor, TextAlignmentOptions.Center);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(700f, 80f));
            return panel;
        }

        private static void AddCloseButton(RectTransform panel, TMP_FontAsset font, TitleScreen screen)
        {
            var close = TextButton("CloseButton", panel, font, "닫기", 40f, screen.ClosePanelsFromButton);
            Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(240f, 64f));
            close.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
        }

        // 글자 자체가 Button의 대상 그래픽이다. 마우스를 올리면 따뜻한 흰색으로 밝아진다.
        private static Button TextButton(string name, Transform parent, TMP_FontAsset font, string label, float size, UnityAction onClick)
        {
            var text = NewText(name, parent, font, label, size, Color.white, TextAlignmentOptions.Left);
            text.raycastTarget = true;
            text.rectTransform.sizeDelta = new Vector2(text.rectTransform.sizeDelta.x, size * 1.4f);
            var button = text.gameObject.AddComponent<Button>();
            button.targetGraphic = text;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.78f, 0.77f, 0.8f);
            colors.highlightedColor = new Color(1f, 0.9f, 0.7f);
            colors.pressedColor = new Color(0.6f, 0.58f, 0.55f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(0.4f, 0.4f, 0.42f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            UnityEventTools.AddPersistentListener(button.onClick, onClick);
            return button;
        }

        // 두 행은 같은 좌표와 색을 사용합니다. 값이 세 자리여도 손잡이와 겹치지 않게 오른쪽 칸을 분리합니다.
        private static Slider NewSettingRow(RectTransform panel, TMP_FontAsset font, string key, string caption,
            float y, float initial, UnityAction<float> changed, out TMP_Text value)
        {
            var label = NewText(key + "Label", panel, font, caption, 36f, TextColor, TextAlignmentOptions.Left);
            Place(label.rectTransform, Vector2.one * 0.5f, new Vector2(0f, 0.5f), new Vector2(-320f, y), new Vector2(184f, 50f));
            value = NewText(key + "Value", panel, font, $"{Mathf.RoundToInt(initial * 100f)}%", 34f, DimTextColor, TextAlignmentOptions.Right);
            Place(value.rectTransform, Vector2.one * 0.5f, new Vector2(1f, 0.5f), new Vector2(320f, y), new Vector2(108f, 50f));

            // 둥근 기본 스프라이트 없이 사각형을 사용합니다. 보이는 트랙보다 넓은 영역에서 클릭과 드래그를 받습니다.
            var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.name = key + "Slider";
            go.transform.SetParent(panel, false);
            Place((RectTransform)go.transform, Vector2.one * 0.5f, new Vector2(0f, 0.5f), new Vector2(-124f, y), new Vector2(320f, 44f));
            go.AddComponent<Image>().color = Color.clear;
            var slider = go.GetComponent<Slider>();
            var background = go.transform.Find("Background").GetComponent<Image>();
            var fill = slider.fillRect.GetComponent<Image>();
            var handle = slider.handleRect.GetComponent<Image>();
            background.type = fill.type = handle.type = Image.Type.Simple;
            background.color = new Color(0.22f, 0.22f, 0.27f);
            fill.color = new Color(0.85f, 0.75f, 0.55f);
            handle.color = TextColor;
            // 양 끝에서도 정사각형 손잡이가 트랙 안에 남고 채움의 끝점은 손잡이 중심을 따릅니다.
            SetBarRect(background.rectTransform, 0f, 20f);
            SetBarRect((RectTransform)slider.fillRect.parent, -28f, 20f);
            SetBarRect((RectTransform)slider.handleRect.parent, -28f, 28f);
            slider.fillRect.offsetMin = new Vector2(-14f, 0f);
            slider.fillRect.offsetMax = Vector2.zero;
            slider.handleRect.sizeDelta = new Vector2(28f, 0f);
            slider.SetValueWithoutNotify(initial);
            UnityEventTools.AddPersistentListener(slider.onValueChanged, changed);
            return slider;
        }

        private static void SetBarRect(RectTransform rect, float widthDelta, float height)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(widthDelta, height);
        }

        private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, string value, float size, Color color, TextAlignmentOptions alignment)
        {
            var rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            rect.sizeDelta = new Vector2(600f, size * 1.4f);
            return text;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // ---------------- 도우미 ----------------

        private static GameObject FindInScene(Scene scene, string path)
        {
            string[] parts = path.Split(new[] { '/' }, 2);
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == parts[0]);
            if (root == null || parts.Length == 1) return root;
            Transform child = root.transform.Find(parts[1]);
            return child != null ? child.gameObject : null;
        }

        // 컴포넌트 값을 대상 오브젝트의 같은 컴포넌트에 붙여 넣는다. 없으면 새로 붙인다.
        private static void PasteValues(Component source, GameObject target)
        {
            if (source == null) return;
            Component existing = target.GetComponent(source.GetType());
            UnityEditorInternal.ComponentUtility.CopyComponent(source);
            if (existing != null) UnityEditorInternal.ComponentUtility.PasteComponentValues(existing);
            else UnityEditorInternal.ComponentUtility.PasteComponentAsNew(target);
        }

        // 활성 씬의 주변광·반사 설정(RenderSettings)을 옮기기 위한 값 묶음.
        private struct AmbientSnapshot
        {
            private AmbientMode mode;
            private Color sky, equator, ground, flat;
            private float intensity, reflectionIntensity;
            private DefaultReflectionMode reflectionMode;
            private Material skybox;
            private bool fog;
            private Color subtractiveShadow;

            public static AmbientSnapshot Capture() => new AmbientSnapshot
            {
                mode = RenderSettings.ambientMode,
                sky = RenderSettings.ambientSkyColor,
                equator = RenderSettings.ambientEquatorColor,
                ground = RenderSettings.ambientGroundColor,
                flat = RenderSettings.ambientLight,
                intensity = RenderSettings.ambientIntensity,
                reflectionMode = RenderSettings.defaultReflectionMode,
                reflectionIntensity = RenderSettings.reflectionIntensity,
                skybox = RenderSettings.skybox,
                fog = RenderSettings.fog,
                subtractiveShadow = RenderSettings.subtractiveShadowColor,
            };

            public void Apply()
            {
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                if (mode == AmbientMode.Flat) RenderSettings.ambientLight = flat;
                RenderSettings.ambientIntensity = intensity;
                RenderSettings.defaultReflectionMode = reflectionMode;
                RenderSettings.reflectionIntensity = reflectionIntensity;
                RenderSettings.skybox = skybox;
                RenderSettings.fog = fog;
                RenderSettings.subtractiveShadowColor = subtractiveShadow;
            }
        }
    }
}
